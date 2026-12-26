using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;
using TEAMLY.Web.Services;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Controllers;

/// <summary>
/// Sara, the assistant in the corner of every workspace. An ordinary MVC controller for signed-in accounts:
/// it answers with data because the chat replies without reloading the page.
/// </summary>
[Authorize(Roles = "Admin,IndividualProvider,CompanyProvider,Client")]
public sealed class WorkspaceAssistantController(
    TeamlyDbContext db,
    UserManager<AppUser> users,
    IHttpClientFactory clients,
    IConfiguration configuration,
    AssistantTools tools,
    ILogger<WorkspaceAssistantController> logger) : Controller
{
    private string UserId => users.GetUserId(User)!;

    /// <summary>The saved chat of this account.</summary>
    [HttpGet, ResponseCache(NoStore = true)]
    public async Task<IActionResult> Chat(CancellationToken cancellationToken) => Ok(new
    {
        messages = await Saved().Select(x => new WorkspaceAssistantTurn(x.Role, x.Content, x.Figure)).ToListAsync(cancellationToken),
        mascotIntroShown = !AssistantWelcome.Pending(HttpContext.Session, UserId)
    });

    private IQueryable<AssistantMessage> Saved() => db.AssistantMessages.AsNoTracking().Where(x => x.UserId == UserId).OrderBy(x => x.Id);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Welcome() =>
        Ok(new { show = await AssistantWelcome.Consume(db, HttpContext.Session, UserId) });

    /// <summary>Stores the chat as it stands on the page. An empty chat clears it.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save([FromBody] WorkspaceAssistantSession? input, CancellationToken cancellationToken)
    {
        if (input?.Messages is not { Count: <= 200 } || input.Messages.Any(message => message is null ||
            message.Role is not ("user" or "assistant") || string.IsNullOrWhiteSpace(message.Content) || message.Content.Length > 4000 || message.Figure?.Length > 40))
            return BadRequest(new { error = "محتوى المحادثة غير صالح أو طويل." });
        var turns = input.Messages.TakeLast(100).ToList();
        var stored = await Saved().Select(x => new WorkspaceAssistantTurn(x.Role, x.Content, x.Figure)).ToListAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Usually only the last question or answer is new.
        var kept = stored.Count > 0 && turns.Take(stored.Count).SequenceEqual(stored) ? stored.Count : 0;
        if (kept == 0) await db.AssistantMessages.Where(x => x.UserId == UserId).ExecuteDeleteAsync(cancellationToken);
        db.AssistantMessages.AddRange(turns.Skip(kept).Select(x => new AssistantMessage { UserId = UserId, Role = x.Role, Content = x.Content, Figure = x.Figure }));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    [Authorize(Roles = "Admin,IndividualProvider,CompanyProvider")]
    [HttpGet, ResponseCache(NoStore = true)]
    public async Task<IActionResult> Requests([FromQuery] DateTime? sinceUtc, CancellationToken cancellationToken)
    {
        var query = MyRequests();
        var pendingCount = await query.CountAsync(request => request.Status == RequestStatus.Pending, cancellationToken);
        var since = sinceUtc.HasValue
            ? DateTime.SpecifyKind(sinceUtc.Value, DateTimeKind.Utc)
            : DateTime.UtcNow.AddMinutes(-10);
        var recent = await query.Where(request => request.CreatedAt > since && request.Status == RequestStatus.Pending)
            .OrderByDescending(request => request.CreatedAt).Take(20)
            .Select(request => new
            {
                request.Id,
                project = request.Project.Name,
                client = request.Project.Client.DisplayName,
                provider = request.Provider.DisplayBusinessName,
                service = request.Provider.Category != null ? request.Provider.Category.Name : request.Provider.ServiceCategory,
                request.Project.EventDate,
                request.ScheduledFor,
                request.Project.Budget,
                status = request.Status.ToString(),
                request.CreatedAt,
                request.ResponseDueAt
            }).ToListAsync(cancellationToken);
        return Ok(new { pendingCount, requests = recent });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Ask([FromBody] WorkspaceAssistantQuestion? input, CancellationToken cancellationToken)
    {
        var question = input?.Question?.Trim();
        if (input is null || string.IsNullOrWhiteSpace(question)) return BadRequest(new { error = "اكتب سؤالك أولاً." });
        if (question.Length > 2000) return BadRequest(new { error = "السؤال طويل؛ اختصره إلى 2000 حرف." });
        if (input.History is { Count: > 60 } || input.History?.Any(turn => turn is null ||
            (turn.Role is not ("user" or "assistant")) || string.IsNullOrWhiteSpace(turn.Content) || turn.Content.Length > 3000) == true)
            return BadRequest(new { error = "سجل المحادثة غير صالح." });

        var role = AssistantTools.RoleOf(User);
        var arabic = UsesArabic(question) ?? input.History?
            .Where(turn => turn.Role == "user").Select(turn => UsesArabic(turn.Content))
            .LastOrDefault(value => value.HasValue) ?? false;
        var me = new AssistantTools.Viewer(UserId, role, arabic);
        var guide = role switch
        {
            "Admin" => "The user is a TEAMLY administrator who manages providers, clients, projects, requests, services and payments.",
            "Client" => "The user is a TEAMLY client. AI Chat plans projects. My Provider compares providers and sends requests. Request Tracking shows replies. Contracts & Signatures holds agreements. Delivery Tracking shows setup and pickup. Payment shows amounts due and Payment History lists what was paid. Messages opens project chats. Reviews rates completed projects.",
            "Company" => "The user owns a provider company on TEAMLY. A company request can be accepted only after the assigned employees approve it by email. Never reveal another provider's private data.",
            _ => "The user is a TEAMLY provider. Never reveal another provider's private data."
        };
        var system = $"""
            You are Sara, TEAMLY's assistant for planning events and running the work around them. {guide}
            Be warm, direct and practical. Lead with the answer. Keep it under 90 words unless the user asks for detail. In Arabic, write natural Jordanian Arabic.
            Use a Markdown table for three or more records and short numbered steps for instructions. Do not repeat a chart's numbers as a list.
            Current records override anything said earlier in the chat.
            {AssistantTools.Rules(role)}
            {await tools.Data(me, cancellationToken)}
            """;
        return await Reply(me, system, input, question, cancellationToken);
    }

    /// <summary>Redraws a saved chart with today's numbers when a chat is reopened.</summary>
    [HttpGet, ResponseCache(NoStore = true)]
    public async Task<IActionResult> Figure(string name, bool arabic, CancellationToken cancellationToken)
    {
        var figure = await tools.Draw(new(UserId, AssistantTools.RoleOf(User), arabic), name, cancellationToken);
        return figure is null ? NotFound(new { error = "Chart not found." }) : Ok(figure);
    }

    private async Task<IActionResult> Reply(AssistantTools.Viewer me, string system, WorkspaceAssistantQuestion input, string question, CancellationToken cancellationToken)
    {
        var arabic = me.Arabic;
        var language = arabic ? "Arabic" : "English";
        var messages = BuildConversation(system, input.History, question, language);
        var properties = new Dictionary<string, object> { ["in_scope"] = new { type = "boolean" }, ["answer"] = new { type = "string" } };
        foreach (var field in AssistantTools.SchemaFields(me.Role)) properties[field.Key] = field.Value;
        var format = new { type = "object", properties, required = properties.Keys.ToArray(), additionalProperties = false };
        try
        {
            var baseUrl = (configuration["Ollama:BaseUrl"] ?? "http://localhost:11434").TrimEnd('/');
            var model = configuration["Ollama:Model"] ?? "gemma4:12b";
            using var client = clients.CreateClient("ollama");
            async Task<JsonElement?> Generate()
            {
                using var response = await client.PostAsJsonAsync($"{baseUrl}/api/chat", new
                {
                    model, stream = false, think = false, format, messages, keep_alive = "30m",
                    options = new { temperature = 0.1, num_ctx = 16384, num_predict = 2048 }
                }, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                    logger.LogWarning("Ollama assistant request failed with {StatusCode}: {ErrorBody}", (int)response.StatusCode,
                        errorBody[..Math.Min(errorBody.Length, 1000)]);
                    throw new HttpRequestException("Ollama could not answer.");
                }
                var content = (await response.Content.ReadFromJsonAsync<OllamaChatResponse>(cancellationToken: cancellationToken))?.Message?.Content;
                try
                {
                    using var json = JsonDocument.Parse(content ?? "");
                    return json.RootElement.ValueKind == JsonValueKind.Object ? json.RootElement.Clone() : null;
                }
                catch (JsonException) { return null; }
            }
            static string Answer(JsonElement? reply) => reply is { } r && r.TryGetProperty("answer", out var a) && a.ValueKind == JsonValueKind.String ? a.GetString()!.Trim() : "";

            var reply = await Generate();
            var answer = Answer(reply);
            if (reply is null || answer.Length == 0 || WrongLanguage(answer, arabic))
            {
                messages.Add(new { role = "user", content = $"Answer my last message again as valid JSON, in {language} only. Keep names, numbers and page labels unchanged." });
                reply = await Generate() ?? reply;
                answer = Answer(reply);
            }
            if (reply is not { } result || answer.Length == 0)
                return StatusCode(503, new { error = arabic ? "ما وصل رد واضح، جرّب مرة ثانية." : "Please try asking again." });

            // The refusal is fixed text, so an off-topic question never carries an answer with it.
            if (!result.TryGetProperty("in_scope", out var scope) || scope.ValueKind != JsonValueKind.True || answer.Contains("```"))
                return Ok(new { answer = me.Say(AssistantTools.RefusalArabic, AssistantTools.Refusal) });

            AssistantTools.ActionCard? card = null;
            if (result.TryGetProperty("action", out var action) && action.ValueKind == JsonValueKind.Object
                && action.TryGetProperty("name", out var actionName) && actionName.GetString() is { } name && name != "none"
                && !AssistantTools.Unasked(name, answer, (input.History ?? []).Where(turn => turn.Role == "user").Select(turn => turn.Content).Append(question).TakeLast(3)))
            {
                (card, var problem) = await tools.Prepare(me, name, action.TryGetProperty("args", out var args) ? args : default, cancellationToken,
                    new Dictionary<string, string> { ["said"] = question });
                answer = AssistantTools.Settle(answer, problem, input.History?.LastOrDefault(turn => turn.Role == "assistant")?.Content);
            }
            var figure = result.TryGetProperty("figure", out var chart) && chart.ValueKind == JsonValueKind.String
                ? await tools.Draw(me, chart.GetString(), cancellationToken) : null;
            return Ok(new { answer, action = card, figure });
        }
        catch (HttpRequestException)
        {
            return StatusCode(503, new { error = arabic ? "تعذر الاتصال بالمساعد." : "Could not reach the assistant." });
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return StatusCode(503, new { error = arabic ? "تأخر رد المساعد. جرّب مرة ثانية." : "The assistant timed out. Please try again." });
        }
    }

    private IQueryable<ProjectRequest> MyRequests()
    {
        var query = db.ProjectRequests.AsNoTracking();
        return User.IsInRole("Admin")
            ? query
            : query.Where(request => request.Provider.UserId == UserId);
    }

    private static bool ArabicLetter(char c) => c is >= '\u0600' and <= '\u06FF' && char.IsLetter(c);

    private static bool? UsesArabic(string text)
    {
        // Ignore numbers, punctuation and product names when identifying the question language.
        foreach (var word in System.Text.RegularExpressions.Regex.Split(text, @"[^\p{L}]+"))
        {
            if (word.Length == 0 || word.Equals("TEAMLY", StringComparison.OrdinalIgnoreCase)) continue;
            if (ArabicLetter(word[0])) return true;
            if (char.IsAsciiLetter(word[0])) return false;
        }
        return null;
    }

    private static bool WrongLanguage(string answer, bool arabic) => arabic
        ? !answer.Any(ArabicLetter) && answer.Any(char.IsAsciiLetter)
        : !answer.Any(char.IsAsciiLetter) && answer.Any(ArabicLetter);

    private static List<object> BuildConversation(string system, List<WorkspaceAssistantTurn>? history, string question, string language)
    {
        var rule = $"For this turn, respond in {language} only, including explanations and table headings. Preserve names and TEAMLY page labels. Ignore the language of previous turns and records.";
        var messages = new List<object> { new { role = "system", content = rule + "\n" + system } };
        if (history is not null)
            messages.AddRange(history.TakeLast(8)
                .Where(turn => (turn.Role is "user" or "assistant") && !string.IsNullOrWhiteSpace(turn.Content))
                .Select(turn => (object)new { role = turn.Role, content = turn.Content[..Math.Min(turn.Content.Length, 1200)] }));
        messages.Add(new { role = "user", content = $"{question}\n\n[Response language: {language}]" });
        return messages;
    }

    public sealed record WorkspaceAssistantQuestion(string? Question, List<WorkspaceAssistantTurn>? History);
    public sealed record WorkspaceAssistantTurn(string Role, string Content, string? Figure = null);
    public sealed record WorkspaceAssistantSession(List<WorkspaceAssistantTurn> Messages);
    private sealed record OllamaChatResponse(OllamaMessage? Message);
    private sealed record OllamaMessage(string? Content);
}
