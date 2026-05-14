namespace MyApp.Domain.Students;

public readonly record struct Street
{
    public string Value { get; }

    private Street(string value) => Value = value;

    public static Street From(string value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            throw new DomainException("Street must not be empty.");
        if (trimmed.Length > 200)
            throw new DomainException("Street must not exceed 200 characters.");
        return new(trimmed);
    }

    public override string ToString() => Value;
}
