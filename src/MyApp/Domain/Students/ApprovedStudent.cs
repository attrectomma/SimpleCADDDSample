using MyApp.Domain.Courses;

namespace MyApp.Domain.Students;

public sealed record ApprovedStudent : Student
{
    // Non-readonly so EF Core can swap in its own change-tracking collection on materialisation.
    private List<Course> _courses = [];
    public IReadOnlyList<Course> Courses => _courses.AsReadOnly();

    // Required by EF Core materialiser.
    private ApprovedStudent() { }

    private ApprovedStudent(StudentId id, Address address) : base(id, address) { }

    internal static ApprovedStudent FromRegistered(StudentId id, Address address) => new(id, address);

    public void Subscribe(Course course)
    {
        if (_courses.Any(c => c.Id == course.Id))
            throw new DomainException("Student is already subscribed to this course.");

        if (_courses.Count >= 3)
            throw new DomainException("Student cannot subscribe to more than 3 courses.");

        _courses.Add(course);
    }
}
