using System.ComponentModel.DataAnnotations;

namespace BugTracker.Api.Features.Projects.Dto;

public class CreateProjectDto
{
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
}
