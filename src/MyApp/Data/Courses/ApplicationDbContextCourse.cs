using Microsoft.EntityFrameworkCore;
using MyApp.Domain.Courses;

namespace MyApp.Data;

public partial class ApplicationDbContext
{
    Task<Course?> IRepository<Course, CourseId>.TryFindAsync(
        CourseId id, CancellationToken cancellationToken)
        => Courses
            .Include(c => c.Students)
            .Include(c => c.Sessions)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    void IRepository<Course, CourseId>.Add(Course aggregate)
        => Courses.Add(aggregate);

    void IRepository<Course, CourseId>.Delete(Course aggregate)
        => Courses.Remove(aggregate);
}
