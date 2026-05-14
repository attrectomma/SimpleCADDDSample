using Microsoft.EntityFrameworkCore;
using MyApp.Domain.Students;

namespace MyApp.Data;

public partial class ApplicationDbContext
{
    Task<RegisteredStudent?> IRepository<RegisteredStudent, StudentId>.TryFindAsync(
        StudentId id, CancellationToken cancellationToken)
        => RegisteredStudents
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    void IRepository<RegisteredStudent, StudentId>.Add(RegisteredStudent aggregate)
        => RegisteredStudents.Add(aggregate);

    void IRepository<RegisteredStudent, StudentId>.Delete(RegisteredStudent aggregate)
        => RegisteredStudents.Remove(aggregate);

    Task<ApprovedStudent?> IRepository<ApprovedStudent, StudentId>.TryFindAsync(
        StudentId id, CancellationToken cancellationToken)
        => ApprovedStudents
            .Include(s => s.Courses)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    void IRepository<ApprovedStudent, StudentId>.Add(ApprovedStudent aggregate)
        => ApprovedStudents.Add(aggregate);

    void IRepository<ApprovedStudent, StudentId>.Delete(ApprovedStudent aggregate)
        => ApprovedStudents.Remove(aggregate);
}
