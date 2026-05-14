namespace MyApp.Domain.Students;

public readonly record struct ZipCode
{
    public string Value { get; }

    private ZipCode(string value) => Value = value;

    public static ZipCode From(string value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            throw new DomainException("ZipCode must not be empty.");
        if (trimmed.Length > 20)
            throw new DomainException("ZipCode must not exceed 20 characters.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(trimmed, @"^[A-Za-z0-9\s\-]+$"))
            throw new DomainException("ZipCode must contain only letters, digits, spaces, or hyphens.");
        return new(trimmed);
    }

    public override string ToString() => Value;
}
