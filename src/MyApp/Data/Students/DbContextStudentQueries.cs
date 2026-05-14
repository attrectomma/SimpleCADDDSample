using Microsoft.EntityFrameworkCore;
using MyApp.Domain.Students;

namespace MyApp.Data;

public sealed class DbContextStudentQueries(ApplicationDbContext dbContext) : IStudentQueries
{
    public async Task<IStudentQueries.StudentDto?> GetByIdAsync(
        StudentId id, CancellationToken cancellationToken = default)
    {
        return await dbContext.Students
            .Where(s => s.Id == id)
            .Select(s => new IStudentQueries.StudentDto(
                s.Id.Value,
                EF.Property<string>(s, "StudentType"),
                new IStudentQueries.AddressDto(
                    s.Address.Street.Value,
                    s.Address.City.Value,
                    s.Address.State != null ? s.Address.State.Value.Value : null,
                    s.Address.ZipCode.Value,
                    s.Address.Country.Value)))
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<IStudentQueries.StudentListItemDto> Items, int TotalCount)> ListAsync(
        int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Students.AsNoTracking();

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(s => s.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new IStudentQueries.StudentListItemDto(
                s.Id.Value,
                EF.Property<string>(s, "StudentType"),
                s.Address.City.Value,
                s.Address.Country.Value))
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
