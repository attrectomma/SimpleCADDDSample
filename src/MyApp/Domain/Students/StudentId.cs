namespace MyApp.Domain.Students;

public readonly record struct StudentId(Guid Value)
{
    public static StudentId New() => new(Guid.NewGuid());

    public static StudentId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
