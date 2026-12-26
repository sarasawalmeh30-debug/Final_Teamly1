namespace TEAMLY.Web.Areas.Client.Models;

/// <summary>One project chat in the list. The client may send a few messages before the deposits are paid.</summary>
public sealed record ChatRow(int Id, int ProjectId, string Project, string Location, DateTime? EventDate, decimal Budget,
    IReadOnlyList<string> Members, bool Paid, int ClientMessages, string? LastMessage)
{
    public const int FreeMessages = 4;
    public bool CanSend => Paid || ClientMessages < FreeMessages;
    public int FreeLeft => Math.Max(0, FreeMessages - ClientMessages);
    public int UsedPercent => Paid ? 100 : Math.Min(100, ClientMessages * 100 / FreeMessages);
}

public sealed record ChatMessage(int Id, bool Mine, string Sender, string Body, string? ImageUrl, DateTime SentAt);

public sealed class ConversationPageViewModel
{
    public bool Provider { get; init; }
    public IReadOnlyList<ChatRow> Chats { get; init; } = [];
    public ChatRow? Open { get; init; }
    public IReadOnlyList<ChatMessage> Messages { get; init; } = [];
    public bool JustPaid { get; init; }
    /// <summary>A message that was refused, kept in the box.</summary>
    public string? Draft { get; init; }
    public string? Error { get; init; }
}
