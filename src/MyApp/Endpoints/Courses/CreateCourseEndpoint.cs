using FluentValidation;
using MyApp.Data;
using MyApp.Domain.Courses;

namespace MyApp.Endpoints.Courses;

public static class CreateCourseEndpoint
{
    public static IEndpointRouteBuilder MapCreateCourseEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/courses", async (
            CreateCourseRequest request,
            IValidator<CreateCourseRequest> validator,
            IUnitOfWork unitOfWork,
            CancellationToken cancellationToken) =>
        {
            var validationResult = await validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
                return Results.ValidationProblem(validationResult.ToDictionary());

            var course = Course.Create(
                CourseTitle.From(request.Title),
                CourseDescription.From(request.Description),
                MaxCapacity.From(request.MaxCapacity));

            var repository = unitOfWork.GetRepository<Course, CourseId>();
            repository.Add(course);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Results.Created(
                $"/api/courses/{course.Id.Value}",
                new CourseResponse(course.Id.Value, course.Title.Value, course.Description.Value, course.MaxCapacity.Value));
        })
        .WithName("CreateCourse");

        return app;
    }

    public sealed record CreateCourseRequest(string Title, string? Description, int MaxCapacity);
    public sealed record CourseResponse(Guid Id, string Title, string Description, int MaxCapacity);
}
