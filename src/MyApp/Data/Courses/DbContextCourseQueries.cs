using Microsoft.EntityFrameworkCore;
using MyApp.Domain.Courses;

namespace MyApp.Data;

public sealed class DbContextCourseQueries(ApplicationDbContext dbContext) : ICourseQueries
{
    public async Task<ICourseQueries.CourseDto?> GetByIdAsync(
        CourseId id, CancellationToken cancellationToken = default)
    {
        return await dbContext.Courses
            .Where(c => c.Id == id)
            .Select(c => new ICourseQueries.CourseDto(
                c.Id.Value,
                c.Title.Value,
                c.Description.Value,
                c.MaxCapacity.Value))
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ICourseQueries.SessionDto>> GetSessionsAsync(
        CourseId courseId, CancellationToken cancellationToken = default)
    {
        return await dbContext.Courses
            .Where(c => c.Id == courseId)
            .SelectMany(c => c.Sessions)
            .Select(s => new ICourseQueries.SessionDto(
                s.Id.Value, s.Title, s.StartDate, s.EndDate))
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<ICourseQueries.CourseListItemDto> Items, int TotalCount)> ListAsync(
        int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Courses.AsNoTracking();

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new ICourseQueries.CourseListItemDto(
                c.Id.Value,
                c.Title.Value,
                c.MaxCapacity.Value))
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
