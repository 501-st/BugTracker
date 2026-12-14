using System.ComponentModel.DataAnnotations;

namespace BugTracker.Api.Features.Software.Dto;

public class ChangeSoftwareNameDto
{
    [Required]
    [MaxLength(100)]
    public string NewName { get; set; } = string.Empty;
}
