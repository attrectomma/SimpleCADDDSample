using MyApp.Data;
using MyApp.Domain.Students;

namespace MyApp.Endpoints.Students;

public static class ApproveStudentEndpoint
{
    public static IEndpointRouteBuilder MapApproveStudentEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/students/{id:guid}/approve", async (
            Guid id,
            IUnitOfWork unitOfWork,
            CancellationToken cancellationToken) =>
        {
            var studentId = StudentId.From(id);

            var regRepo = unitOfWork.GetRepository<RegisteredStudent, StudentId>();
            var registered = await regRepo.TryFindAsync(studentId, cancellationToken);

            if (registered is null)
            {
                var approvedRepo = unitOfWork.GetRepository<ApprovedStudent, StudentId>();
                var existing = await approvedRepo.TryFindAsync(studentId, cancellationToken);
                return existing is not null
                    ? Results.Conflict(new ErrorResponse("Student is already approved."))
                    : Results.NotFound();
            }

            var approved = registered.Approve();

            regRepo.Delete(registered);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            unitOfWork.GetRepository<ApprovedStudent, StudentId>().Add(approved);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Results.Ok(new ApproveResponse(approved.Id.Value));
        })
        .WithName("ApproveStudent");

        return app;
    }

    public sealed record ApproveResponse(Guid Id);
    public sealed record ErrorResponse(string Error);
}
