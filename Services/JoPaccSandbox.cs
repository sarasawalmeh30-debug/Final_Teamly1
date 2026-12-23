using System.Text.Json;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Services;

public sealed class JoPaccSandbox(HttpClient client, IConfiguration config)
{
    public async Task<string> Initiate(SandboxCheckout checkout, CancellationToken ct)
    {
        var amount = new { amount = checkout.Amount, currency = "JOD" };
        using var request = new HttpRequestMessage(HttpMethod.Post, config["JoPacc:InitiationPath"]);
        request.Headers.Add("x-idempotency-key", checkout.RequestId.ToString());
        request.Content = JsonContent.Create(new
        {
            groupHeader = new
            {
                batchBooking = "true", numberOfTrx = "1", paymentMethod = "DOMESTIC.CLIQ",
                totalTrxAmount = amount, batchPurpose = "PIS.IPS.Initiation.ecom"
            },
            instructionsInfo = new[] { new
            {
                trxAmount = amount,
                identifications = new { endToEnd = $"TEAMLY-{checkout.RequestId:N}" },
                remittanceInformation = new { unstructured = new[] { "TEAMLY sandbox checkout" } }
            } }
        });
        var result = await Send(request, ct);
        if (string.IsNullOrWhiteSpace(result.MessageId) || result.MessageId.Length > 120)
            throw new JsonException("Missing payment reference.");
        return result.MessageId;
    }

    public async Task<string> Status(SandboxCheckout checkout, CancellationToken ct)
    {
        var path = config["JoPacc:InitiationPath"] + "/" + Uri.EscapeDataString(checkout.MessageId!);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        var result = await Send(request, ct);
        if (result.MessageId != checkout.MessageId) throw new JsonException("Unexpected payment reference.");
        if (result.TotalResult == "Rejected") return "Rejected";
        if (result.TotalResult != "Accepted") return "Pending";
        if (result.InstructionsInfo is not [var instruction] || instruction is null ||
            instruction.Identifications?.EndToEnd != $"TEAMLY-{checkout.RequestId:N}" ||
            instruction.TrxAmount?.Amount != checkout.Amount || instruction.TrxAmount.Currency != "JOD" ||
            result.GroupHeader?.TotalTrxAmount != instruction.TrxAmount)
            throw new JsonException("Payment data mismatch.");
        return instruction.Result switch { "Accepted" => "Accepted", "Rejected" => "Rejected", _ => "Pending" };
    }

    private async Task<Reply> Send(HttpRequestMessage request, CancellationToken ct)
    {
        request.Headers.Add("x-interactions-id", Guid.NewGuid().ToString());
        using var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Reply>(ct) ?? throw new JsonException();
    }

    private sealed record Reply(string? MessageId, string? TotalResult, Header? GroupHeader, Instruction[]? InstructionsInfo);
    private sealed record Header(Money? TotalTrxAmount);
    private sealed record Money(decimal Amount, string Currency);
    private sealed record Instruction(string? Result, Reference? Identifications, Money? TrxAmount);
    private sealed record Reference(string? EndToEnd);
}
