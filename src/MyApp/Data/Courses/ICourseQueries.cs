using MyApp.Domain.Courses;

namespace MyApp.Data;

public interface ICourseQueries
{
    // DTO lives next to the query interface that owns it.
    record CourseDto(Guid Id, string Title, string Description, int MaxCapacity);
    record CourseListItemDto(Guid Id, string Title, int MaxCapacity);
    record SessionDto(Guid Id, string Title, DateOnly StartDate, DateOnly EndDate);

    Task<CourseDto?> GetByIdAsync(CourseId id, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<CourseListItemDto> Items, int TotalCount)> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SessionDto>> GetSessionsAsync(CourseId courseId, CancellationToken cancellationToken = default);
}
