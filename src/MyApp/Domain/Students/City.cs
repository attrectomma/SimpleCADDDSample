namespace MyApp.Domain.Students;

public readonly record struct City
{
    public string Value { get; }

    private City(string value) => Value = value;

    public static City From(string value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            throw new DomainException("City must not be empty.");
        if (trimmed.Length > 100)
            throw new DomainException("City must not exceed 100 characters.");
        return new(trimmed);
    }

    public override string ToString() => Value;
}
