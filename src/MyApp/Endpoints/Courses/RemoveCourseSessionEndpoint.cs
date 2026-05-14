using MyApp.Data;
using MyApp.Domain;
using MyApp.Domain.Courses;

namespace MyApp.Endpoints.Courses;

public static class RemoveCourseSessionEndpoint
{
    public static IEndpointRouteBuilder MapRemoveCourseSessionEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapDelete("/api/courses/{courseId:guid}/sessions/{sessionId:guid}", async (
            Guid courseId,
            Guid sessionId,
            IUnitOfWork unitOfWork,
            CancellationToken cancellationToken) =>
        {
            var repository = unitOfWork.GetRepository<Course, CourseId>();
            var course = await repository.TryFindAsync(CourseId.From(courseId), cancellationToken);
            if (course is null)
                return Results.NotFound();

            try
            {
                course.RemoveSession(SessionId.From(sessionId));
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Results.NoContent();
            }
            catch (NotFoundException)
            {
                return Results.NotFound();
            }
        })
        .WithName("RemoveCourseSession");

        return app;
    }
}
