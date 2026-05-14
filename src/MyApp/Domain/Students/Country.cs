namespace MyApp.Domain.Students;

public readonly record struct Country
{
    public string Value { get; }

    private Country(string value) => Value = value;

    public static Country From(string value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length != 2)
            throw new DomainException("Country must be exactly 2 characters (ISO 3166-1 alpha-2).");
        if (!System.Text.RegularExpressions.Regex.IsMatch(trimmed, @"^[A-Z]{2}$"))
            throw new DomainException("Country must be uppercase letters only (ISO 3166-1 alpha-2).");
        return new(trimmed);
    }

    public override string ToString() => Value;
}
