using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Models;

namespace TEAMLY.Web.Data;

public class TeamlyDbContext(DbContextOptions<TeamlyDbContext> options)
    : IdentityDbContext<AppUser>(options)
{
    // Group chat unlocks only when every accepted provider has a deposit or a legacy project payment.
    public IQueryable<Project> UnlockedProjects => Projects.Where(p=>p.Requests.Any(r=>r.Status==RequestStatus.Accepted) &&
            !p.Requests.Any(r=>r.Status==RequestStatus.Accepted && (r.Booking!=null ? !r.Booking.DepositPaid :
                !p.Payments.Any(m=>m.BookingId==null && (m.Status=="Paid" || m.Status=="SimulatedCompleted")))));

    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<ServiceOffer> Offers => Set<ServiceOffer>();
    public DbSet<BookingEvent> BookingEvents => Set<BookingEvent>();
    public DbSet<BookingProof> Proofs => Set<BookingProof>();
    public DbSet<Agreement> Agreements => Set<Agreement>();
    public DbSet<ProviderDecision> ProviderDecisions => Set<ProviderDecision>();
    public DbSet<ProviderBusyTime> ProviderBusyTimes => Set<ProviderBusyTime>();

    // Serialize schedule changes for this provider until the caller commits.
    public Task LockProviderSchedule(int id) => Database.ExecuteSqlInterpolatedAsync(
        $"SELECT Id FROM ProviderProfiles WITH (UPDLOCK, HOLDLOCK) WHERE Id = {id}");

    public DbSet<ClientProfile> ClientProfiles => Set<ClientProfile>();
    public DbSet<ServiceCategory> ServiceCategories => Set<ServiceCategory>();
    public DbSet<ProviderProfile> ProviderProfiles => Set<ProviderProfile>();
    public DbSet<EmployeeTaskInvitation> EmployeeTaskInvitations => Set<EmployeeTaskInvitation>();
    public DbSet<CompanyEmployee> CompanyEmployees => Set<CompanyEmployee>();
    public DbSet<CompanyRequestAssignment> CompanyRequestAssignments => Set<CompanyRequestAssignment>();
    public DbSet<PortfolioItem> PortfolioItems => Set<PortfolioItem>();
    public DbSet<ProviderExperience> ProviderExperiences => Set<ProviderExperience>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectRequest> ProjectRequests => Set<ProjectRequest>();
    public DbSet<ProviderSlotReservation> ProviderSlotReservations => Set<ProviderSlotReservation>();
    public DbSet<RequestStatusHistory> RequestStatusHistory => Set<RequestStatusHistory>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ConversationParticipant> ConversationParticipants => Set<ConversationParticipant>();
    public DbSet<Meeting> Meetings => Set<Meeting>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();
    public DbSet<ContactReply> ContactReplies => Set<ContactReply>();
    public DbSet<IssueReport> IssueReports => Set<IssueReport>();
    public DbSet<IssueMessage> IssueMessages => Set<IssueMessage>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<StripeCheckout> StripeCheckouts => Set<StripeCheckout>();
    public DbSet<SandboxCheckout> SandboxCheckouts => Set<SandboxCheckout>();
    public DbSet<PaymentRecord> Payments => Set<PaymentRecord>();
    public DbSet<ProviderSubscription> Subscriptions => Set<ProviderSubscription>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<FollowedProject> FollowedProjects => Set<FollowedProject>();
    public DbSet<AdminNotificationRead> AdminNotificationReads => Set<AdminNotificationRead>();
    public DbSet<TeamSelection> TeamSelections => Set<TeamSelection>();
    public DbSet<RequestPhoto> RequestPhotos => Set<RequestPhoto>();
    public DbSet<TeamDraft> TeamDrafts => Set<TeamDraft>();
    public DbSet<AiConversation> AiConversations => Set<AiConversation>();
    public DbSet<AiMessage> AiMessages => Set<AiMessage>();
    public DbSet<AssistantMessage> AssistantMessages => Set<AssistantMessage>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        // Email-only review decisions share the delivery queue, never the in-app inbox.
        b.Entity<Notification>().HasQueryFilter("InboxOnly", n => n.Kind != Notification.ReviewEmail);
        b.Entity<ProjectRequest>().Property(r=>r.PackageCount).HasDefaultValue(1);
        b.Entity<Booking>().HasOne(x => x.Request).WithOne(x => x.Booking)
            .HasForeignKey<Booking>(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PaymentRecord>().HasOne(x => x.Booking).WithMany(x => x.Payments)
            .HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ServiceOffer>().HasOne(x => x.Provider).WithMany(x => x.Offers)
            .HasForeignKey(x => x.ProviderId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Agreement>().HasIndex(x => new { x.BookingId, x.Version }).IsUnique();
        b.Entity<BookingEvent>().HasIndex(x => new { x.BookingId, x.Version }).IsUnique();
        b.Entity<IssueReport>().HasIndex(x => x.AgreementId).IsUnique();
        b.Entity<EmployeeTaskInvitation>().HasIndex(x => x.TokenHash).IsUnique();

        b.Entity<ClientProfile>().HasIndex(x => x.UserId).IsUnique();
        b.Entity<ClientProfile>().HasOne(x => x.User).WithOne(x => x.ClientProfile)
            .HasForeignKey<ClientProfile>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ProviderProfile>().HasIndex(x => x.UserId).IsUnique();
        b.Entity<ProviderProfile>().HasOne(x => x.User).WithOne(x => x.ProviderProfile)
            .HasForeignKey<ProviderProfile>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ServiceCategory>().HasIndex(x => x.Slug).IsUnique();
        b.Entity<ProviderProfile>().HasOne(x => x.Category).WithMany(x => x.Providers)
            .HasForeignKey(x => x.ServiceCategoryId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Project>().HasOne(x => x.Category).WithMany(x => x.Projects)
            .HasForeignKey(x => x.ServiceCategoryId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Project>().HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientUserId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<ProjectRequest>().HasIndex(x => new { x.ProjectId, x.ProviderProfileId }).IsUnique().HasFilter("[Status] IN (0, 1)");
        // SQL datetime2 drops DateTime.Kind. Booking instants are stored in UTC.
        var utcBookingTime = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
            value => value.ToUniversalTime(), value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
        b.Entity<ProjectRequest>().Property(x => x.ScheduledFor).HasConversion(utcBookingTime);
        b.Entity<ProviderSlotReservation>().Property(x => x.ScheduledFor).HasConversion(utcBookingTime);
        b.Entity<TeamSelection>().Property(x => x.ScheduledFor).HasConversion(utcBookingTime);
        b.Entity<TeamSelection>().HasOne(x => x.Offer).WithMany().HasForeignKey(x => x.OfferId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<TeamSelection>().HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<RequestPhoto>().HasOne(x => x.TeamSelection).WithMany(x => x.Photos).HasForeignKey(x => x.TeamSelectionId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<RequestPhoto>().HasOne(x => x.Booking).WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<TeamDraft>().HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<ProviderSlotReservation>().HasIndex(x => new { x.ProviderProfileId, x.ScheduledFor });
        b.Entity<ProviderSlotReservation>().HasOne(x => x.Provider).WithMany().HasForeignKey(x => x.ProviderProfileId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ProviderSlotReservation>().HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientUserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ProjectRequest>().HasOne(x => x.Project).WithMany(x => x.Requests)
            .HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ProjectRequest>().HasOne(x => x.Provider).WithMany(x => x.Requests)
            .HasForeignKey(x => x.ProviderProfileId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CompanyEmployee>().HasIndex(x => x.UserId).IsUnique().HasFilter("[UserId] IS NOT NULL");
        b.Entity<CompanyEmployee>().HasIndex(x => new { x.CompanyProviderProfileId, x.Email }).IsUnique();
        b.Entity<CompanyEmployee>().HasOne(x => x.Company).WithMany(x => x.Employees)
            .HasForeignKey(x => x.CompanyProviderProfileId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CompanyEmployee>().HasOne(x => x.User).WithMany()
            .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CompanyRequestAssignment>().HasIndex(x => new { x.ProjectRequestId, x.CompanyEmployeeId }).IsUnique();
        b.Entity<CompanyRequestAssignment>().HasIndex(x => x.TokenHash).IsUnique();
        b.Entity<CompanyRequestAssignment>().HasOne(x => x.Request).WithMany(x => x.CompanyAssignments)
            .HasForeignKey(x => x.ProjectRequestId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CompanyRequestAssignment>().HasOne(x => x.Employee).WithMany(x => x.RequestAssignments)
            .HasForeignKey(x => x.CompanyEmployeeId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PortfolioItem>().HasOne(x => x.Provider).WithMany(x => x.Portfolio)
            .HasForeignKey(x => x.ProviderProfileId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ProviderExperience>().HasOne(x => x.Provider).WithMany(x => x.Experiences)
            .HasForeignKey(x => x.ProviderProfileId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ConversationParticipant>().HasKey(x => new { x.ConversationId, x.UserId });
        b.Entity<ConversationParticipant>().HasOne(x => x.User).WithMany()
            .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Meeting>().HasOne(x => x.Conversation).WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Meeting>().HasOne(x => x.StartedBy).WithMany().HasForeignKey(x => x.StartedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Message>().HasOne(x => x.Sender).WithMany().HasForeignKey(x => x.SenderUserId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<RequestStatusHistory>().HasOne(x => x.ChangedBy).WithMany()
            .HasForeignKey(x => x.ChangedByUserId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<PaymentRecord>().HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientUserId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<PaymentRecord>().Property(x => x.Amount).HasPrecision(18, 2);
        b.Entity<ProviderSubscription>().Property(x => x.Price).HasPrecision(18, 2);
        b.Entity<Project>().Property(x => x.Budget).HasPrecision(18, 2);
        b.Entity<ProviderProfile>().Property(x => x.StartingPrice).HasPrecision(18, 2);
        b.Entity<Review>().HasIndex(x => new { x.ProjectId, x.ProviderProfileId }).IsUnique();
        b.Entity<Review>().HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Review>().HasOne(x => x.Reviewer).WithMany().HasForeignKey(x => x.ReviewerUserId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<AiConversation>().HasIndex(x => new { x.UserId, x.UpdatedAt });
        b.Entity<AiConversation>().HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        b.Entity<AiMessage>().HasOne(x => x.Conversation).WithMany(x => x.Messages)
            .HasForeignKey(x => x.AiConversationId).OnDelete(DeleteBehavior.Cascade);
    }
}
