using MyApp.Domain.Courses;
using MyApp.Domain.Students;
using MyApp.Services.StudentCourseSubscription;

namespace MyApp.Endpoints.StudentCourseSubscription;

public static class StudentCourseSubscriptionEndpoint
{
    public static IEndpointRouteBuilder MapStudentCourseSubscriptionEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/students/{studentId:guid}/courses/{courseId:guid}", async (
            Guid studentId,
            Guid courseId,
            IStudentSubscriptionService service,
            CancellationToken cancellationToken) =>
        {
            await service.SubscribeAsync(
                StudentId.From(studentId), CourseId.From(courseId), cancellationToken);
            return Results.NoContent();
        })
        .WithName("SubscribeStudentToCourse");

        return app;
    }
}
