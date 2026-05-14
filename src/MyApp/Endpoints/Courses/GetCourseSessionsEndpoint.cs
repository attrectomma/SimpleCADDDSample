using MyApp.Data;
using MyApp.Domain.Courses;

namespace MyApp.Endpoints.Courses;

public static class GetCourseSessionsEndpoint
{
    public static IEndpointRouteBuilder MapGetCourseSessionsEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/courses/{courseId:guid}/sessions", async (
            Guid courseId,
            ICourseQueries queries,
            CancellationToken cancellationToken) =>
        {
            var sessions = await queries.GetSessionsAsync(
                CourseId.From(courseId), cancellationToken);

            return Results.Ok(sessions);
        })
        .WithName("GetCourseSessions");

        return app;
    }
}
