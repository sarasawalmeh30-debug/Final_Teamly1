using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using TEAMLY.Web.Data;
using TEAMLY.Web.Models;
using TEAMLY.Web.Services;
using static TEAMLY.Web.Services.Fulfillment;

namespace TEAMLY.Web.Controllers;

[Authorize(Roles="Admin,Client,IndividualProvider,CompanyProvider"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public class BookingsController(TeamlyDbContext db) : Controller
{
    string Uid => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    string Actor => User.IsInRole("Admin")?"Admin":User.IsInRole("Client")?"Client":"Provider";
    IQueryable<ProjectRequest> Requests => db.ProjectRequests.Where(r=>r.Status==RequestStatus.Accepted &&
        (Actor=="Admin" || (Actor=="Client" ? r.Project.ClientUserId==Uid : r.Provider.UserId==Uid)));
    IQueryable<Booking> Visible => db.Bookings.Where(b=>Requests.Select(r=>r.Id).Contains(b.RequestId));

    public async Task<IActionResult> Index(int? projectId,bool claims=false)
    {
        if (Actor == "Client") return RedirectToAction("Index","Payment",new {area="Client",projectId});
        ViewBag.Actor=Actor;
        var q=Requests.Where(r=>projectId==null || r.ProjectId==projectId);
        ViewData["ClaimsTable"]=Actor=="Admin" && claims;
        q=q.Include(r=>r.Project.Client);
        if(claims) q=q.Where(r=>r.Booking!=null && r.Booking.Inspection!=null);
        ViewBag.Offers=Actor=="Provider"?(await db.Offers.Where(o=>o.Provider.UserId==Uid && o.State=="Approved" && o.ServiceCategory.IsActive).ToListAsync()).Where(o=>!o.Terms.PerItem || o.Terms.Price>0).ToList():new List<ServiceOffer>();
        return View(await q.AsNoTracking().AsSplitQuery().Include(r=>r.Booking).ThenInclude(b=>b!.Agreements).Include(r=>r.Project.Payments.Where(p=>p.BookingId==null))
            .Include(r=>r.Provider).OrderByDescending(r=>r.Id).ToListAsync());
    }

    [HttpPost,ValidateAntiForgeryToken,Authorize(Roles="IndividualProvider,CompanyProvider")]
    public async Task<IActionResult> AttachOffer(int id,int offerId)
    {
        await using var tx=await db.Database.BeginTransactionAsync();
        var provider=await db.ProviderProfiles.SingleAsync(p=>p.UserId==Uid);
        await db.LockProviderSchedule(provider.Id);
        var r=await Requests.Include(x=>x.Project).Include(x=>x.Provider).SingleOrDefaultAsync(x=>x.Id==id && x.Booking==null &&
            x.Project.Status!=ProjectStatus.Completed && !x.Project.Payments.Any(p=>p.BookingId==null && (p.Status=="Paid" || p.Status=="SimulatedCompleted")));
        var o=await db.Offers.Include(o=>o.ServiceCategory).SingleOrDefaultAsync(o=>o.ProviderId==provider.Id && o.Id==offerId && o.ServiceCategory.IsActive && o.State=="Approved");
        if(r==null || o==null || r.ScheduledFor==null || o.Terms.PerItem && o.Terms.Price<=0) return Conflict();
        var start=r.ScheduledFor.Value;
        r.Booking=new Booking { Snapshot=o.Content,OfferId=o.Id,Starts=start,Ends=start.AddHours(r.ScheduledDurationHours),
            Mode=o.Terms.Override??o.ServiceCategory.FulfillmentType,Location=r.Project.Location };
        await db.SaveChangesAsync();
        WorkflowNotices.Both(db,r.Booking,"Booking terms available");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return RedirectToAction("Details",new {id=r.Booking.Id});
    }

    [HttpGet]
    public async Task<IActionResult> Version(int id)
    {
        var row = await Visible.Where(b=>b.Id==id).Select(b=>new { b.Version }).SingleOrDefaultAsync();
        return row==null ? NotFound() : Json(row);
    }

    [HttpGet]
    public async Task<IActionResult> Versions() =>
        Json(await Visible.Select(b => new {b.Id, b.Version}).ToListAsync());

    public async Task<IActionResult> Details(int id,int? agreement=null)
    {
        var b=await Visible.AsNoTracking().AsSplitQuery().Include(b=>b.Request.Project.Client).Include(b=>b.Request.Provider)
            .Include(b=>b.Agreements).Include(b=>b.Events).Include(b=>b.Payments).SingleOrDefaultAsync(b=>b.Id==id);
        if(b==null) return NotFound();
        ViewBag.Actor=Actor;
        // Each party sees its own conversation with TEAMLY. Only admins see both.
        var actor=Actor;
        ViewBag.Messages=await db.IssueMessages.AsNoTracking().Include(m=>m.IssueReport).Where(m=>m.IssueReport.Agreement.BookingId==id
            && (actor=="Admin" || m.Audience=="Both" || m.Audience==actor || m.Sender==actor)).OrderBy(m=>m.Id).ToListAsync();
        ViewBag.Photos=(await db.Proofs.Where(p=>p.BookingEvent.BookingId==id).Select(p=>new {p.BookingEventId,p.Id}).ToListAsync())
            .ToLookup(p=>p.BookingEventId,p=>p.Id);
        ViewBag.StylePhotos=await db.RequestPhotos.Where(p=>p.BookingId==id).OrderBy(p=>p.Id).Select(p=>p.Id).ToListAsync();
        if(agreement==null) return View(b);
        var a=b.Agreements.SingleOrDefault(a=>a.Id==agreement);
        if(a==null) return NotFound();
        a.Booking=b;
        return View("Contract",a);
    }

    /// <summary>One printable record of a compensation claim: agreements, signatures, photos, decisions and payments.</summary>
    public async Task<IActionResult> CaseFile(int id)
    {
        var b=await Visible.AsNoTracking().AsSplitQuery().Include(b=>b.Request.Project.Client).Include(b=>b.Request.Provider)
            .Include(b=>b.Agreements).Include(b=>b.Events).Include(b=>b.Payments).SingleOrDefaultAsync(b=>b.Id==id && b.Inspection!=null);
        if(b==null) return NotFound();
        ViewBag.Photos=(await db.Proofs.Where(p=>p.BookingEvent.BookingId==id).Select(p=>new {p.BookingEventId,p.Id}).ToListAsync())
            .ToLookup(p=>p.BookingEventId,p=>p.Id);
        return View(b);
    }

    /// <summary>Answers a TEAMLY message about a reported agreement. Only admins can read the answer.</summary>
    [HttpPost,ValidateAntiForgeryToken,Authorize(Roles="Client,IndividualProvider,CompanyProvider")]
    public async Task<IActionResult> ReplyReport(int id,int reportId,string? body)
    {
        var actor=Actor;
        var report=await db.IssueReports.Include(r=>r.Agreement).SingleOrDefaultAsync(r=>r.Id==reportId && r.Agreement.BookingId==id
            && Visible.Any(b=>b.Id==id) && r.Messages.Any(m=>m.Audience=="Both" || m.Audience==actor));
        if(report==null) return NotFound();
        body=body?.Trim();
        if(string.IsNullOrEmpty(body) || body.Length>1000) TempData["Error"]="Write a message of up to 1000 characters.";
        else if(report.Status=="Resolved") TempData["Error"]="This report is already resolved.";
        else
        {
            db.IssueMessages.Add(new IssueMessage { IssueReportId=report.Id, SenderUserId=Uid, Sender=actor, Audience="Admin", Body=body });
            await WorkflowNotices.Admins(db,$"{actor} replied to a report · #{id}",body,$"/Admin/Important/Index?open={report.AgreementId}");
            await db.SaveChangesAsync();
        }
        return RedirectToAction("Details",new {id});
    }

    public async Task<IActionResult> Proof(int id)
    {
        var data=await db.Proofs.Where(p=>p.Id==id && Visible.Select(b=>b.Id).Contains(p.BookingEvent.BookingId))
            .Select(p=>p.Image).SingleOrDefaultAsync();
        return data==null?NotFound():File(data,"image/jpeg");
    }

    /// <summary>A picture the client sent with the request. The provider needs it before accepting, so pending requests count too.</summary>
    public async Task<IActionResult> Style(int id)
    {
        var actor=Actor;
        var data=await db.RequestPhotos.Where(p=>p.Id==id && (actor=="Admin" && p.BookingId!=null
            || actor=="Client" && p.Booking!.Request.Project.ClientUserId==Uid || actor=="Provider" && p.Booking!.Request.Provider.UserId==Uid))
            .Select(p=>p.Image).SingleOrDefaultAsync();
        return data==null?NotFound():File(data,"image/jpeg");
    }

    static byte[] ImageBytes(byte[] raw,bool signature)
    {
        using var codec=SKCodec.Create(new MemoryStream(raw));
        Check(codec!=null && codec.Info.Width* (long)codec.Info.Height <= (signature?1000000:20000000) &&
            codec.EncodedFormat is SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp,"Use a valid JPG, PNG or WebP image.");
        using var bitmap=SKBitmap.Decode(raw);
        Check(bitmap!=null,"Unreadable image.");
        if(signature) Check(bitmap!.Pixels.Count(p=>p.Alpha>100 && p.Red<170)>50,"Draw your signature.");
        using var data=bitmap!.Encode(signature?SKEncodedImageFormat.Png:SKEncodedImageFormat.Jpeg,88);
        return data.ToArray();
    }

    [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(32000000)]
    public async Task<IActionResult> Advance(int id,Step s)
    {
        var projectId=await Visible.Where(b=>b.Id==id).Select(b=>(int?)b.Request.ProjectId).SingleOrDefaultAsync();
        if(projectId==null) return NotFound();
        try
        {
            if(s.ActionName=="Delivered / installed") Check(Request.Form.ContainsKey("Amount") && !string.IsNullOrWhiteSpace(Request.Form["Amount"]), "Enter the cash received, or 0 if none.");
            Check(ModelState.IsValid && s.Photos.Count<=5,"Check the form fields and upload at most five photos.");
            List<BookingProof> photos=[];
            foreach(var file in s.Photos)
            {
                Check(file.Length<=10000000,"Use photos under 10 MB each.");
                using var stream=new MemoryStream();
                await file.CopyToAsync(stream);
                photos.Add(new(){Image=ImageBytes(stream.ToArray(),false)});
            }
            byte[]? signature=null;
            if(s.Signature!=null)
            {
                Check(s.Signature.StartsWith("data:image/png;base64,") && s.Signature.Length<500000,"Invalid signature.");
                signature=ImageBytes(Convert.FromBase64String(s.Signature[22..]),true);
            }
            await using var tx=await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT Id FROM Projects WITH (UPDLOCK,HOLDLOCK) WHERE Id={projectId}");
            var b=await Visible.Include(b=>b.Request.Project.Client).Include(b=>b.Request.Provider).Include(b=>b.Agreements).SingleAsync(b=>b.Id==id);
            var testPickup = Actor == "Client" && s.ActionName == "Request pickup"
                && Request.Form["SimulateEnd"] == "true" && await db.TestPickupIds(HttpContext,Uid).ContainsAsync(id);
            if(s.ActionName=="Sign agreement" && b.Stage=="Completion agreement")
                Check(!string.IsNullOrWhiteSpace(Request.Form["Amount"]), "Enter the amount received, or 0 if none.");
            var testFinish = Actor == "Client" && s.ActionName == "Service finished" && Request.Form["SimulateEnd"] == "true" && b.CanSimulateFinish(HttpContext);
            await Fulfillment.Advance(db,b,s,Uid,Actor,photos,signature,testPickup,testFinish);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch(InvalidDataException e){TempData["Error"]=e.Message;}
        catch(FormatException){TempData["Error"]="Please sign again.";}
        catch(DbUpdateConcurrencyException){TempData["Error"]="Booking updated. Review its current status.";}
        if(Actor=="Client" && s.ActionName=="Request pickup")
            return RedirectToAction("Index","DeliveryTracking",new {area="Client",projectId});
        return RedirectToAction("Details",new {id});
    }
}