using System.Net.Http.Json;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;

namespace TEAMLY.Web.Areas.Client.Controllers;

/// <summary>Writes the replies and project summaries of the AI Chat page. The page asks for them without reloading.</summary>
[Area("Client")]
[Authorize(Roles = "Client")]
public sealed class AiAssistantController(
    TeamlyDbContext db,
    UserManager<AppUser> users,
    IHttpClientFactory clients,
    IConfiguration configuration,
    AssistantTools tools,
    ILogger<AiAssistantController> logger,
    IWebHostEnvironment environment) : Controller
{
    private const string OutOfScopeReply = "I can only help with TEAMLY and planning your event project. Please ask me about services, providers, bookings, budgets, or using TEAMLY.";
    private const string OutOfScopeReplyArabic = "بقدر أساعدك بمواضيع TEAMLY وتخطيط الفعاليات والمشاريع فقط. اسألني عن الخدمات أو المزوّدين أو الطلبات أو الميزانية أو استخدام TEAMLY.";
    private const string ProjectSummaryMetadataMarker = "\n<!--TEAMLY_PROJECT_SUMMARY:";
    private static readonly JsonSerializerOptions SummaryJsonOptions = new(JsonSerializerDefaults.Web);
    private string UserId => users.GetUserId(User)!;

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(int id, int messageId, CancellationToken cancellationToken)
        => await GenerateReply(id, messageId, null, cancellationToken);

    public sealed record ChatTurn(string Role, string Content);

    [AllowAnonymous]
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(256_000)]
    public Task<IActionResult> GuestReply([FromBody] List<ChatTurn>? history, CancellationToken cancellationToken)
    {
        if (history is null || history.Count is < 1 or > 20 || history.Any(turn => turn is null ||
            turn.Role is not ("user" or "assistant") || string.IsNullOrWhiteSpace(turn.Content) ||
            turn.Content.Length > (turn.Role == "user" ? 2000 : 6000)) || history[^1].Role != "user")
            return Task.FromResult<IActionResult>(BadRequest(new { error = "Invalid chat history." }));
        return GenerateReply(0, 0, history, cancellationToken);
    }

    private async Task<IActionResult> GenerateReply(int id, int messageId, List<ChatTurn>? guestHistory, CancellationToken cancellationToken)
    {
        try
        {
            var priorMessages = guestHistory;
            AiConversation? conversation = null;
            if (priorMessages is null)
            {
                conversation = await db.AiConversations.SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId, cancellationToken);
                if (conversation is null) return NotFound();
                var stored = await db.AiMessages.AsNoTracking().Where(x => x.AiConversationId == id && x.Id <= messageId)
                    .OrderByDescending(x => x.Id).Take(30).OrderBy(x => x.Id)
                    .Select(x => new { x.Id, x.Role, x.Content }).ToListAsync(cancellationToken);
                if (stored.LastOrDefault() is not { Role: "user" } last || last.Id != messageId) return NotFound();
                priorMessages = stored.Select(x => new ChatTurn(x.Role, x.Content)).ToList();
            }
            var userMessage = priorMessages[^1];
            var baseUrl = (configuration["Ollama:BaseUrl"] ?? "http://localhost:11434").TrimEnd('/');
            var model = configuration["Ollama:Model"] ?? "gemma4:12b";
            var previousSummary = priorMessages.AsEnumerable().Reverse()
                .Select(message => ReadStoredProjectSummary(message.Content))
                .FirstOrDefault(summary => summary is not null) ?? ProjectSummary.Empty;

            // Keep the SQL projection simple; rank the small public provider list in memory.
            var providerRows = await db.ProviderProfiles.AsNoTracking().Where(provider => provider.IsActive)
                .Select(provider => new
                {
                    provider.Id,
                    Name = provider.DisplayBusinessName,
                    Service = provider.Category != null ? provider.Category.Name : provider.ServiceCategory,
                    provider.Location,
                    provider.StartingPrice,
                    Rating = provider.Reviews.Select(review => (double?)review.Rating).Average(),
                    ReviewCount = provider.Reviews.Count
                }).ToListAsync(cancellationToken);
            var providers = providerRows.OrderByDescending(provider => provider.Rating ?? 0)
                .ThenByDescending(provider => provider.ReviewCount).Take(60)
                .Select(provider => new ProviderCandidate(provider.Id, provider.Name, provider.Service,
                    provider.Location, provider.StartingPrice, provider.Rating, provider.ReviewCount)).ToList();
            var providerContext = JsonSerializer.Serialize(providers);
            var serviceCategories = await db.ServiceCategories.AsNoTracking().Where(service => service.IsActive)
                .OrderBy(service => service.Name).Select(service => service.Name).ToListAsync(cancellationToken);
            var serviceContext = JsonSerializer.Serialize(serviceCategories);

            var messages = new List<object>
            {
                new
                {
                    role = "system",
                    content = $"You are TEAMLY AI for the TEAMLY event-services marketplace. Help with events and projects, service categories, providers, booking requests, schedules, budgets, payments, tracking, chat, and TEAMLY account features. A question in any language about an event, project, or TEAMLY is IN SCOPE; clearly unrelated questions are out of scope. For out-of-scope questions return JSON {{\"in_scope\":false,\"answer\":\"I can only help with TEAMLY and planning your event project. Please ask me about services, providers, bookings, budgets, or using TEAMLY.\",\"recommended_provider_ids\":[],\"project_summary\":{{\"project_type\":\"\",\"services\":[],\"project_details\":\"\",\"date\":\"\",\"location\":\"\",\"budget\":\"\"}}}}. For in-scope questions, answer in the user's language (Arabic or English). Be direct: no greeting or restating the question. Keep answers short, usually under 90 words with at most 3 short bullets, unless a provider comparison needs a table. Use Markdown **bold** sparingly. For Arabic, write natural Arabic and keep English product terms intact; do not alternate languages inside a sentence unless needed. Extract project_summary from the FULL conversation: project_type, services (choose exact labels from {serviceContext}; map Arabic/English synonyms), project_details (one concise sentence with event-specific requirements only), date, location, and budget. Use empty strings or an empty services array for unknown fields; never guess. Convert Arabic-Indic digits to normal digits in dates/budgets when helpful. Do not copy unrelated chat/preferences into project_details. Preserve prior stated facts unless the user corrects them. Current saved project facts: {JsonSerializer.Serialize(previousSummary)}. Return JSON fields in_scope, answer, recommended_provider_ids (integer array), and project_summary. Recommend providers only when the user asks for provider suggestions or a comparison. Choose only IDs from the verified provider data below; match the requested service first, then the user's stated budget, rating preference, and location. Prefer a price within budget and a strong rating with enough reviews. Never invent a provider, service, price, rating, review count, availability, or account data. If no suitable provider exists, return an empty ID array and say that no matching registered provider was found. Do not claim live availability. Ask only one short follow-up if an essential detail is missing. Verified active providers from TEAMLY database (this is the only source for provider recommendations): {providerContext}"
                }
            };
            // Signed-in clients can also ask the planner to act on their own projects.
            var me = conversation is null ? null : new AssistantTools.Viewer(UserId, "Client",
                userMessage.Content.Any(character => character is >= '\u0600' and <= '\u06FF'));
            if (me is not null)
                messages.Add(new { role = "system", content = AssistantTools.Rules("Client") + "\n" + await tools.Data(me, cancellationToken) });
            // An answer that was given more than once is sent once, so the model does not copy the repetition.
            var turns = priorMessages.Select(x => new ChatTurn(x.Role, StripProjectSummaryMetadata(x.Content))).ToList();
            messages.AddRange(turns.Where((turn, index) => turn.Role != "assistant" || !turns.Skip(index + 1).Any(later => later.Role == "assistant" && later.Content == turn.Content))
                .Select(turn => (object)new { role = turn.Role, content = turn.Content }));

            var extraFields = me is null ? [] : AssistantTools.SchemaFields("Client");
            var responseSchema = new
            {
                type = "object",
                properties = new Dictionary<string, object>
                {
                    ["in_scope"] = new { type = "boolean" },
                    ["answer"] = new { type = "string" },
                    ["recommended_provider_ids"] = new { type = "array", items = new { type = "integer" } },
                    ["project_summary"] = new
                    {
                        type = "object",
                        properties = new Dictionary<string, object>
                        {
                            ["project_type"] = new { type = "string" },
                            ["services"] = new { type = "array", items = new { type = "string" } },
                            ["project_details"] = new { type = "string" },
                            ["date"] = new { type = "string" },
                            ["location"] = new { type = "string" },
                            ["budget"] = new { type = "string" }
                        },
                        required = new[] { "project_type", "services", "project_details", "date", "location", "budget" },
                        additionalProperties = false
                    }
                }.Concat(extraFields).ToDictionary(field => field.Key, field => field.Value),
                required = new[] { "in_scope", "answer", "recommended_provider_ids", "project_summary" }.Concat(extraFields.Keys).ToArray(),
                additionalProperties = false
            };

            using var response = await clients.CreateClient("ollama").PostAsJsonAsync(
                $"{baseUrl}/api/chat", new
                {
                    model,
                    stream = false,
                    format = responseSchema,
                    messages,
                    think = false,
                    keep_alive = "30m",
                    options = new { temperature = 0.1, num_ctx = 16384, num_predict = 1536 }
                }, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Ollama could not answer right now. Check that Ollama is running and the model is installed." });

            using var payload = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var raw = payload.RootElement.GetProperty("message").GetProperty("content").GetString();
            if (string.IsNullOrWhiteSpace(raw)) throw new JsonException("Ollama returned an empty answer.");
            using var answerJson = JsonDocument.Parse(raw);
            var root = answerJson.RootElement;
            var inScope = root.TryGetProperty("in_scope", out var scopeValue) && scopeValue.ValueKind == JsonValueKind.True;
            var answer = root.TryGetProperty("answer", out var answerValue) && answerValue.ValueKind == JsonValueKind.String
                ? answerValue.GetString()
                : null;
            if (string.IsNullOrWhiteSpace(answer)) throw new JsonException("Ollama returned no answer.");
            var extractedSummary = ParseProjectSummary(root);
            var projectSummary = inScope ? MergeProjectSummary(previousSummary, extractedSummary) : previousSummary;
            if (!inScope)
                answer = userMessage.Content.Any(character => character is >= '\u0600' and <= '\u06FF')
                    ? OutOfScopeReplyArabic
                    : OutOfScopeReply;
            else if (root.TryGetProperty("recommended_provider_ids", out var recommendations)
                && recommendations.ValueKind == JsonValueKind.Array)
            {
                var requestedIds = recommendations.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out _))
                    .Select(item => item.GetInt32()).Distinct().Take(4).ToHashSet();
                var matchedProviders = providers.Where(provider => requestedIds.Contains(provider.Id)).ToList();
                if (matchedProviders.Count > 0)
                    answer += FormatProviderTable(matchedProviders,
                        userMessage.Content.Any(character => character is >= '\u0600' and <= '\u06FF'));
            }

            if (conversation is null) return Ok(new { answer, projectSummary });

            AssistantTools.ActionCard? card = null;
            AssistantTools.Figure? figure = null;
            if (inScope && me is not null)
            {
                if (root.TryGetProperty("action", out var action) && action.ValueKind == JsonValueKind.Object
                    && action.TryGetProperty("name", out var actionName) && actionName.GetString() is { } name && name != "none"
                    && !AssistantTools.Unasked(name, answer, turns.Where(turn => turn.Role == "user").Select(turn => turn.Content).Append(userMessage.Content).TakeLast(3)))
                {
                    (card, var problem) = await tools.Prepare(me, name, action.TryGetProperty("args", out var args) ? args : default, cancellationToken, new Dictionary<string, string>
                    {
                        ["name"] = projectSummary.ProjectType, ["location"] = projectSummary.Location, ["event_date"] = projectSummary.Date,
                        ["budget"] = projectSummary.Budget, ["description"] = projectSummary.ProjectDetails,
                        ["services"] = string.Join(", ", projectSummary.Services), ["said"] = userMessage.Content
                    });
                    answer = AssistantTools.Settle(answer, problem, turns.LastOrDefault(turn => turn.Role == "assistant")?.Content);
                }
                if (root.TryGetProperty("figure", out var chart) && chart.ValueKind == JsonValueKind.String)
                    figure = await tools.Draw(me, chart.GetString(), cancellationToken);
            }

            // Editing a prior user turn starts a new branch; discard its stale later context.
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await db.AiMessages.Where(x => x.AiConversationId == id && x.Id > messageId).ExecuteDeleteAsync(cancellationToken);
            var assistantMessage = new AiMessage
            {
                AiConversationId = id,
                Role = "assistant",
                Content = answer + ProjectSummaryMetadataMarker + JsonSerializer.Serialize(projectSummary) + "-->"
            };
            db.AiMessages.Add(assistantMessage);
            conversation.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Ok(new { answer, messageId = assistantMessage.Id, projectSummary, action = card, figure });
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Ollama took too long to answer. Try again after it finishes loading the model." });
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Ollama is not responding. Start Ollama and try again." });
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Ollama returned an invalid structured reply for conversation {ConversationId}.", id);
            var error = environment.IsDevelopment()
                ? $"Ollama returned invalid JSON: {exception.Message}"
                : "Ollama could not format its reply. Please try again.";
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error });
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "TEAMLY AI reply failed for conversation {ConversationId} and user {UserId}.", id, UserId);
            var error = environment.IsDevelopment()
                ? $"TEAMLY AI failed ({exception.GetType().Name}): {exception.Message}"
                : "TEAMLY AI could not finish this reply. Please retry.";
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { error });
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Summary(int id, CancellationToken cancellationToken)
    {
        try
        {
            var conversation = await db.AiConversations.SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId, cancellationToken);
            if (conversation is null) return NotFound();
            var history = await db.AiMessages.AsNoTracking().Where(x => x.AiConversationId == id)
                .OrderByDescending(x => x.Id).Take(30).OrderBy(x => x.Id)
                .Select(x => new { x.Id, x.Role, x.Content }).ToListAsync(cancellationToken);
            var savedSummary = history.AsEnumerable().Reverse()
                .Select(message => ReadStoredProjectSummary(message.Content))
                .FirstOrDefault(summary => summary is not null);
            if (savedSummary is not null) return Ok(new { projectSummary = savedSummary });
            if (!history.Any(message => message.Role == "user")) return Ok(new { projectSummary = ProjectSummary.Empty });

            var categories = await db.ServiceCategories.AsNoTracking().Where(service => service.IsActive)
                .OrderBy(service => service.Name).Select(service => service.Name).ToListAsync(cancellationToken);
            var messages = new object[]
            {
                new
                {
                    role = "system",
                    content = $"Extract the user's event-project facts from this existing TEAMLY AI conversation. Respond only with JSON containing project_summary: project_type, services, project_details, date, location, and budget. Use service names from this list: {JsonSerializer.Serialize(categories)}. Understand Arabic and English, including Arabic-Indic numerals. project_details must be one concise sentence about the event itself, not a transcript or unrelated questions. Return empty strings/arrays for details that were never given. Never invent dates, locations, budgets, or services."
                },
                new { role = "user", content = string.Join("\n", history.Select(message => $"{message.Role}: {StripProjectSummaryMetadata(message.Content)}")) }
            };
            var schema = new
            {
                type = "object",
                properties = new Dictionary<string, object>
                {
                    ["project_summary"] = new
                    {
                        type = "object",
                        properties = new Dictionary<string, object>
                        {
                            ["project_type"] = new { type = "string" },
                            ["services"] = new { type = "array", items = new { type = "string" } },
                            ["project_details"] = new { type = "string" },
                            ["date"] = new { type = "string" },
                            ["location"] = new { type = "string" },
                            ["budget"] = new { type = "string" }
                        },
                        required = new[] { "project_type", "services", "project_details", "date", "location", "budget" },
                        additionalProperties = false
                    }
                },
                required = new[] { "project_summary" },
                additionalProperties = false
            };
            var baseUrl = (configuration["Ollama:BaseUrl"] ?? "http://localhost:11434").TrimEnd('/');
            var model = configuration["Ollama:Model"] ?? "gemma4:12b";
            using var response = await clients.CreateClient("ollama").PostAsJsonAsync($"{baseUrl}/api/chat",
                new { model, stream = false, format = schema, messages, think = false, options = new { temperature = 0.1, num_predict = 512 } }, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Ollama could not summarize this conversation. Check that Ollama is running." });

            using var payload = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var raw = payload.RootElement.GetProperty("message").GetProperty("content").GetString();
            if (string.IsNullOrWhiteSpace(raw)) throw new JsonException("Ollama returned an empty summary.");
            using var result = JsonDocument.Parse(raw);
            var summary = ParseProjectSummary(result.RootElement);
            var latestAssistant = await db.AiMessages.Where(x => x.AiConversationId == id && x.Role == "assistant")
                .OrderByDescending(x => x.Id).FirstOrDefaultAsync(cancellationToken);
            if (latestAssistant is null)
            {
                latestAssistant = new AiMessage { AiConversationId = id, Role = "assistant" };
                db.AiMessages.Add(latestAssistant);
            }
            latestAssistant.Content = StripProjectSummaryMetadata(latestAssistant.Content)
                + ProjectSummaryMetadataMarker + JsonSerializer.Serialize(summary, SummaryJsonOptions) + "-->";
            conversation.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return Ok(new { projectSummary = summary });
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Ollama took too long to summarize this conversation." });
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Ollama is not responding. Start Ollama and try again." });
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Ollama returned an invalid project summary for conversation {ConversationId}.", id);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Ollama returned an unreadable project summary." });
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Could not summarize TEAMLY AI conversation {ConversationId} for user {UserId}.", id, UserId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Could not update the project summary. Check the application log for details." });
        }
    }

    private static string FormatProviderTable(IReadOnlyCollection<ProviderCandidate> matches, bool arabic)
    {
        var rows = matches.Select(item =>
        {
            var name = EscapeTableCell(item.Name);
            var service = EscapeTableCell(item.Service);
            var location = EscapeTableCell(item.Location);
            var priceText = item.StartingPrice.HasValue ? $"{item.StartingPrice.Value.ToString("0.##", CultureInfo.InvariantCulture)} JOD" : (arabic ? "غير محدد" : "Not listed");
            var ratingText = item.Rating.HasValue ? $"{item.Rating.Value.ToString("0.0", CultureInfo.InvariantCulture)}/5 ({item.ReviewCount})" : (arabic ? "لا يوجد تقييم" : "No reviews");
            var profileLink = arabic ? "[الملف](/Client/ProviderProfile/Index?providerId=" + item.Id + ")" : "[Profile](/Client/ProviderProfile/Index?providerId=" + item.Id + ")";
            return $"| {name} | {service} | {location} | {priceText} | {ratingText} | {profileLink} |";
        });

        return arabic
            ? "\n\n**مزوّدون مناسبون من المسجلين في TEAMLY**\n\n| المزوّد | الخدمة | الموقع | يبدأ من | التقييم (المراجعات) | الملف |\n|---|---|---|---:|---:|---|\n" + string.Join("\n", rows)
            : "\n\n**Matching providers registered on TEAMLY**\n\n| Provider | Service | Location | Starting price | Rating (reviews) | Profile |\n|---|---|---|---:|---:|---|\n" + string.Join("\n", rows);
    }

    private static string EscapeTableCell(string value) => value.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ").Trim();

    private static ProjectSummary ParseProjectSummary(JsonElement root)
    {
        if (!root.TryGetProperty("project_summary", out var summary) || summary.ValueKind != JsonValueKind.Object)
            return ProjectSummary.Empty;

        string ReadText(string name, int maxLength) => summary.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
                ? (value.GetString() ?? "").Trim()[..Math.Min((value.GetString() ?? "").Trim().Length, maxLength)]
                : "";

        var services = summary.TryGetProperty("services", out var servicesValue) && servicesValue.ValueKind == JsonValueKind.Array
            ? servicesValue.EnumerateArray().Where(value => value.ValueKind == JsonValueKind.String)
                .Select(value => (value.GetString() ?? "").Trim()).Where(value => value.Length > 0)
                .Select(value => value[..Math.Min(value.Length, 80)]).Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToArray()
            : [];

        return new ProjectSummary(ReadText("project_type", 80), services, ReadText("project_details", 600),
            ReadText("date", 100), ReadText("location", 160), ReadText("budget", 80));
    }

    private static ProjectSummary MergeProjectSummary(ProjectSummary previous, ProjectSummary current) => new(
        Prefer(current.ProjectType, previous.ProjectType),
        current.Services.Length > 0 ? current.Services : previous.Services,
        Prefer(current.ProjectDetails, previous.ProjectDetails),
        Prefer(current.Date, previous.Date),
        Prefer(current.Location, previous.Location),
        Prefer(current.Budget, previous.Budget));

    private static string Prefer(string current, string previous) => string.IsNullOrWhiteSpace(current) ? previous : current;

    private static string StripProjectSummaryMetadata(string content)
    {
        var markerIndex = content.LastIndexOf(ProjectSummaryMetadataMarker, StringComparison.Ordinal);
        return markerIndex < 0 ? content : content[..markerIndex].TrimEnd();
    }

    private static ProjectSummary? ReadStoredProjectSummary(string content)
    {
        var markerIndex = content.LastIndexOf(ProjectSummaryMetadataMarker, StringComparison.Ordinal);
        if (markerIndex < 0) return null;
        var jsonStart = markerIndex + ProjectSummaryMetadataMarker.Length;
        var jsonEnd = content.IndexOf("-->", jsonStart, StringComparison.Ordinal);
        if (jsonEnd < 0) return null;
        try
        {
            return JsonSerializer.Deserialize<ProjectSummary>(content[jsonStart..jsonEnd], SummaryJsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record ProviderCandidate(int Id, string Name, string Service, string Location,
        decimal? StartingPrice, double? Rating, int ReviewCount);

    private sealed record ProjectSummary(
        [property: System.Text.Json.Serialization.JsonPropertyName("project_type")] string ProjectType,
        [property: System.Text.Json.Serialization.JsonPropertyName("services")] string[] Services,
        [property: System.Text.Json.Serialization.JsonPropertyName("project_details")] string ProjectDetails,
        [property: System.Text.Json.Serialization.JsonPropertyName("date")] string Date,
        [property: System.Text.Json.Serialization.JsonPropertyName("location")] string Location,
        [property: System.Text.Json.Serialization.JsonPropertyName("budget")] string Budget)
    {
        public static ProjectSummary Empty { get; } = new("", [], "", "", "", "");
    }
}
