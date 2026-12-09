using System.Linq.Expressions;
using BugTracker.Api.Features.Memberships;
using BugTracker.Api.Features.Tickets.Dto;
using BugTracker.Domain.Memberships;
using BugTracker.Domain.Tickets;
using BugTracker.Domain.Users;
using BugTracker.Persistence.Data;
using Microsoft.EntityFrameworkCore;

namespace BugTracker.Api.Features.Tickets;

public class TicketService
{
    private readonly BugTrackerDbContext _dbContext;
    private readonly MembershipService _membershipService;

    public TicketService(
        BugTrackerDbContext dbContext,
        MembershipService membershipService)
    {
        _dbContext = dbContext;
        _membershipService = membershipService;
    }

    public async Task<(List<TicketResponseDto>? Tickets, TicketError? Error)> GetAllTicketsAsync(
        Guid projectId, string userId, bool isAdmin, TicketFilterDto filter)
    {
        var isInvalidDeadlineRange = filter.DeadlineFrom > filter.DeadlineTo;

        if (isInvalidDeadlineRange)
        {
            return (null, TicketError.InvalidDeadlineRange);
        }

        var error = await CheckProjectAccessAsync(projectId, userId, isAdmin, false);

        if (error != null)
        {
            return (null, error);
        }

        var query = _dbContext.Tickets
            .AsNoTracking()
            .Include(ticket => ticket.Assignee)
            .Where(ticket => ticket.ProjectId == projectId);

        void AddFilter(bool enabled, Expression<Func<Ticket, bool>> predicate)
        {
            if (enabled)
            {
                query = query.Where(predicate);
            }
        }

        AddFilter(filter.SoftwareId != null, ticket => ticket.SoftwareId == filter.SoftwareId);
        AddFilter(filter.Status != null, ticket => ticket.Status == filter.Status);
        AddFilter(filter.Priority != null, ticket => ticket.Priority == filter.Priority);
        AddFilter(!string.IsNullOrWhiteSpace(filter.AssigneeId),
            ticket => ticket.AssigneeId == filter.AssigneeId);

        AddFilter(filter.DeadlineFrom != null, ticket => ticket.Deadline >= filter.DeadlineFrom);
        AddFilter(filter.DeadlineTo != null, ticket => ticket.Deadline <= filter.DeadlineTo);

        var tickets = await query.ToListAsync();

        return (tickets.Select(TicketMapping.ToResponseDto).ToList(), null);
    }

    public async Task<(TicketResponseDto? Ticket, TicketError? Error)> GetTicketAsync(
        Guid projectId, Guid ticketId, string userId, bool isAdmin)
    {
        var error = await CheckProjectAccessAsync(projectId, userId, isAdmin, false);

        if (error != null)
        {
            return (null, error);
        }

        var ticket = await _dbContext.Tickets
            .AsNoTracking()
            .Include(ticket => ticket.Assignee)
            .FirstOrDefaultAsync(ticket =>
               ticket.ProjectId == projectId && ticket.Id == ticketId);

        if (ticket == null)
        {
            return (null, TicketError.TicketNotFound);
        }

        return (TicketMapping.ToResponseDto(ticket), null);
    }

    public async Task<((string Name, byte[] Content)? File, TicketError? Error)> GetAttachmentAsync(
        Guid projectId, Guid ticketId, string userId, bool isAdmin)
    {
        var error = await CheckProjectAccessAsync(projectId, userId, isAdmin, false);

        if (error != null)
        {
            return (null, error);
        }

        var attachment = await _dbContext.Tickets
            .Where(ticket =>
                ticket.ProjectId == projectId && ticket.Id == ticketId && ticket.AttachmentName != null)
            .Join(_dbContext.TicketAttachments,
                ticket => ticket.Id,
                file => file.TicketId,
                (ticket, file) => new { Name = ticket.AttachmentName!, file.Content })
            .FirstOrDefaultAsync();

        return attachment == null
            ? (null, TicketError.AttachmentNotFound)
            : ((attachment.Name, attachment.Content), null);
    }

    public async Task<(TicketResponseDto? Ticket, TicketError? Error)> CreateTicketAsync(
        Guid projectId, string userId, CreateTicketDto dto, IFormFile? attachment = null)
    {
        var error = await CheckProjectAccessAsync(projectId, userId, false, true);

        if (error != null)
        {
            return (null, error);
        }

        var softwareExists = await SoftwareExistsInProjectAsync(projectId, dto.SoftwareId);

        if (!softwareExists)
        {
            return (null, TicketError.SoftwareNotFound);
        }

        var authorFullName = await _dbContext.Users
            .Where(user => user.Id == userId)
            .Select(user => user.FullName)
            .FirstOrDefaultAsync();

        if (authorFullName == null)
        {
            return (null, TicketError.UserNotFound);
        }

        var ticket = new Ticket
        {
            ProjectId = projectId,
            SoftwareId = dto.SoftwareId,
            AuthorId = userId,
            AuthorFullName = authorFullName,
            Description = dto.Description.Trim(),
            Steps = dto.Steps.Trim(),
        };

        if (attachment != null)
        {
            var attachmentError = await ChangeAttachmentAsync(ticket, attachment, false, isNewTicket: true);

            if (attachmentError != null)
            {
                return (null, attachmentError);
            }
        }

        _dbContext.Tickets.Add(ticket);
        await _dbContext.SaveChangesAsync();

        return (TicketMapping.ToResponseDto(ticket), null);
    }

    public async Task<(TicketResponseDto? Ticket, TicketError? Error)> ChangeTicketDetailsAsync(
        Guid projectId, Guid ticketId, string userId, ChangeTicketDetailsDto dto,
        IFormFile? attachment = null, bool removeAttachment = false)
    {
        var projectExists = await _dbContext.Projects.AnyAsync(
            project => project.Id == projectId);

        if (!projectExists)
        {
            return (null, TicketError.ProjectNotFound);
        }

        var hasTesterPermissions = await _membershipService.HasTesterPermissionsAsync(projectId, userId);

        if (!hasTesterPermissions)
        {
            return (null, TicketError.Forbidden);
        }

        var ticket = await _dbContext.Tickets
            .Include(item => item.Assignee)
            .FirstOrDefaultAsync(item =>
                item.ProjectId == projectId && item.Id == ticketId);

        if (ticket == null)
        {
            return (null, TicketError.TicketNotFound);
        }

        var softwareId = dto.SoftwareId;

        if (softwareId != null)
        {
            var softwareExists = await SoftwareExistsInProjectAsync(projectId, softwareId.Value);

            if (!softwareExists)
            {
                return (null, TicketError.SoftwareNotFound);
            }

            ticket.SoftwareId = softwareId.Value;
        }

        if (dto.Description != null)
        {
            ticket.Description = dto.Description.Trim();
        }

        if (dto.Steps != null)
        {
            ticket.Steps = dto.Steps.Trim();
        }

        if (attachment != null || removeAttachment)
        {
            var attachmentError = await ChangeAttachmentAsync(ticket, attachment, removeAttachment);

            if (attachmentError != null)
            {
                return (null, attachmentError);
            }
        }

        await _dbContext.SaveChangesAsync();

        return (TicketMapping.ToResponseDto(ticket), null);
    }

    private async Task<TicketError?> ChangeAttachmentAsync(
        Ticket ticket, IFormFile? upload, bool removeAttachment, bool isNewTicket = false)
    {
        if (upload?.Length > TicketAttachmentFile.MaxBytes)
        {
            return TicketError.AttachmentTooLarge;
        }

        string? name = null;
        byte[]? content = null;

        if (upload != null)
        {
            name = Path.GetFileName(upload.FileName.Replace('\\', '/')).Trim();
            var contentType = TicketAttachmentFile.GetContentType(name);

            if (removeAttachment || upload.Length == 0 || name.Length > 255 ||
                name.Any(char.IsControl) || contentType == null)
            {
                return TicketError.InvalidAttachment;
            }

            using var stream = new MemoryStream((int)upload.Length);
            await upload.CopyToAsync(stream);
            content = stream.ToArray();

            if (!TicketAttachmentFile.MatchesContentType(contentType, content))
            {
                return TicketError.InvalidAttachment;
            }
        }

        var current = isNewTicket ? null : await _dbContext.TicketAttachments
            .FirstOrDefaultAsync(file => file.TicketId == ticket.Id);

        if (content == null)
        {
            if (current != null)
            {
                _dbContext.TicketAttachments.Remove(current);
            }
        }
        else if (current == null)
        {
            _dbContext.TicketAttachments.Add(new TicketAttachment { TicketId = ticket.Id, Content = content });
        }
        else
        {
            current.Content = content;
        }

        ticket.AttachmentName = name;
        return null;
    }

    public async Task<(TicketResponseDto? Ticket, TicketError? Error)> ManageTicketAsync(
        Guid projectId, Guid ticketId, string userId, ChangeTicketDto dto)
    {
        var projectExists = await _dbContext.Projects.AnyAsync(project => project.Id == projectId);

        if (!projectExists)
        {
            return (null, TicketError.ProjectNotFound);
        }

        var hasTeamLeadPermissions = await _membershipService.HasTeamLeadPermissionsAsync(projectId, userId);

        if (!hasTeamLeadPermissions)
        {
            return (null, TicketError.Forbidden);
        }

        var ticket = await _dbContext.Tickets
            .FirstOrDefaultAsync(ticket =>
                ticket.ProjectId == projectId && ticket.Id == ticketId);

        if (ticket == null)
        {
            return (null, TicketError.TicketNotFound);
        }

        if (dto.Deadline < DateOnly.FromDateTime(DateTime.UtcNow))
        {
            return (null, TicketError.DeadlineInPast);
        }

        User? assignee = null;

        if (dto.AssigneeId != null)
        {
            assignee = await _dbContext.Users
                .FirstOrDefaultAsync(user =>
                    user.Id == dto.AssigneeId &&
                    _dbContext.Memberships.Any(member =>
                        member.ProjectId == projectId &&
                        member.UserId == user.Id &&
                        (member.Role == ProjectRole.Developer || member.Role == ProjectRole.TeamLead)));

            if (assignee == null)
            {
                return (null, TicketError.InvalidAssignee);
            }
        }

        ticket.AssigneeId = dto.AssigneeId;
        ticket.Assignee = assignee;
        ticket.Priority = dto.Priority;
        ticket.Deadline = dto.Deadline;
        await _dbContext.SaveChangesAsync();

        return (TicketMapping.ToResponseDto(ticket), null);
    }

    public async Task<(TicketResponseDto? Ticket, TicketError? Error)> ChangeTicketStatusAsync(
        Guid projectId, Guid ticketId, string userId, ChangeTicketStatusDto dto)
    {
        var error = await CheckProjectAccessAsync(projectId, userId, false, false);

        if (error != null)
        {
            return (null, error);
        }

        var ticket = await _dbContext.Tickets
            .Include(item => item.Assignee)
            .FirstOrDefaultAsync(item =>
                item.ProjectId == projectId && item.Id == ticketId);

        if (ticket == null)
        {
            return (null, TicketError.TicketNotFound);
        }

        var canChangeStatus = dto.Status switch
        {
            TicketStatus.InProgress or TicketStatus.Fixed =>
                ticket.Status is TicketStatus.New
                    or TicketStatus.InProgress
                    or TicketStatus.Fixed
                    or TicketStatus.NeedsRework,
            TicketStatus.OnReview or TicketStatus.NeedsRework or TicketStatus.Closed =>
                ticket.Status is TicketStatus.Fixed
                    or TicketStatus.OnReview
                    or TicketStatus.NeedsRework
                    or TicketStatus.Closed,
            _ => false
        };

        if (!canChangeStatus)
        {
            return (null, TicketError.InvalidStatusTransition);
        }

        if (dto.Status == TicketStatus.InProgress || dto.Status == TicketStatus.Fixed)
        {
            var hasDeveloperPermissions = await _membershipService.HasDeveloperPermissionsAsync(
                projectId, userId);

            if (!hasDeveloperPermissions || ticket.AssigneeId != userId)
            {
                return (null, TicketError.Forbidden);
            }
        }
        else
        {
            var hasTesterPermissions = await _membershipService.HasTesterPermissionsAsync(
                projectId, userId);

            if (!hasTesterPermissions)
            {
                return (null, TicketError.Forbidden);
            }
        }

        if (dto.Status == TicketStatus.Fixed)
        {
            if (string.IsNullOrWhiteSpace(dto.MergeRequestUrl) ||
                string.IsNullOrWhiteSpace(dto.ReleaseVersion))
            {
                return (null, TicketError.FixResultRequired);
            }

            ticket.MergeRequestUrl = dto.MergeRequestUrl.Trim();
            ticket.ReleaseVersion = dto.ReleaseVersion.Trim();
        }

        ticket.Status = dto.Status;
        await _dbContext.SaveChangesAsync();

        return (TicketMapping.ToResponseDto(ticket), null);
    }

    private Task<bool> SoftwareExistsInProjectAsync(Guid projectId, Guid softwareId)
    {
        return _dbContext.Software.AnyAsync(software =>
            software.Id == softwareId && software.ProjectId == projectId);
    }

    private async Task<TicketError?> CheckProjectAccessAsync(
        Guid projectId, string userId, bool isAdmin, bool requireTesterPermissions)
    {
        var projectExists = await _dbContext.Projects.AnyAsync(project => project.Id == projectId);

        if (!projectExists)
        {
            return TicketError.ProjectNotFound;
        }

        if (requireTesterPermissions)
        {
            var hasTesterPermissions = await _membershipService.HasTesterPermissionsAsync(projectId, userId);

            if (!hasTesterPermissions)
            {
                return TicketError.Forbidden;
            }
        }
        else if (!isAdmin)
        {
            var isMember = await _membershipService.IsMemberAsync(projectId, userId);

            if (!isMember)
            {
                return TicketError.Forbidden;
            }
        }

        return null;
    }
}
