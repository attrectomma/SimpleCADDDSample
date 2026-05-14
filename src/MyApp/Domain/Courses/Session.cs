namespace MyApp.Domain.Courses;

public sealed record Session
{
    public SessionId Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }

    // Required by EF Core materialiser. Internal so nothing outside the aggregate can call it.
    internal Session() { }

    // Called exclusively by Course.AddSession().
    internal static Session Create(SessionId id, string title, DateOnly startDate, DateOnly endDate)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Session title must not be empty.");
        if (title.Length > 200)
            throw new DomainException("Session title must not exceed 200 characters.");
        if (endDate < startDate)
            throw new DomainException("Session end date must not be before start date.");

        return new()
        {
            Id = id,
            Title = title.Trim(),
            StartDate = startDate,
            EndDate = endDate
        };
    }
}
