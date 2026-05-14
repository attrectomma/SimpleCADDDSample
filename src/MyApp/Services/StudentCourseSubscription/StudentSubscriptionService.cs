using MyApp.Data;
using MyApp.Domain;
using MyApp.Domain.Courses;
using MyApp.Domain.Students;

namespace MyApp.Services.StudentCourseSubscription;

public sealed class StudentSubscriptionService(IUnitOfWork unitOfWork) : IStudentSubscriptionService
{
    public async Task SubscribeAsync(StudentId studentId, CourseId courseId, CancellationToken cancellationToken)
    {
        var studentRepo = unitOfWork.GetRepository<ApprovedStudent, StudentId>();
        var student = await studentRepo.TryFindAsync(studentId, cancellationToken)
            ?? throw new NotFoundException("Student not found or not approved.");

        var courseRepo = unitOfWork.GetRepository<Course, CourseId>();
        var course = await courseRepo.TryFindAsync(courseId, cancellationToken)
            ?? throw new NotFoundException("Course not found.");

        // Domain validates student-side limits (max 3 courses, no duplicate).
        student.Subscribe(course);

        // Service validates course-side capacity.
        if (course.Students.Count >= course.MaxCapacity.Value)
            throw new DomainException($"Course has reached its maximum capacity of {course.MaxCapacity.Value} students.");

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
