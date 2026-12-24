using System.ComponentModel.DataAnnotations;

namespace TEAMLY.Web.Contracts;

public record CreateProjectDto([Required, MaxLength(180)] string Name, [MaxLength(1000)] string? Description,
    [Required, MaxLength(160)] string Location, [Required, MaxLength(100)] string ServiceCategory,
    [Range(0, 100000000)] decimal? Budget, DateTime? EventDate);
public record UpdateProjectDto([Required, MaxLength(180)] string Name, [MaxLength(1000)] string? Description,
    [Required, MaxLength(160)] string Location, [Required, MaxLength(100)] string ServiceCategory,
    [Range(0, 100000000)] decimal? Budget, DateTime? EventDate);
public record CreateRequestDto([Range(1, int.MaxValue)] int ProjectId, [Range(1, int.MaxValue)] int ProviderProfileId,
    [MaxLength(1000)] string? Message, [Range(1, int.MaxValue)] int ReservationId,
    DateTime ScheduledFor, [Range(1, 8760)] int ScheduledDurationHours = 1, int? OfferId = null,
    [MaxLength(300)] string? DeliveryLocation = null, [MaxLength(1500)] string? DeliveryNotes = null, [Range(1, 500)] int PackageCount = 1);
public record CreateSlotReservationDto(DateTime ScheduledFor, [Range(1, 8760)] int DurationHours = 1);
public record RequestDecisionDto(bool Accept, [MaxLength(300)] string? Reason = null);
public record SendMessageDto([Required, MaxLength(4000)] string Body);
public record SubmitContactMessageDto([Required, MaxLength(120)] string Name,
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(120)] string Subject,
    [Required, MinLength(3), MaxLength(2000)] string Message,
    [MaxLength(40)] string? Source);
public sealed class SendMessageAttachmentDto
{
    [MaxLength(250)] public string? Body { get; set; }
    [Required] public IFormFile? File { get; set; }
}
public record CreateProviderDto([Required, MaxLength(160)] string DisplayBusinessName, [Required, MaxLength(120)] string ServiceCategory,
    [Required, MaxLength(160)] string Location, [MaxLength(2000)] string Description, [Range(0, 100000000)] decimal? StartingPrice,
    [RegularExpression("^(hour|photo|video|favor|item|package)$")] string? PricingUnit = null,
    [Range(1, int.MaxValue)] int? PricingQuantity = null);
public record CreatePortfolioItemDto([Required, MaxLength(160)] string Title, [MaxLength(600)] string Description,
    [Required, MaxLength(500)] string AssetUrl, int SortOrder = 0);
public record CreateReviewDto([Range(1, int.MaxValue)] int ProjectId, [Range(1, int.MaxValue)] int ProviderProfileId,
    [Range(1, 5)] int Rating, [Required, MaxLength(1200)] string Comment);
public record CreateConversationDto([Range(1, int.MaxValue)] int ProjectId, [Required] string OtherParticipantUserId);
public record CreateEmployeeDto([Required, MaxLength(120)] string Name, [Required, EmailAddress, MaxLength(256)] string Email, [Required, MaxLength(100)] string Position);
public record CompanyGmailAppPasswordDto([Required, MaxLength(64)] string AppPassword);
public record AssignCompanyEmployeesDto([Required, MinLength(1)] int[] EmployeeIds, [MaxLength(1000)] string? Note, Dictionary<int, string>? EmployeeNotes = null);
public record CompanyEmployeeDecisionDto([Required, MinLength(20)] string Token, bool Accept);
public record UpdateClientProfileDto([Required, MaxLength(120)] string DisplayName, [MaxLength(160)] string? Location);
public record UpdateAdminProviderDto([Required, MaxLength(160)] string DisplayBusinessName,
    [Required, EmailAddress, MaxLength(160)] string Email, [Required, RegularExpression("^(active|inactive)$")] string Status);
public record UpdateAdminClientDto([Required, MaxLength(120)] string DisplayName,
    [Required, EmailAddress, MaxLength(160)] string Email, [Required, RegularExpression("^(active|inactive)$")] string Status);
public record MarkAdminNotificationReadDto([Range(1, int.MaxValue)] int NotificationId);
public record CreateAiConversationDto([Required, MaxLength(180)] string Title);
public record SaveAiMessageDto([Required, MaxLength(6000)] string Content);
public record DemoPaymentDto([Range(1, int.MaxValue)] int ProjectId);
public record CreateServiceCategoryDto([Required, MaxLength(80)] string Name, [MaxLength(400)] string? Description);

public record DirectEmployeeTaskDto([Required, MaxLength(160)] string Project, [Required, MaxLength(100)] string Role, [MaxLength(1000)] string? Note);
