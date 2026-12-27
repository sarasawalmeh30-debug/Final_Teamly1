using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Services;

public class Step
{
    public int Version { get; set; }
    public string ActionName { get; set; } = "";
    public string? Note { get; set; }
    public decimal Amount { get; set; }
    public DateTime? Pickup { get; set; }
    public bool Consent { get; set; }
    public string? Signature { get; set; }
    public List<Piece> Items { get; set; } = [];
    public List<Finding> Findings { get; set; } = [];
    public List<IFormFile> Photos { get; set; } = [];
}

public static class Fulfillment
{
    private static bool Local(HttpContext context) => context.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment()
        && context.Connection.RemoteIpAddress is { } ip && System.Net.IPAddress.IsLoopback(ip);

    /// <summary>On the developer's own computer, a service can be finished before its date to try the last steps.</summary>
    public static bool CanSimulateFinish(this Booking b, HttpContext context) => b.Stage == "Confirmed" && b.Mode == FulfillmentType.ServiceOnly
        && b.DepositPaid && DateTime.UtcNow < b.Starts && Local(context);

    public static IQueryable<int> TestPickupIds(this TeamlyDbContext db, HttpContext context, string clientId)
    {
        var local = Local(context);
        return db.Bookings.Where(b => local && b.Request.Project.ClientUserId == clientId
            && b.Request.Status == RequestStatus.Accepted && b.Mode == FulfillmentType.DeliveryAndReturn
            && b.Stage == "In use" && b.Ends > DateTime.UtcNow && b.DepositPaid
            && b.Payments.Any(p => p.PaymentType == "Deposit" && p.Status == "SimulatedCompleted"))
            .Select(b => b.Id);
    }

    public static Piece[] Pieces(this Booking b) => JsonSerializer.Deserialize<Piece[]>(b.Inventory ?? "[]")!;
    public static bool Rental(this Booking b) => b.Mode == FulfillmentType.DeliveryAndReturn;
    public static decimal Due(this Booking b) => b.Due(b.Request.PackageCount);
    public static decimal Due(this Booking b, int packages) => b.Stage switch {
        "Booking agreement" or "Awaiting client signature" or "Deposit due" when !b.DepositPaid =>
            b.Terms.Due(packages) + b.Terms.Commission(packages),
        "Balance due" => b.Terms.Total(packages) - b.Received, "Compensation due" or ClaimDeadlines.Unpaid => b.Claim, _ => 0 };
    public static Agreement? PendingSignature(this Booking b) => b.Stage == "Awaiting client signature"
        ? b.Agreements.Where(a=>a.ClientId==null && a.Objection==null).MaxBy(a=>a.Version) : null;

    // Track the outbound trip independently of later payment and return stages.
    /// <summary>The payment method as pages show it. The stored value keeps the name of the JoPACC environment.</summary>
    public static string ShownMethod(this string method) =>
        method.Replace("sandbox", "", StringComparison.OrdinalIgnoreCase).Trim(' ', '·');

    public static string Outbound(this Booking b)
    {
        if(b.Agreements.Any(a=>a.Kind=="Delivery agreement" && a.ConfirmedAt!=null)) return "Completed";
        if(b.PendingSignature()?.Kind=="Delivery agreement") return "Awaiting client signature";
        return b.Stage switch {
            "On the way" => "On the way",
            "On site" => "Arrived",
            "Delivery agreement" => "Awaiting provider signature",
            _ => "Pending"
        };
    }
    public static string[] Actions(this Booking b, string actor) => (actor,b.Stage) switch
    {
        // The deposit comes first. The provider signs after it is recorded, then the client signs.
        ("Provider","Booking agreement") when !b.DepositPaid && b.Due()>0 => [],
        ("Provider","Booking agreement" or "Delivery agreement" or "Completion agreement" or "Return agreement" or "Compensation agreement") => ["Sign agreement"],
        ("Client","Awaiting client signature") => ["Countersign","Object"],
        // A service without delivery has three last steps: the client says it is finished, the provider writes the amount and signs, the client signs.
        ("Client","Confirmed") when b.Mode==FulfillmentType.ServiceOnly && DateTime.UtcNow >= b.Starts => ["Service finished"],
        ("Client","In progress") => ["Service finished"],
        // A booking is confirmed only after both signatures, so the trip cannot start before them.
        ("Provider","Confirmed" or "Preparing") when b.DepositPaid && b.Mode!=FulfillmentType.ServiceOnly => ["Start delivery"],
        ("Provider","On the way" or "Collecting") => ["Arrived"],
        ("Provider","On site") => ["Delivered / installed"],
        ("Client","In use") when DateTime.UtcNow >= b.Ends => ["Request pickup"],
        ("Provider","Pickup requested") => ["Schedule pickup"],
        ("Provider","Pickup scheduled") => ["Start pickup"],
        ("Provider","Inspecting") => ["Record inspection"],
        ("Client","Claim review") => ["Accept claim","Dispute"],
        ("Admin","Disputed") => ["Decide claim","Request evidence"],
        ("Admin","Compensation due") when b.ClaimOverdue() => ["Close as unpaid"],
        ("Provider","Compensation due" or ClaimDeadlines.Unpaid) => ["Compensation received"],
        ("Client" or "Provider","Evidence requested") => ["Provide evidence"],
        ("Client" or "Provider","Disputed") => ["Provide evidence"],
        _ => []
    };

    public static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidDataException(error);
    }

    static string Inspect(Booking b, Step s)
    {
        var items = b.Pieces();
        Check(items.Length > 0 && items.Length == s.Findings.Count, "Inspect every item.");
        var lines = new List<string>();
        var rules = b.Terms.Rules;
        var counts = new int[rules.Length];
        decimal total = 0;
        for (int i=0;i<items.Length;i++)
        {
            var item = items[i];
            var f = s.Findings[i];
            Check(f.Item == item.Item && f.Returned >= 0 && f.Returned <= item.Quantity && f.Damaged >= 0 &&
                f.Damaged <= f.Returned, "Check returned and damaged quantities.");
            lines.Add($"{item.Item} · delivered {item.Quantity}, returned {f.Returned}, damaged {f.Damaged}, missing {item.Quantity-f.Returned} · {f.Note}");
            void Charge(int quantity, int? index, bool missing)
            {
                if (quantity == 0) return;
                Check(!string.IsNullOrWhiteSpace(f.Note), "Describe the issue.");
                if (index == null) { lines.Add("No fee claimed"); return; }
                int j = index.Value;
                Check(j>=0 && j<rules.Length, "Invalid fee.");
                var rule = rules[j];
                Check(rule.Item.Trim().Equals(item.Item.Trim(),StringComparison.OrdinalIgnoreCase) &&
                    IsMissing(rule) == missing && (counts[j]+=quantity)<=rule.Quantity, "Fee must match the signed terms and quantity.");
                total += rule.Fee*quantity;
                lines.Add($"{rule.Damage} · {quantity} × {rule.Fee} JOD");
            }
            Charge(f.Damaged,f.DamageRule,false);
            Charge(item.Quantity-f.Returned,f.MissingRule,true);
        }
        b.Inspection = string.Join("\n",lines);
        b.Claim = total;
        return b.Inspection + $"\nClaim {total} JOD";
    }
    public static bool IsMissing(DamageRule r) => new[]{"missing","lost","loss","نقص","مفقود","فقدان","ضياع"}
        .Any(x=>r.Damage.Contains(x,StringComparison.OrdinalIgnoreCase));

    static void AfterBalance(Booking b) => b.Stage = b.Balance > 0 ? "Balance due" : b.Rental() ? "In use" : "Completed";

    static void Payment(Booking b, decimal amount, string kind, string? reference)
    {
        if(kind=="Compensation") b.ClaimPaid = true;
        else if(kind!="TEAMLY fee") b.Received += amount;
        b.Payments.Add(new PaymentRecord { ProjectId=b.Request.ProjectId, ClientUserId=b.Request.Project.ClientUserId,
            Amount=amount, Method=reference==null?"Cash":"JoPACC sandbox", ProviderReference=reference,
            Status=reference==null?"Paid":"SimulatedCompleted", PaymentType=kind, BalanceAfter=b.Balance });
    }

    public static async Task Paid(TeamlyDbContext db, Booking b, string reference)
    {
        var amount = b.Due();
        Check(amount>0, "No payment due.");
        var closed = b.Stage == ClaimDeadlines.Unpaid;
        var kind = closed ? "Compensation" : b.Stage.Split(' ')[0];
        if (b.Stage is "Booking agreement" or "Awaiting client signature" or "Deposit due")
        {
            kind = "Deposit + TEAMLY fee";
            Payment(b,b.Deposit,"Deposit",reference);
            var fee = amount - b.Deposit;
            if (fee > 0) Payment(b,fee,"TEAMLY fee",reference);
            b.DepositPaid = true;
            if (b.Stage == "Deposit due") b.Stage = "Confirmed";
        }
        else
        {
            Payment(b,amount,kind,reference);
            if(kind=="Balance") AfterBalance(b);
            else b.Stage=closed ? "Completed" : "Compensation agreement";
        }
        await Log(db,b,b.Request.Project.ClientUserId,"Client",kind+" · paid",$"{amount} JOD",[]);
    }

    public static async Task Advance(TeamlyDbContext db, Booking b, Step s, string user, string actor, List<BookingProof> photos, byte[]? signature, bool testPickup = false, bool testFinish = false)
    {
        var earlyPickup = testPickup && actor == "Client" && b.Stage == "In use" && b.Rental()
            && s.ActionName == "Request pickup" && DateTime.UtcNow < b.Ends;
        Check(b.Version==s.Version && (earlyPickup || testFinish || b.Actions(actor).Contains(s.ActionName)),"This action is no longer available.");
        var note = s.Note?.Trim() ?? "";
        Check(note.Length<=2000 && s.Amount>=0 && decimal.Round(s.Amount,2)==s.Amount,"Check the amount and note.");
        if(s.ActionName is "Object" or "Dispute" or "Decide claim" or "Request evidence" or "Provide evidence" or "Close as unpaid")
            Check(note.Length>0,"Explain your decision.");
        if(s.ActionName is "Delivered / installed" or "Record inspection") Check(photos.Count>0,"A photo is required.");
        if(s.ActionName is "Sign agreement" or "Countersign" or "Delivered / installed" or "Record inspection") Check(s.Consent && signature is {Length:>0},"Sign first.");
        // Adds a version signed by the provider. It is complete only after the client signs the same version.
        void Sign()
        {
            Check(s.Amount==0 || (b.Stage is "Delivery agreement" or "Completion agreement" && s.Amount<=b.Balance),"Check the cash amount.");
            var r=b.Request;
            b.Agreements.Add(new Agreement { Version=b.Version+1, ProviderId=user, ProviderSignature=signature!, Kind=b.Stage,
                Cash=s.Amount, Details=$"{r.Project.Name} · {r.Provider.DisplayBusinessName} / {r.Project.Client.DisplayName}\n{b.Terms.Service} · {b.Mode} · {b.Location} · {b.Notes}\n{b.Starts.AddHours(3):dd MMM yyyy h:mm tt} — {b.Ends.AddHours(3):dd MMM yyyy h:mm tt} (Amman)\n{(b.Choices is null ? "" : "Client choices: "+ServiceOptions.Line(b.Choices)+"\n")}Price {b.Total} JOD ({(b.Terms.PerItem ? $"base price {b.Terms.Price} JOD" : $"{r.PackageCount} × {b.Terms.Price} JOD")}{(b.Terms.Extras>0 ? $" + options {b.Terms.Extras} JOD" : "")}) · recorded {b.Received} · cash acknowledged on signature {s.Amount} · remaining {b.Balance-s.Amount}\n{string.Join(", ",b.Pieces().Select(p=>$"{p.Item} × {p.Quantity}"))}\n{b.Inspection}\nCompensation {b.Claim} JOD · paid {b.ClaimPaid}\n{note}" });
            b.Stage="Awaiting client signature";
        }
        switch(s.ActionName)
        {
            case "Sign agreement":
                Check(b.Stage!="Booking agreement" || note.Length>0,"Tell the client when you will arrive.");
                Sign(); break;
            case "Object":
            case "Countersign":
                // Paying between signatures advances the booking version, not the signed document.
                var a=b.PendingSignature() ?? throw new InvalidDataException("No signature pending.");
                if(s.ActionName=="Object")
                {
                    a.Objection=note;
                    b.Stage=a.Kind switch {
                        // The provider corrects the photos, items and amounts, then signs again.
                        "Delivery agreement" => "On site",
                        "Return agreement" => b.Claim>0 && !b.ClaimPaid ? "Disputed" : "Inspecting",
                        _ => a.Kind };
                    await WorkflowNotices.ReportIssue(db,b,a);
                    break;
                }
                a.ClientId=user; a.ClientSignature=signature; a.ConfirmedAt=DateTime.UtcNow;
                if(a.Cash>0) Payment(b,a.Cash,"Cash receipt",null);
                if(a.Kind=="Booking agreement") b.Stage=b.DepositPaid ? "Confirmed" : "Deposit due";
                else if(a.Kind is "Delivery agreement" or "Completion agreement") AfterBalance(b);
                // Signing a return that lists damage accepts its compensation.
                else b.Stage=a.Kind=="Return agreement" && b.Claim>0 && !b.ClaimPaid ? "Compensation due" : "Completed";
                break;
            case "Service finished":
                if (testFinish) note = ("Service end simulated. " + note).TrimEnd();
                b.Stage="Completion agreement"; break;
            case "Start delivery": b.Stage="On the way"; break;
            case "Arrived": b.Stage=b.Stage=="Collecting"?"Inspecting":"On site"; break;
            case "Delivered / installed":
                Check(b.DepositPaid && s.Amount<=b.Balance,"Cash cannot exceed the remaining service balance.");
                if(b.Rental())
                {
                    Check(s.Items.Count is >0 and <=100 && s.Items.All(i=>!string.IsNullOrWhiteSpace(i.Item) && i.Quantity is >0 and <=10000)
                        && s.Items.Select(i=>i.Item.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count()==s.Items.Count,"List the items and quantities.");
                    b.Inventory=JsonSerializer.Serialize(s.Items);
                }
                b.Stage="Delivery agreement";
                Sign(); break;
            case "Request pickup":
                if (earlyPickup) note = ("Rental end simulated. " + note).TrimEnd();
                b.Stage="Pickup requested"; break;
            case "Schedule pickup":
                b.PickupAt=s.Pickup?.AddHours(-3);
                Check(b.PickupAt>=DateTime.UtcNow,"Select a future pickup time.");
                note+=$" · {s.Pickup:dd MMM yyyy h:mm tt} Amman"; b.Stage="Pickup scheduled"; break;
            case "Start pickup": b.Stage="Collecting"; break;
            case "Record inspection":
                var inspection=Inspect(b,s);
                b.Stage="Return agreement";
                Sign();
                note+="\n"+inspection; break;
            case "Accept claim": b.Stage="Compensation due"; break;
            case "Dispute": case "Provide evidence":
                b.Stage="Disputed"; await WorkflowNotices.Admins(db,"Review dispute",note,$"/Bookings/Details/{b.Id}"); break;
            case "Request evidence": b.Stage="Evidence requested"; break;
            case "Close as unpaid": note+=$" · {b.Claim} JOD unpaid"; b.Stage=ClaimDeadlines.Unpaid; break;
            case "Compensation received":
                // The provider confirms money taken outside the site, so the client is no longer held back.
                note=$"{b.Claim} JOD · {note}".TrimEnd(' ','·');
                Payment(b,b.Claim,"Compensation",null);
                b.Stage=b.Stage==ClaimDeadlines.Unpaid ? "Completed" : "Compensation agreement"; break;
            case "Decide claim":
                Check(s.Amount<=b.Claim,"Decision exceeds the claim.");
                note+=$" · {b.Claim} → {s.Amount} JOD"; b.Claim=s.Amount;
                b.Stage=b.Claim>0?"Compensation due":"Return agreement"; break;
        }
        await Log(db,b,user,actor,s.ActionName,note,photos);
    }

    static async Task Log(TeamlyDbContext db, Booking b, string user, string actor,string action,string note,List<BookingProof> photos)
    {
        b.Events.Add(new BookingEvent { ActorId=user, Actor=actor, Action=action, Note=note, Version=++b.Version, Proofs=photos });
        b.StartDeadline();
        var title = action=="Countersign" && b.Outbound()=="Completed" && (b.Stage is "In use" or "Balance due" || b.Stage=="Completed" && !b.Rental())
            ? "Delivery completed" : action+" · "+b.Stage;
        WorkflowNotices.Both(db,b,action=="Object" ? $"Client reported a problem · {b.Stage}" : title);
        if(b.Stage is not ("Completed" or ClaimDeadlines.Unpaid)) return;
        var project=b.Request.Project;
        if(!await db.ProjectRequests.AnyAsync(r=>r.ProjectId==project.Id && r.Id!=b.RequestId &&
            (r.Status==RequestStatus.Pending || r.Status==RequestStatus.Accepted && (r.Booking==null || r.Booking.Stage!="Completed" && r.Booking.Stage!=ClaimDeadlines.Unpaid))))
        { project.Status=ProjectStatus.Completed; project.UpdatedAt=DateTime.UtcNow; }
    }
}