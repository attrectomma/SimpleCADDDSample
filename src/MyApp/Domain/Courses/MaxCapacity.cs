namespace MyApp.Domain.Courses;

public readonly record struct MaxCapacity
{
    public int Value { get; }

    private MaxCapacity(int value) => Value = value;

    public static MaxCapacity From(int value)
    {
        if (value is < 1 or > 500)
            throw new DomainException("Course max capacity must be between 1 and 500.");
        return new(value);
    }

    public override string ToString() => Value.ToString();
}
