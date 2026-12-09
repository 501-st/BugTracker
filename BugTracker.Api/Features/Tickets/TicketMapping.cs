using BugTracker.Api.Features.Tickets.Dto;
using BugTracker.Domain.Tickets;

namespace BugTracker.Api.Features.Tickets;

static class TicketMapping
{
    public static TicketResponseDto ToResponseDto(Ticket ticket)
    {
        return new TicketResponseDto
        {
            Id = ticket.Id,
            ProjectId = ticket.ProjectId,
            SoftwareId = ticket.SoftwareId,
            AuthorId = ticket.AuthorId,
            AuthorFullName = ticket.AuthorFullName,
            Description = ticket.Description,
            Steps = ticket.Steps,
            Status = ticket.Status,
            AssigneeId = ticket.AssigneeId,
            AssigneeFullName = ticket.Assignee?.FullName,
            Priority = ticket.Priority,
            Deadline = ticket.Deadline,
            MergeRequestUrl = ticket.MergeRequestUrl,
            ReleaseVersion = ticket.ReleaseVersion,
            AttachmentName = ticket.AttachmentName,
            CreatedAt = ticket.CreatedAt
        };
    }
}
