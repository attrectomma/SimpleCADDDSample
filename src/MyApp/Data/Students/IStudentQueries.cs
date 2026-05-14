using MyApp.Domain.Students;

namespace MyApp.Data;

public interface IStudentQueries
{
    // DTO lives next to the query interface that owns it.
    record StudentDto(Guid Id, string Status, AddressDto Address);
    record StudentListItemDto(Guid Id, string Status, string City, string Country);

    record AddressDto(string Street, string City, string? State, string ZipCode, string Country);

    Task<StudentDto?> GetByIdAsync(StudentId id, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<StudentListItemDto> Items, int TotalCount)> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default);
}
