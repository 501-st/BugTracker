using BugTracker.Api.Features.Projects.Dto;
using BugTracker.Domain.FixPlans;
using BugTracker.Domain.Projects;
using BugTracker.Persistence.Data;
using Microsoft.EntityFrameworkCore;

namespace BugTracker.Api.Features.Projects;

public class ProjectService
{
    private readonly BugTrackerDbContext _dbContext;

    public ProjectService(BugTrackerDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<List<ProjectResponseDto>> GetAllProjectsAsync(string userId, bool isAdmin)
    {
        var projects = _dbContext.Projects.AsNoTracking();

        if (!isAdmin)
        {
            projects = projects.Where(project => _dbContext.Memberships.Any(member =>
                member.ProjectId == project.Id && member.UserId == userId));
        }

        return projects
            .OrderBy(project => project.CreatedAt)
            .Select(project => new ProjectResponseDto
            {
                Id = project.Id,
                Name = project.Name,
                CreatedAt = project.CreatedAt
            })
            .ToListAsync();
    }

    public async Task<ProjectResponseDto> CreateProjectAsync(CreateProjectDto dto)
    {
        var project = new Project
        {
            Name = dto.Name.Trim(),
        };

        _dbContext.Projects.Add(project);
        _dbContext.FixPlans.Add(new FixPlan { ProjectId = project.Id });

        await _dbContext.SaveChangesAsync();

        return new ProjectResponseDto
        {
            Id = project.Id,
            Name = project.Name,
            CreatedAt = project.CreatedAt
        };
    }

    public async Task<ProjectResponseDto?> ChangeProjectNameAsync(Guid projectId, ChangeProjectNameDto dto)
    {
        var project = await _dbContext.Projects.FindAsync(projectId);

        if (project == null)
        {
            return null;
        }

        project.Name = dto.NewName.Trim();

        await _dbContext.SaveChangesAsync();

        return new ProjectResponseDto
        {
            Id = project.Id,
            Name = project.Name,
            CreatedAt = project.CreatedAt
        };
    }

    public async Task<bool> DeleteProjectAsync(Guid projectId)
    {
        var project = await _dbContext.Projects.FindAsync(projectId);

        if (project == null)
        {
            return false;
        }

        _dbContext.Projects.Remove(project);
        await _dbContext.SaveChangesAsync();

        return true;
    }
}