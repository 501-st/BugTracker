using BugTracker.Api.Features.Comments.Dto;
using BugTracker.Api.Features.Memberships;
using BugTracker.Domain.Comments;
using BugTracker.Persistence.Data;
using Microsoft.EntityFrameworkCore;

namespace BugTracker.Api.Features.Comments;

public class CommentService
{
    private readonly BugTrackerDbContext _dbContext;
    private readonly MembershipService _membershipService;

    public CommentService(
        BugTrackerDbContext dbContext,
        MembershipService membershipService)
    {
        _dbContext = dbContext;
        _membershipService = membershipService;
    }

    public async Task<(List<CommentResponseDto>? Comments, CommentError? Error)> GetAllCommentsAsync(
        Guid projectId, Guid ticketId, string userId, bool isAdmin)
    {
        var error = await CheckTicketAccessAsync(projectId, ticketId, userId, isAdmin);

        if (error != null)
        {
            return (null, error);
        }

        var comments = await _dbContext.Comments
            .AsNoTracking()
            .Include(comment => comment.Author)
            .Where(comment => comment.TicketId == ticketId)
            .OrderBy(comment => comment.CreatedAt)
            .ToListAsync();

        return (comments.Select(ToResponseDto).ToList(), null);
    }

    public async Task<(CommentResponseDto? Comment, CommentError? Error)> CreateCommentAsync(
        Guid projectId, Guid ticketId, string userId, CreateCommentDto dto)
    {
        var error = await CheckTicketAccessAsync(projectId, ticketId, userId, false);

        if (error != null)
        {
            return (null, error);
        }

        var author = await _dbContext.Users
            .FirstOrDefaultAsync(user => user.Id == userId);

        if (author == null)
        {
            return (null, CommentError.UserNotFound);
        }

        var comment = new Comment
        {
            TicketId = ticketId,
            AuthorId = userId,
            Author = author,
            AuthorFullName = author.FullName,
            Text = dto.Text.Trim()
        };

        _dbContext.Comments.Add(comment);
        await _dbContext.SaveChangesAsync();

        return (ToResponseDto(comment), null);
    }

    public async Task<(CommentResponseDto? Comment, CommentError? Error)> ChangeCommentAsync(
        Guid projectId, Guid ticketId, Guid commentId, string userId, ChangeCommentDto dto)
    {
        var error = await CheckTicketAccessAsync(projectId, ticketId, userId, false);

        if (error != null)
        {
            return (null, error);
        }

        var comment = await _dbContext.Comments
            .Include(comment => comment.Author)
            .FirstOrDefaultAsync(comment =>
                comment.Id == commentId &&
                comment.TicketId == ticketId);

        if (comment == null)
        {
            return (null, CommentError.CommentNotFound);
        }

        if (comment.AuthorId != userId)
        {
            return (null, CommentError.Forbidden);
        }

        comment.Text = dto.Text.Trim();
        comment.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        return (ToResponseDto(comment), null);
    }

    public async Task<CommentError?> DeleteCommentAsync(
        Guid projectId, Guid ticketId, Guid commentId, string userId, bool isAdmin)
    {
        var error = await CheckTicketAccessAsync(projectId, ticketId, userId, isAdmin);

        if (error != null)
        {
            return error;
        }

        var comment = await _dbContext.Comments
            .FirstOrDefaultAsync(comment =>
                comment.Id == commentId &&
                comment.TicketId == ticketId);

        if (comment == null)
        {
            return CommentError.CommentNotFound;
        }

        if (!isAdmin && comment.AuthorId != userId)
        {
            return CommentError.Forbidden;
        }

        _dbContext.Comments.Remove(comment);
        await _dbContext.SaveChangesAsync();

        return null;
    }

    private async Task<CommentError?> CheckTicketAccessAsync(
        Guid projectId, Guid ticketId, string userId, bool isAdmin)
    {
        var projectExists = await _dbContext.Projects.AnyAsync(project => project.Id == projectId);

        if (!projectExists)
        {
            return CommentError.ProjectNotFound;
        }

        if (!isAdmin)
        {
            var isMember = await _membershipService.IsMemberAsync(projectId, userId);

            if (!isMember)
            {
                return CommentError.Forbidden;
            }
        }

        var ticketExists = await _dbContext.Tickets.AnyAsync(ticket =>
            ticket.ProjectId == projectId && ticket.Id == ticketId);

        if (!ticketExists)
        {
            return CommentError.TicketNotFound;
        }

        return null;
    }

    private static CommentResponseDto ToResponseDto(Comment comment)
    {
        return new CommentResponseDto
        {
            Id = comment.Id,
            TicketId = comment.TicketId,
            AuthorId = comment.AuthorId,
            AuthorFullName = comment.Author?.FullName ?? comment.AuthorFullName,
            Text = comment.Text,
            CreatedAt = comment.CreatedAt,
            UpdatedAt = comment.UpdatedAt
        };
    }
}
