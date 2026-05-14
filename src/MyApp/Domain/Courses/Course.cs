using MyApp.Domain.Students;

namespace MyApp.Domain.Courses;

public sealed record Course
{
    public CourseId Id { get; private set; }
    public CourseTitle Title { get; private set; }
    public CourseDescription Description { get; private set; }
    public MaxCapacity MaxCapacity { get; private set; }

    private List<ApprovedStudent> _students = [];
    public IReadOnlyList<ApprovedStudent> Students => _students.AsReadOnly();

    private List<Session> _sessions = [];
    public IReadOnlyList<Session> Sessions => _sessions.AsReadOnly();

    // Required by EF Core materialiser. Private so nothing outside EF can call it.
    private Course() { }

    public static Course Create(CourseTitle title, CourseDescription description, MaxCapacity maxCapacity)
    {
        return new()
        {
            Id = CourseId.New(),
            Title = title,
            Description = description,
            MaxCapacity = maxCapacity
        };
    }

    public void Update(CourseTitle title, CourseDescription description, MaxCapacity maxCapacity)
    {
        Title = title;
        Description = description;
        MaxCapacity = maxCapacity;
    }

    public Session AddSession(string title, DateOnly startDate, DateOnly endDate)
    {
        if (_sessions.Any(s => s.Title == title.Trim()))
            throw new DomainException($"A session titled '{title.Trim()}' already exists in this course.");

        var session = Session.Create(SessionId.New(), title, startDate, endDate);
        _sessions.Add(session);
        return session;
    }

    public void RemoveSession(SessionId sessionId)
    {
        var session = _sessions.FirstOrDefault(s => s.Id == sessionId)
            ?? throw new NotFoundException($"Session {sessionId} not found in this course.");
        _sessions.Remove(session);
    }
}
