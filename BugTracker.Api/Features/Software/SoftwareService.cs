using BugTracker.Api.Features.Software.Dto;
using BugTracker.Persistence.Data;
using Microsoft.EntityFrameworkCore;
using SoftwareEntity = BugTracker.Domain.Software.Software;
using BugTracker.Api.Features.Memberships;

namespace BugTracker.Api.Features.Software;

public class SoftwareService
{
    private readonly BugTrackerDbContext _dbContext;

    private readonly MembershipService _membershipService;

    public SoftwareService(BugTrackerDbContext dbContext, MembershipService membershipService)
    {
        _dbContext = dbContext;
        _membershipService = membershipService;
    }

    public async Task<(List<SoftwareResponseDto>?, SoftwareError?)> GetAllSoftwareAsync(Guid projectId, string userId, bool isAdmin)
    {
        var projectExists = await _dbContext.Projects.AnyAsync(project => project.Id == projectId);

        if (!projectExists)
        {
            return (null, SoftwareError.ProjectNotFound);
        }

        if (!isAdmin)
        {
            var isMember = await _membershipService.IsMemberAsync(projectId, userId);

            if (!isMember)
            {
                return (null, SoftwareError.Forbidden);
            }
        }

        var softwares = await _dbContext.Software
            .AsNoTracking()
            .Where(software => software.ProjectId == projectId)
            .OrderBy(software => software.CreatedAt)
            .Select(software => new SoftwareResponseDto
            {
                Id = software.Id,
                ProjectId = software.ProjectId,
                Name = software.Name,
                CreatedAt = software.CreatedAt
            })
            .ToListAsync();

        return (softwares, null);
    }

    public async Task<SoftwareResponseDto?> CreateSoftwareAsync(
        Guid projectId, CreateSoftwareDto dto)
    {
        var projectExists = await _dbContext.Projects.AnyAsync(project => project.Id == projectId);

        if (!projectExists)
        {
            return null;
        }

        var software = new SoftwareEntity
        {
            ProjectId = projectId,
            Name = dto.Name.Trim()
        };

        _dbContext.Software.Add(software);
        await _dbContext.SaveChangesAsync();

        return new SoftwareResponseDto
        {
            Id = software.Id,
            ProjectId = software.ProjectId,
            Name = software.Name,
            CreatedAt = software.CreatedAt
        };
    }

    public async Task<SoftwareResponseDto?> ChangeSoftwareNameAsync(
        Guid projectId, Guid softwareId, ChangeSoftwareNameDto dto)
    {
        var software = await _dbContext.Software
            .FirstOrDefaultAsync(software =>
                software.Id == softwareId && software.ProjectId == projectId);

        if (software == null)
        {
            return null;
        }

        software.Name = dto.NewName.Trim();
        await _dbContext.SaveChangesAsync();

        return new SoftwareResponseDto
        {
            Id = software.Id,
            ProjectId = software.ProjectId,
            Name = software.Name,
            CreatedAt = software.CreatedAt
        };
    }

    public async Task<bool> DeleteSoftwareAsync(Guid projectId, Guid softwareId)
    {
        var software = await _dbContext.Software
            .FirstOrDefaultAsync(software =>
                software.Id == softwareId && software.ProjectId == projectId);

        if (software == null)
        {
            return false;
        }

        _dbContext.Software.Remove(software);
        await _dbContext.SaveChangesAsync();

        return true;
    }
}
