using System.ComponentModel.DataAnnotations;

namespace Epsilon.Host.WebApi.Options;

/// <summary>
/// A temporary mock class that is used to hold Canvas options,
/// should be removed after proper LTI support is added into the system, after which this becomes obsolete 
/// </summary>
public class CanvasOptions
{
    [Required]
    public Uri ApiUrl { get; set; } = null!;

    /// <summary>Course that is used instead of the one from the LTI launch. Only works in development.</summary>
    public int? OverrideCourseId { get; set; }

    /// <summary>User that is used, as a teacher, instead of the one from the LTI launch. Only works in development.</summary>
    public int? OverrideUserId { get; set; }

    [Required(AllowEmptyStrings = false)]
    public string AccessToken { get; set; } = string.Empty;
}