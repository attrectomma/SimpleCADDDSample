using Microsoft.EntityFrameworkCore;
using MyApp.Domain;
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
            try
            {
                await service.SubscribeAsync(
                    StudentId.From(studentId), CourseId.From(courseId), cancellationToken);
                return Results.NoContent();
            }
            catch (NotFoundException)
            {
                return Results.NotFound();
            }
            catch (DomainException ex)
            {
                return Results.Conflict(new ErrorResponse(ex.Message));
            }
            catch (DbUpdateConcurrencyException)
            {
                return Results.Conflict(new ErrorResponse("Concurrent modification detected. Please retry."));
            }
        })
        .WithName("SubscribeStudentToCourse");

        return app;
    }

    public sealed record ErrorResponse(string Error);
}
