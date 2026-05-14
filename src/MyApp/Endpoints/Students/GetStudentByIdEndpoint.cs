using MyApp.Data;
using MyApp.Domain.Students;

namespace MyApp.Endpoints.Students;

public static class GetStudentByIdEndpoint
{
    public static IEndpointRouteBuilder MapGetStudentByIdEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/students/{id:guid}", async (
            Guid id,
            IStudentQueries queries,
            CancellationToken cancellationToken) =>
        {
            // Convert raw Guid from route to strongly typed ID at the boundary.
            var studentId = StudentId.From(id);

            var student = await queries.GetByIdAsync(studentId, cancellationToken);

            return student is null ? Results.NotFound() : Results.Ok(student);
        })
        .WithName("GetStudentById");

        return app;
    }
}
