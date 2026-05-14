using MyApp.Data;
using MyApp.Domain.Courses;

namespace MyApp.Endpoints.Courses;

public static class GetCourseByIdEndpoint
{
    public static IEndpointRouteBuilder MapGetCourseByIdEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/courses/{id:guid}", async (
            Guid id,
            ICourseQueries queries,
            CancellationToken cancellationToken) =>
        {
            // Convert raw Guid from route to strongly typed ID at the boundary.
            var courseId = CourseId.From(id);

            var course = await queries.GetByIdAsync(courseId, cancellationToken);

            return course is null ? Results.NotFound() : Results.Ok(course);
        })
        .WithName("GetCourseById");

        return app;
    }
}
