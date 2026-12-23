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
        ViewBag.Offers=Actor=="Provider"?await db.Offers.Where(o=>o.Provider.UserId==Uid && o.State=="Approved" && o.ServiceCategory.IsActive).ToListAsync():new List<ServiceOffer>();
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
        if(r==null || o==null || r.ScheduledFor==null) return Conflict();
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
        ViewBag.Photos=(await db.Proofs.Where(p=>p.BookingEvent.BookingId==id).Select(p=>new {p.BookingEventId,p.Id}).ToListAsync())
            .ToLookup(p=>p.BookingEventId,p=>p.Id);
        if(agreement==null) return View(b);
        var a=b.Agreements.SingleOrDefault(a=>a.Id==agreement);
        if(a==null) return NotFound();
        a.Booking=b;
        return View("Contract",a);
    }

    public async Task<IActionResult> Proof(int id)
    {
        var data=await db.Proofs.Where(p=>p.Id==id && Visible.Select(b=>b.Id).Contains(p.BookingEvent.BookingId))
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
            await Fulfillment.Advance(db,b,s,Uid,Actor,photos,signature,testPickup);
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