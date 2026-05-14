using FluentValidation;
using MyApp.Data;
using MyApp.Domain.Students;

namespace MyApp.Endpoints.Students;

public static class UpdateStudentAddressEndpoint
{
    public static IEndpointRouteBuilder MapUpdateStudentAddressEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPut("/api/students/{id:guid}/address", async (
            Guid id,
            UpdateStudentAddressRequest request,
            IValidator<UpdateStudentAddressRequest> validator,
            IUnitOfWork unitOfWork,
            CancellationToken cancellationToken) =>
        {
            var validationResult = await validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
                return Results.ValidationProblem(validationResult.ToDictionary());

            var studentId = StudentId.From(id);

            // Try registered first, then approved.
            var regRepo = unitOfWork.GetRepository<RegisteredStudent, StudentId>();
            var registered = await regRepo.TryFindAsync(studentId, cancellationToken);
            if (registered is not null)
            {
                registered.UpdateAddress(request.ToAddress());
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Results.NoContent();
            }

            var approvedRepo = unitOfWork.GetRepository<ApprovedStudent, StudentId>();
            var approved = await approvedRepo.TryFindAsync(studentId, cancellationToken);
            if (approved is not null)
            {
                approved.UpdateAddress(request.ToAddress());
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Results.NoContent();
            }

            return Results.NotFound();
        })
        .WithName("UpdateStudentAddress");

        return app;
    }

    public sealed record UpdateStudentAddressRequest(
        string Street,
        string City,
        string? State,
        string ZipCode,
        string Country);
}
