using System.ComponentModel.DataAnnotations;

namespace BugTracker.Api.Features.Comments.Dto;

public class CreateCommentDto
{
    [Required]
    [MaxLength(1000)]
    public string Text { get; set; } = string.Empty;
}
