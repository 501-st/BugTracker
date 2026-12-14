using System.ComponentModel.DataAnnotations;

namespace BugTracker.Api.Features.Projects.Dto;

public class ChangeProjectNameDto
{
    [Required]
    [MaxLength(100)]
    public string NewName { get; set; } = string.Empty;
}