using BugTracker.Api.Features.FixPlans.Dto;
using BugTracker.Api.Features.Memberships;
using BugTracker.Api.Features.Tickets;
using BugTracker.Domain.FixPlans;
using BugTracker.Persistence.Data;
using Microsoft.EntityFrameworkCore;

namespace BugTracker.Api.Features.FixPlans;

public class FixPlanService
{
    private readonly BugTrackerDbContext _dbContext;
    private readonly MembershipService _membershipService;

    public FixPlanService(BugTrackerDbContext dbContext, MembershipService membershipService)
    {
        _dbContext = dbContext;
        _membershipService = membershipService;
    }

    public async Task<(FixPlanResponseDto? Plan, FixPlanError? Error)> GetFixPlanAsync(
        Guid projectId, string userId, bool isAdmin)
    {
        var error = await CheckProjectAccessAsync(projectId, userId, isAdmin, false);

        if (error != null)
        {
            return (null, error);
        }

        return (await BuildResponseAsync(projectId), null);
    }

    public async Task<(FixPlanResponseDto? Plan, FixPlanError? Error)> ChangeFixPlanAsync(
        Guid projectId, string userId, ChangeFixPlanDto dto)
    {
        var error = await CheckProjectAccessAsync(projectId, userId, false, true);

        if (error != null)
        {
            return (null, error);
        }

        var ticketIds = dto.Items.Select(item => item.TicketId).ToList();

        var isAnyDuplicates = ticketIds.Distinct().Count() != ticketIds.Count;

        if (isAnyDuplicates)
        {
            return (null, FixPlanError.InvalidTicketSelection);
        }

        var matchingTicketCount = await _dbContext.Tickets.CountAsync(ticket =>
            ticket.ProjectId == projectId && ticketIds.Contains(ticket.Id));

        if (matchingTicketCount != ticketIds.Count)
        {
            return (null, FixPlanError.InvalidTicketSelection);
        }

        var fixPlan = await _dbContext.FixPlans
            .Include(p => p.Items)
            .Where(plan => plan.ProjectId == projectId)
            .FirstOrDefaultAsync();

        var currentItems = fixPlan?.Items ?? [];

        foreach (var item in currentItems)
        {
            var shouldSaveTicket = dto.Items.Any(i => i.TicketId == item.TicketId);

            if (!shouldSaveTicket)
            {
                _dbContext.FixPlanItems.Remove(item);
            }
        }

        var currentItemsByTicketId = currentItems.ToDictionary(item => item.TicketId);

        foreach (var selectedItem in dto.Items)
        {
            if (!currentItemsByTicketId.TryGetValue(selectedItem.TicketId, out var item))
            {
                item = new FixPlanItem
                {
                    FixPlanId = projectId,
                    TicketId = selectedItem.TicketId
                };
                _dbContext.FixPlanItems.Add(item);
            }

            item.Reason = string.IsNullOrWhiteSpace(selectedItem.Reason)
                ? null
                : selectedItem.Reason.Trim();
        }

        await _dbContext.SaveChangesAsync();

        return (await BuildResponseAsync(projectId), null);
    }

    private async Task<FixPlanResponseDto> BuildResponseAsync(Guid projectId)
    {
        var plan = await _dbContext.FixPlans
            .AsNoTracking()
            .Include(plan => plan.Items)
            .ThenInclude(item => item.Ticket)
            .ThenInclude(ticket => ticket.Assignee)
            .FirstOrDefaultAsync(plan => plan.ProjectId == projectId);

        var items = plan?.Items ?? [];

        return new FixPlanResponseDto
        {
            ProjectId = projectId,
            Groups = items
                .GroupBy(item => item.Ticket.Priority)
                .OrderBy(group => group.Key == null)
                .ThenByDescending(group => group.Key)
                .Select(group => new FixPlanGroupResponseDto
                {
                    Priority = group.Key,
                    Items = group
                        .OrderBy(item => item.Ticket.Deadline == null)
                        .ThenBy(item => item.Ticket.Deadline)
                        .ThenBy(item => item.Ticket.CreatedAt)
                        .Select(item => new FixPlanItemResponseDto
                        {
                            Ticket = TicketMapping.ToResponseDto(item.Ticket),
                            Reason = item.Reason
                        })
                        .ToList()
                })
                .ToList()
        };
    }

    private async Task<FixPlanError?> CheckProjectAccessAsync(
        Guid projectId, string userId, bool isAdmin, bool requireTeamLeadPermissions)
    {
        var projectExists = await _dbContext.Projects.AnyAsync(project => project.Id == projectId);

        if (!projectExists)
        {
            return FixPlanError.ProjectNotFound;
        }

        if (requireTeamLeadPermissions)
        {
            var hasTeamLeadPermissions = await _membershipService.HasTeamLeadPermissionsAsync(
                projectId, userId);

            if (!hasTeamLeadPermissions)
            {
                return FixPlanError.Forbidden;
            }
        }
        else if (!isAdmin)
        {
            var isMember = await _membershipService.IsMemberAsync(projectId, userId);

            if (!isMember)
            {
                return FixPlanError.Forbidden;
            }
        }

        return null;
    }
}
