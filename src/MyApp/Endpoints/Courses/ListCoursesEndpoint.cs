using MyApp.Data;

namespace MyApp.Endpoints.Courses;

public static class ListCoursesEndpoint
{
    public static IEndpointRouteBuilder MapListCoursesEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/courses", async (
            int? page,
            int? pageSize,
            ICourseQueries queries,
            CancellationToken cancellationToken) =>
        {
            var p = Math.Max(page ?? 1, 1);
            var ps = Math.Clamp(pageSize ?? 10, 1, 50);

            var (items, totalCount) = await queries.ListAsync(p, ps, cancellationToken);

            return Results.Ok(new ListCoursesResponse(items, p, ps, totalCount));
        })
        .WithName("ListCourses");

        return app;
    }

    public sealed record ListCoursesResponse(
        IReadOnlyList<ICourseQueries.CourseListItemDto> Items,
        int Page,
        int PageSize,
        int TotalCount);
}
