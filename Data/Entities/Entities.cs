using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace TEAMLY.Web.Models;

public class AppUser : IdentityUser
{
    [MaxLength(120)] public string DisplayName { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>The last workspace page this account opened.</summary>
    [MaxLength(600)] public string? LastPage { get; set; }
    public ClientProfile? ClientProfile { get; set; }
    public ProviderProfile? ProviderProfile { get; set; }
}

public class ClientProfile
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    [MaxLength(160)] public string? Location { get; set; }
    public ICollection<Project> Projects { get; set; } = new List<Project>();
}

public class ServiceCategory
{
    public FulfillmentType FulfillmentType { get; set; }
    public int Id { get; set; }
    [MaxLength(80)] public string Name { get; set; } = "";
    [MaxLength(90)] public string Slug { get; set; } = "";
    [MaxLength(400)] public string Description { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public ICollection<ProviderProfile> Providers { get; set; } = new List<ProviderProfile>();
    public ICollection<Project> Projects { get; set; } = new List<Project>();
}

public class ProviderProfile
{
    [MaxLength(32)] public string ApprovalStatus { get; set; } = "Approved";
    public string? ReviewReason { get; set; }
    public List<ServiceOffer> Offers { get; set; } = [];
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    [MaxLength(160)] public string DisplayBusinessName { get; set; } = "";
    [MaxLength(80)] public string ProviderType { get; set; } = "Individual";
    [MaxLength(600)] public string ServiceCategory { get; set; } = "";
    public int? ServiceCategoryId { get; set; }
    public ServiceCategory? Category { get; set; }
    [MaxLength(160)] public string Location { get; set; } = "";
    [MaxLength(2000)] public string Description { get; set; } = "";
    /// <summary>The person who registered a company account.</summary>
    [MaxLength(120)] public string? Representative { get; set; }
    [MaxLength(120)] public string? Tagline { get; set; }
    [MaxLength(250)] public string? AdditionalServices { get; set; }
    [MaxLength(2000)] public string? ProtectedGmailAppPassword { get; set; }
    public decimal? StartingPrice { get; set; }
    [MaxLength(16)] public string PricingUnit { get; set; } = "package";
    public int PricingQuantity { get; set; } = 1;
    /// <summary>Shows the lowest price in the service terms as the starting price. Terms that still use this profile's own unit keep it.</summary>
    public void ListPrice(IReadOnlyCollection<Terms> terms)
    {
        if (!SetsPrice(terms)) return;
        var lowest = terms.MinBy(x => x.From)!;
        StartingPrice = lowest.From; PricingUnit = lowest.PerItem ? "item" : lowest.Unit!; PricingQuantity = 1;
    }
    /// <summary>True when the service terms hold the prices, so the profile has no price of its own to edit.</summary>
    public static bool SetsPrice(IReadOnlyCollection<Terms> terms) => terms.Count > 0 && terms.All(x => x.PerItem || x.Unit is not null);
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<ProjectRequest> Requests { get; set; } = new List<ProjectRequest>();
    public ICollection<CompanyEmployee> Employees { get; set; } = new List<CompanyEmployee>();
    public ICollection<PortfolioItem> Portfolio { get; set; } = new List<PortfolioItem>();
    public ICollection<ProviderExperience> Experiences { get; set; } = new List<ProviderExperience>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
    public ICollection<ProviderSubscription> Subscriptions { get; set; } = new List<ProviderSubscription>();
}

public class CompanyEmployee
{
    public int Id { get; set; }
    public int CompanyProviderProfileId { get; set; }
    public ProviderProfile Company { get; set; } = null!;
    public string? UserId { get; set; }
    public AppUser? User { get; set; }
    [MaxLength(120)] public string Name { get; set; } = "";
    [MaxLength(256)] public string Email { get; set; } = "";
    [MaxLength(100)] public string Position { get; set; } = "Team member";
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;
    public ICollection<CompanyRequestAssignment> RequestAssignments { get; set; } = new List<CompanyRequestAssignment>();
}

public class PortfolioItem
{
    public int Id { get; set; }
    public int ProviderProfileId { get; set; }
    public ProviderProfile Provider { get; set; } = null!;
    [MaxLength(160)] public string Title { get; set; } = "";
    [MaxLength(600)] public string Description { get; set; } = "";
    [MaxLength(500)] public string AssetUrl { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsPublished { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Project
{
    public int Id { get; set; }
    public string ClientUserId { get; set; } = "";
    public AppUser Client { get; set; } = null!;
    [MaxLength(180)] public string Name { get; set; } = "";
    [MaxLength(1000)] public string? Description { get; set; }
    [MaxLength(160)] public string Location { get; set; } = "";
    [MaxLength(100)] public string ServiceCategory { get; set; } = "";
    public int? ServiceCategoryId { get; set; }
    public ServiceCategory? Category { get; set; }
    public decimal? Budget { get; set; }
    public DateTime? EventDate { get; set; }
    public ProjectStatus Status { get; set; } = ProjectStatus.Draft;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<ProjectRequest> Requests { get; set; } = new List<ProjectRequest>();
    public ICollection<Conversation> Conversations { get; set; } = new List<Conversation>();
    public ICollection<PaymentRecord> Payments { get; set; } = new List<PaymentRecord>();
}

public enum ProjectStatus { Draft, Open, InProgress, Completed, Cancelled }

public class ProjectRequest
{
    public int PackageCount { get; set; } = 1;
    public Booking? Booking { get; set; }
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public int ProviderProfileId { get; set; }
    public ProviderProfile Provider { get; set; } = null!;
    [MaxLength(1000)] public string? Message { get; set; }
    public DateTime? ScheduledFor { get; set; }
    public int ScheduledDurationHours { get; set; } = 1;
    public DateTime? ResponseDueAt { get; set; }
    public DateTime? ExpiredAt { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RespondedAt { get; set; }
    public ICollection<RequestStatusHistory> History { get; set; } = new List<RequestStatusHistory>();
    public ICollection<CompanyRequestAssignment> CompanyAssignments { get; set; } = new List<CompanyRequestAssignment>();
}

public class CompanyRequestAssignment
{
    public int Id { get; set; }
    public int ProjectRequestId { get; set; }
    public ProjectRequest Request { get; set; } = null!;
    public int CompanyEmployeeId { get; set; }
    public CompanyEmployee Employee { get; set; } = null!;
    [MaxLength(1000)] public string? CompanyNote { get; set; }
    [MaxLength(20)] public string Status { get; set; } = "Pending";
    [MaxLength(64)] public string TokenHash { get; set; } = "";
    public DateTime TokenExpiresAt { get; set; }
    public DateTime? RespondedAt { get; set; }
    public bool InvitationEmailSent { get; set; }
    [MaxLength(500)] public string? InvitationEmailError { get; set; }
}

public class ProviderSlotReservation
{
    public int Id { get; set; }
    public int ProviderProfileId { get; set; }
    public ProviderProfile Provider { get; set; } = null!;
    public string ClientUserId { get; set; } = "";
    public AppUser Client { get; set; } = null!;
    public DateTime ScheduledFor { get; set; }
    public int DurationHours { get; set; } = 1;
    public DateTime ExpiresAt { get; set; }
    public int? ProjectRequestId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public enum RequestStatus { Pending, Accepted, Rejected, Withdrawn, Expired }

public class RequestStatusHistory
{
    public int Id { get; set; }
    public int ProjectRequestId { get; set; }
    public ProjectRequest Request { get; set; } = null!;
    public string? ChangedByUserId { get; set; }
    public AppUser? ChangedBy { get; set; }
    public RequestStatus? PreviousStatus { get; set; }
    public RequestStatus NewStatus { get; set; }
    [MaxLength(300)] public string? Note { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

public class Conversation
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [MaxLength(100)] public string? RoomName { get; set; }
    public ICollection<ConversationParticipant> Participants { get; set; } = new List<ConversationParticipant>();
    public ICollection<Message> Messages { get; set; } = new List<Message>();
}

public class ConversationParticipant
{
    public int ConversationId { get; set; }
    public Conversation Conversation { get; set; } = null!;
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
}

/// <summary>One video meeting of a project chat. It opens only after the deposits are paid.</summary>
public class Meeting
{
    public int Id { get; set; }
    public int ConversationId { get; set; }
    public Conversation Conversation { get; set; } = null!;
    [MaxLength(450)] public string StartedByUserId { get; set; } = "";
    public AppUser StartedBy { get; set; } = null!;
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    /// <summary>When someone last left. Empty while the meeting is open.</summary>
    public DateTime? EndedAt { get; set; }
}

public class Message
{
    public int Id { get; set; }
    public int ConversationId { get; set; }
    public Conversation Conversation { get; set; } = null!;
    public string SenderUserId { get; set; } = "";
    public AppUser Sender { get; set; } = null!;
    [MaxLength(4000)] public string Body { get; set; } = "";
    [MaxLength(500)] public string? AttachmentUrl { get; set; }
    [MaxLength(255)] public string? AttachmentName { get; set; }
    [MaxLength(100)] public string? AttachmentContentType { get; set; }
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
}

public class ContactMessage
{
    public int Id { get; set; }
    [MaxLength(120)] public string Name { get; set; } = "";
    [MaxLength(256)] public string Email { get; set; } = "";
    [MaxLength(120)] public string Subject { get; set; } = "";
    [MaxLength(2000)] public string Body { get; set; } = "";
    [MaxLength(40)] public string Source { get; set; } = "Contact Us";
    [MaxLength(30)] public string Status { get; set; } = "New";
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public List<ContactReply> Replies { get; set; } = [];
}

/// <summary>An admin's answer to a contact message. Saved only after its email was sent.</summary>
public class ContactReply
{
    public int Id { get; set; }
    public int ContactMessageId { get; set; }
    [MaxLength(450)] public string AdminUserId { get; set; } = "";
    [MaxLength(2000)] public string Body { get; set; } = "";
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
}

public class Notification
{
    public const string ReviewEmail = "provider-review-email";
    [MaxLength(280)] public string? Link { get; set; }
    public DateTime? EmailDue { get; set; }
    public int EmailAttempts { get; set; }
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    [MaxLength(100)] public string Kind { get; set; } = "";
    [MaxLength(240)] public string Title { get; set; } = "";
    [MaxLength(1000)] public string Body { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
}

public class PaymentRecord
{
    public int? BookingId { get; set; }
    public Booking? Booking { get; set; }
    [MaxLength(32)] public string PaymentType { get; set; } = "Project";
    [MaxLength(32)] public string Method { get; set; } = "Online";
    [Microsoft.EntityFrameworkCore.Precision(18,2)] public decimal? BalanceAfter { get; set; }
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public string ClientUserId { get; set; } = "";
    public AppUser Client { get; set; } = null!;
    public decimal Amount { get; set; }
    [MaxLength(3)] public string Currency { get; set; } = "JOD";
    [MaxLength(30)] public string Status { get; set; } = "Pending";
    [MaxLength(120)] public string? ProviderReference { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class ProviderSubscription
{
    public int Id { get; set; }
    public int ProviderProfileId { get; set; }
    public ProviderProfile Provider { get; set; } = null!;
    [MaxLength(80)] public string PlanName { get; set; } = "";
    public decimal Price { get; set; }
    [MaxLength(3)] public string Currency { get; set; } = "JOD";
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RenewsAt { get; set; }
    [MaxLength(30)] public string Status { get; set; } = "Pending";
}

public class Review
{
    public int Id { get; set; }
    public int ProviderProfileId { get; set; }
    public ProviderProfile Provider { get; set; } = null!;
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public string ReviewerUserId { get; set; } = "";
    public AppUser Reviewer { get; set; } = null!;
    [Range(1, 5)] public int Rating { get; set; }
    [MaxLength(1200)] public string Comment { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class AiConversation
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    [MaxLength(180)] public string Title { get; set; } = "New project chat";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<AiMessage> Messages { get; set; } = new List<AiMessage>();
}

public class AiMessage
{
    public int Id { get; set; }
    public int AiConversationId { get; set; }
    public AiConversation Conversation { get; set; } = null!;
    [MaxLength(20)] public string Role { get; set; } = "user";
    [MaxLength(6000)] public string Content { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
