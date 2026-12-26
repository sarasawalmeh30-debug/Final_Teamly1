using System.ComponentModel.DataAnnotations;

namespace TEAMLY.Web.Areas.Client.Models;

/// <summary>One accepted provider on one project, with the client's review when it is written.</summary>
public sealed record ReviewItem(int ProjectId, string Project, bool Completed, DateTime? EventDate, int ProviderId, string Provider, string Service, int? Rating, string? Comment)
{
    public string Key => $"{ProjectId}-{ProviderId}";
}

public sealed record ReviewsPageViewModel(List<ReviewItem> Rows, int Total, List<(int Id, string Name)> Projects, int? ProjectId, bool Rated)
{
    /// <summary>The popup to open again after a refused form.</summary>
    public string? Open { get; init; }
    public ReviewFormViewModel Form { get; init; } = new();
}

public class ReviewFormViewModel
{
    [Range(1, int.MaxValue)] public int ProjectId { get; set; }
    [Range(1, int.MaxValue)] public int ProviderProfileId { get; set; }
    [Range(1, 5, ErrorMessage = "Choose a rating from 1 to 5 stars.")] public int Rating { get; set; }
    [Required(ErrorMessage = "Write your review."), StringLength(1200)] public string Comment { get; set; } = "";
}
