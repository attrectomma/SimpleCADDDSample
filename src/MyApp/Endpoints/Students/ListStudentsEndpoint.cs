using MyApp.Data;

namespace MyApp.Endpoints.Students;

public static class ListStudentsEndpoint
{
    public static IEndpointRouteBuilder MapListStudentsEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/students", async (
            int? page,
            int? pageSize,
            IStudentQueries queries,
            CancellationToken cancellationToken) =>
        {
            var p = Math.Max(page ?? 1, 1);
            var ps = Math.Clamp(pageSize ?? 10, 1, 50);

            var (items, totalCount) = await queries.ListAsync(p, ps, cancellationToken);

            return Results.Ok(new ListStudentsResponse(items, p, ps, totalCount));
        })
        .WithName("ListStudents");

        return app;
    }

    public sealed record ListStudentsResponse(
        IReadOnlyList<IStudentQueries.StudentListItemDto> Items,
        int Page,
        int PageSize,
        int TotalCount);
}
