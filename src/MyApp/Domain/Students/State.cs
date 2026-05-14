namespace MyApp.Domain.Students;

public readonly record struct State
{
    public string Value { get; }

    private State(string value) => Value = value;

    public static State From(string value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            throw new DomainException("State must not be empty.");
        if (trimmed.Length > 100)
            throw new DomainException("State must not exceed 100 characters.");
        return new(trimmed);
    }

    public override string ToString() => Value;
}
