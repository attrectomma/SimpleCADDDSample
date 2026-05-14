---
description: "Use when creating or modifying domain entities, value objects, strongly typed IDs, aggregate roots, child entities, or domain exceptions. Covers DDD tactical patterns for this codebase."
applyTo: "**/Domain/**"
---
# Domain Modeling Conventions

## Strongly Typed IDs

`readonly record struct` wrapping `Guid`. Zero heap allocation, value equality, immutability.

```csharp
public readonly record struct ItemId(Guid Value)
{
    public static ItemId New() => new(Guid.NewGuid());
    public static ItemId From(Guid value) => new(value);
    public override string ToString() => Value.ToString();
}
```

## Value Objects

Wrap ALL domain properties — never use bare primitives (`string`, `int`, `decimal`) as aggregate properties or factory/method parameters when two or more parameters share the same CLR type.

Exception: a bare primitive is acceptable when a factory or method has only ONE parameter of that CLR type.

Shape: `readonly record struct` with private constructor and `From(...)` factory.

```csharp
public readonly record struct Title
{
    public string Value { get; }
    private Title(string value) => Value = value;

    public static Title From(string value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            throw new DomainException("Title must not be empty.");
        return new Title(trimmed);
    }

    public override string ToString() => Value;
}
```

## Aggregate Roots

- `sealed class` with private setters (EF Core change tracker relies on reference equality).
- Private parameterless constructor for EF Core materialiser.
- `static Create(...)` factory method — owns all invariant checks.
- Factory accepts value objects, not raw primitives.

```csharp
public sealed class Item
{
    public ItemId Id { get; private set; }
    public Title Title { get; private set; }

    private Item() { }

    public static Item Create(Title title)
    {
        return new() { Id = ItemId.New(), Title = title };
    }
}
```

## Child Entities

- Own strongly typed ID.
- `internal` parameterless constructor + `internal static Create(...)` factory.
- Only the aggregate root creates/removes children.
- Root holds `private List<Child>`, exposes `IReadOnlyList<Child>`.

```csharp
public sealed class Part
{
    public PartId Id { get; private set; }
    public string Name { get; private set; } = string.Empty;

    internal Part() { }

    internal static Part Create(PartId id, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Part name must not be empty.");
        return new() { Id = id, Name = name.Trim() };
    }
}
```

Root with child collection:

```csharp
public sealed class Item
{
    public ItemId Id { get; private set; }

    private List<Part> _parts = [];
    public IReadOnlyList<Part> Parts => _parts.AsReadOnly();

    private Item() { }

    public Part AddPart(string name)
    {
        if (_parts.Any(p => p.Name == name.Trim()))
            throw new DomainException($"A part named '{name.Trim()}' already exists.");
        var part = Part.Create(PartId.New(), name);
        _parts.Add(part);
        return part;
    }

    public void RemovePart(PartId partId)
    {
        var part = _parts.FirstOrDefault(p => p.Id == partId)
            ?? throw new NotFoundException($"Part {partId} not found.");
        _parts.Remove(part);
    }
}
```

## Domain Exceptions

- `DomainException` → mapped to `409 Conflict` by GlobalExceptionHandler.
- `NotFoundException` → mapped to `404 Not Found` by GlobalExceptionHandler.

## Policy Values

No magic numbers — domain policy values (limits, durations, thresholds) must be named constants on the relevant class:

```csharp
public const int MaxActiveLoansPerMember = 3;
```

## Composite Value Objects

Compose value objects into larger value objects using `sealed record`:

```csharp
public sealed record Address(Street Street, City City, State? State, ZipCode ZipCode, Country Country);
```
