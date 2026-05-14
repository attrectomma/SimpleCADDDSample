using FluentValidation;
using MyApp.Data;
using MyApp.Domain.Courses;

namespace MyApp.Endpoints.Courses;

public static class UpdateCourseEndpoint
{
    public static IEndpointRouteBuilder MapUpdateCourseEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPut("/api/courses/{id:guid}", async (
            Guid id,
            UpdateCourseRequest request,
            IValidator<UpdateCourseRequest> validator,
            IUnitOfWork unitOfWork,
            CancellationToken cancellationToken) =>
        {
            var validationResult = await validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
                return Results.ValidationProblem(validationResult.ToDictionary());

            var repository = unitOfWork.GetRepository<Course, CourseId>();
            var course = await repository.TryFindAsync(CourseId.From(id), cancellationToken);
            if (course is null)
                return Results.NotFound();

            course.Update(
                CourseTitle.From(request.Title),
                CourseDescription.From(request.Description),
                MaxCapacity.From(request.MaxCapacity));

            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Results.Ok(new CourseResponse(
                course.Id.Value, course.Title.Value, course.Description.Value, course.MaxCapacity.Value));
        })
        .WithName("UpdateCourse");

        return app;
    }

    public sealed record UpdateCourseRequest(string Title, string? Description, int MaxCapacity);
    public sealed record CourseResponse(Guid Id, string Title, string Description, int MaxCapacity);
}
