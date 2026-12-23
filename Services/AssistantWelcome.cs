using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;

namespace TEAMLY.Web.Services;

public static class AssistantWelcome
{
    private const string Name = "AssistantWelcome";
    private static string Key(string id) => $"{Name}:{id}";

    public static void Register(TeamlyDbContext db, string id) =>
        db.UserTokens.Add(new IdentityUserToken<string> {
            UserId = id, LoginProvider = "TEAMLY", Name = Name, Value = "pending"
        });

    private static IQueryable<IdentityUserToken<string>> Ticket(TeamlyDbContext db, string id) =>
        db.UserTokens.Where(t => t.UserId == id && t.LoginProvider == "TEAMLY" && t.Name == Name);

    // Only the first approved login can reserve the welcome, even across devices.
    public static async Task StartLogin(TeamlyDbContext db, ISession session, string id)
    {
        session.Remove(Key(id));
        var ticket = Guid.NewGuid().ToString("N");
        if (await Ticket(db,id).Where(t => t.Value == "pending")
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.Value, ticket)) == 1)
            session.SetString(Key(id), ticket);
    }

    public static bool Pending(ISession session, string id) => session.GetString(Key(id)) != null;

    public static async Task<bool> Consume(TeamlyDbContext db, ISession session, string id)
    {
        var ticket = session.GetString(Key(id));
        if (ticket == null) return false;
        session.Remove(Key(id));
        // Two tabs can share a session, but only one can delete the ticket.
        return await Ticket(db,id).Where(t => t.Value == ticket).ExecuteDeleteAsync() == 1;
    }
}
