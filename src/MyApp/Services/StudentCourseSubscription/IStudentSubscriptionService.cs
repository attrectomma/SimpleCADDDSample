using MyApp.Domain.Courses;
using MyApp.Domain.Students;

namespace MyApp.Services.StudentCourseSubscription;

public interface IStudentSubscriptionService
{
    Task SubscribeAsync(StudentId studentId, CourseId courseId, CancellationToken cancellationToken);
}
