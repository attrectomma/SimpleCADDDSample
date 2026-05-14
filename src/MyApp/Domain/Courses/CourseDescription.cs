namespace MyApp.Domain.Courses;

public readonly record struct CourseDescription
{
    public string Value { get; }

    private CourseDescription(string value) => Value = value;

    public static CourseDescription Empty => new(string.Empty);

    public static CourseDescription From(string? value)
    {
        var text = value?.Trim() ?? string.Empty;
        if (text.Length > 2000)
            throw new DomainException("Course description must not exceed 2000 characters.");
        return new(text);
    }

    public override string ToString() => Value;
}
