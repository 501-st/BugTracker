using System.ComponentModel.DataAnnotations;

namespace BugTracker.Api.Features.Software.Dto;

public class CreateSoftwareDto
{
    [Required]
    [MaxLength(100)]
    public required string Name { get; set; }
}
