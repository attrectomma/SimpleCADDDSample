using FluentValidation;
using MyApp.Data;
using MyApp.Domain.Students;

namespace MyApp.Endpoints.Students;

public static class RegisterStudentEndpoint
{
    public static IEndpointRouteBuilder MapRegisterStudentEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/students", async (
            RegisterStudentRequest request,
            IValidator<RegisterStudentRequest> validator,
            IUnitOfWork unitOfWork,
            CancellationToken cancellationToken) =>
        {
            var validationResult = await validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
                return Results.ValidationProblem(validationResult.ToDictionary());

            var student = RegisteredStudent.Register(request.ToAddress());

            var repository = unitOfWork.GetRepository<RegisteredStudent, StudentId>();
            repository.Add(student);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Results.Created(
                $"/api/students/{student.Id.Value}",
                new StudentResponse(student.Id.Value));
        })
        .WithName("RegisterStudent");

        return app;
    }

    public sealed record RegisterStudentRequest(
        string Street,
        string City,
        string? State,
        string ZipCode,
        string Country);

    public sealed record StudentResponse(Guid Id);
}
