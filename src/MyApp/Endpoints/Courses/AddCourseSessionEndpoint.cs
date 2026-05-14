using FluentValidation;
using MyApp.Data;
using MyApp.Domain;
using MyApp.Domain.Courses;

namespace MyApp.Endpoints.Courses;

public static class AddCourseSessionEndpoint
{
    public static IEndpointRouteBuilder MapAddCourseSessionEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/courses/{courseId:guid}/sessions", async (
            Guid courseId,
            AddCourseSessionRequest request,
            IValidator<AddCourseSessionRequest> validator,
            IUnitOfWork unitOfWork,
            CancellationToken cancellationToken) =>
        {
            var validationResult = await validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
                return Results.ValidationProblem(validationResult.ToDictionary());

            var repository = unitOfWork.GetRepository<Course, CourseId>();
            var course = await repository.TryFindAsync(CourseId.From(courseId), cancellationToken);
            if (course is null)
                return Results.NotFound();

            try
            {
                var session = course.AddSession(request.Title, request.StartDate, request.EndDate);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Results.Created(
                    $"/api/courses/{courseId}/sessions/{session.Id.Value}",
                    new SessionResponse(session.Id.Value, session.Title, session.StartDate, session.EndDate));
            }
            catch (DomainException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        })
        .WithName("AddCourseSession");

        return app;
    }

    public sealed record AddCourseSessionRequest(string Title, DateOnly StartDate, DateOnly EndDate);
    public sealed record SessionResponse(Guid Id, string Title, DateOnly StartDate, DateOnly EndDate);
}
