namespace MyApp.Domain.Courses;

public readonly record struct CourseTitle
{
    public string Value { get; }

    private CourseTitle(string value) => Value = value;

    public static CourseTitle From(string value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            throw new DomainException("Course title must not be empty.");
        if (trimmed.Length > 150)
            throw new DomainException("Course title must not exceed 150 characters.");
        return new(trimmed);
    }

    public override string ToString() => Value;
}
