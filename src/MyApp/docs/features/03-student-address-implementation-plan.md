# Implementation Plan: Student Address

## Summary

Add an `Address` value object to the `Student` aggregate. All address properties are modelled as
value types (no primitive obsession). Registration requires a complete address. Input validation
uses FluentValidation. Database constraints enforce the same rules at the persistence level.

---

## Task List

| #  | Task                                                        | Status      |
|----|-------------------------------------------------------------|-------------|
| 1  | Add FluentValidation NuGet package                          | done        |
| 2  | Create Address value types in `Domain/Student/`             | done        |
| 3  | Add Address to `Student` aggregate                          | done        |
| 4  | Update `RegisteredStudent.Register()` factory to require Address | done   |
| 5  | Add `UpdateAddress` method on `Student`                     | done        |
| 6  | Create EF Core owned-entity mapping for Address             | done        |
| 7  | Add EF migration (with default address for existing rows)   | done        |
| 8  | Create request record for RegisterStudentEndpoint           | done        |
| 9  | Create FluentValidation validator for the request           | done        |
| 10 | Wire FluentValidation in `Program.cs`                       | done        |
| 11 | Update RegisterStudentEndpoint to accept & validate request | done        |
| 12 | Add UpdateStudentAddress endpoint + validator               | done        |
| 13 | Update GetStudentById query/DTO to include address          | done        |
| 14 | Update integration tests for registration (happy path)      | done        |
| 15 | Add integration tests for validation failures               | done        |
| 16 | Add integration tests for address update                    | done        |
| 17 | Verify all existing tests still pass                        | done        |
| 18 | Update `scaffolding.md` with validation pattern             | done        |

---

## Detailed Steps

### 1. Add FluentValidation NuGet package

Add to `MyApp.csproj`:

```
FluentValidation.AspNetCore (or FluentValidation.DependencyInjectionExtensions)
```

Wire in `Program.cs` using `AddValidatorsFromAssemblyContaining<Program>()`.

---

### 2. Create Address value types in `Domain/Student/`

Each property of the address is a value type (record struct or sealed record):

| Value Type    | Wraps   | Nullable | Domain Rules                                         |
|---------------|---------|----------|------------------------------------------------------|
| `Street`      | string  | No       | Non-empty, max 200 chars                             |
| `City`        | string  | No       | Non-empty, max 100 chars                             |
| `State`       | string  | **Yes**  | Optional, max 100 chars, free text                   |
| `ZipCode`     | string  | No       | Non-empty, max 20 chars, alphanumeric + hyphen/space |
| `Country`     | string  | No       | Non-empty, ISO 3166-1 alpha-2 (2 chars, uppercase)   |

Each value type enforces its own invariant in a factory method. Example:

```csharp
namespace MyApp.Domain;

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
}
```

---

### 3. Add Address to `Student` aggregate

`Address` is a value object (sealed record) composed of the above value types.
`State` is nullable because not all countries have states/provinces:

```csharp
namespace MyApp.Domain;

public sealed record Address(Street Street, City City, State? State, ZipCode ZipCode, Country Country);
```

Add `Address` as a required property on the base `Student` record with a private setter.

---

### 4. Update `RegisteredStudent.Register()` factory

Change signature to `RegisteredStudent.Register(Address address)` so that an address is
mandatory at creation time. Update `ApprovedStudent.FromRegistered(...)` to carry the address
forward.

---

### 5. Add `UpdateAddress` method on `Student`

Address is updatable after registration. Add a method on the base `Student`:

```csharp
public void UpdateAddress(Address address) => Address = address;
```

This replaces the entire value object (value objects are always replaced, never mutated).

---

### 6. Create EF Core owned-entity mapping for Address

In `Data/Student/StudentConfiguration.cs`, configure `Address` as an owned type:

```csharp
builder.OwnsOne(s => s.Address, address =>
{
    address.Property(a => a.Street)
        .HasConversion(v => v.Value, s => Street.From(s))
        .HasColumnName("Address_Street")
        .HasMaxLength(200)
        .IsRequired();

    address.Property(a => a.State)
        .HasConversion(v => v!.Value.Value, s => State.From(s))
        .HasColumnName("Address_State")
        .HasMaxLength(100)
        .IsRequired(false);  // nullable

    // repeat for City (100, required), ZipCode (20, required), Country (2, required)
});
```

This embeds all address columns in the `Students` table — no separate table needed for a
value object.

---

### 7. Add EF migration

```bash
dotnet ef migrations add AddStudentAddress
```

Migration should produce `NOT NULL` columns (except `Address_State` which is nullable) with
appropriate `max length` constraints. The migration must include a default value for existing
rows:

```sql
ALTER TABLE "Students" ADD "Address_Street" varchar(200) NOT NULL DEFAULT 'Unknown';
ALTER TABLE "Students" ADD "Address_City" varchar(100) NOT NULL DEFAULT 'Unknown';
ALTER TABLE "Students" ADD "Address_State" varchar(100) NULL;
ALTER TABLE "Students" ADD "Address_ZipCode" varchar(20) NOT NULL DEFAULT '00000';
ALTER TABLE "Students" ADD "Address_Country" char(2) NOT NULL DEFAULT 'US';
```

After migration is generated, review and adjust the `defaultValue` in the generated C# migration
file to ensure existing students receive a placeholder address.

---

### 8. Create request record for RegisterStudentEndpoint

```csharp
public sealed record RegisterStudentRequest(
    string Street,
    string City,
    string? State,
    string ZipCode,
    string Country);
```

Nested inside the endpoint class or in the same file.

---

### 9. Create FluentValidation validator

File: `Endpoints/Student/RegisterStudentRequestValidator.cs`

```csharp
public sealed class RegisterStudentRequestValidator : AbstractValidator<RegisterStudentRequest>
{
    public RegisterStudentRequestValidator()
    {
        RuleFor(x => x.Street).NotEmpty().MaximumLength(200);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.State).MaximumLength(100);  // optional — no NotEmpty
        RuleFor(x => x.ZipCode)
            .NotEmpty()
            .MaximumLength(20)
            .Matches(@"^[A-Za-z0-9\s\-]+$")
            .WithMessage("ZipCode must contain only letters, digits, spaces, or hyphens.");
        RuleFor(x => x.Country)
            .NotEmpty()
            .Length(2)
            .Matches(@"^[A-Z]{2}$")
            .WithMessage("Country must be a valid ISO 3166-1 alpha-2 code (e.g., 'US', 'DE').");
    }
}
```

---

### 10. Wire FluentValidation in `Program.cs`

```csharp
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
```

Inject `IValidator<RegisterStudentRequest>` in the endpoint and call `ValidateAsync`.
Return `Results.ValidationProblem(...)` on failure.

---

### 11. Update RegisterStudentEndpoint

- Accept `RegisterStudentRequest` from body.
- Validate with FluentValidation; return 400 on failure.
- Map request properties to domain value types → build `Address`.
- Pass `Address` to `RegisteredStudent.Register(address)`.

---

### 12. Add UpdateStudentAddress endpoint + validator

New endpoint: `PUT /api/students/{id}/address`

File: `Endpoints/Student/UpdateStudentAddressEndpoint.cs`

- Accepts same address request shape.
- Reuses the same validator (or a shared `AddressRequestValidator`).
- Loads student via `IUnitOfWork`, calls `student.UpdateAddress(address)`, saves.
- Returns `204 No Content` on success, `404` if not found, `400` on validation failure.

This is a single-aggregate mutation → transaction script in the endpoint (no service).

---

### 13. Update GetStudentById query/DTO

Add address fields to `StudentDto` so the read side returns the stored address.

---

### 14. Update integration tests for registration (happy path)

Existing tests that call `POST /api/students` with `null` body must now supply a valid
`RegisterStudentRequest` JSON body.

---

### 15. Add integration tests for validation failures

| Test case                              | Expected |
|----------------------------------------|----------|
| Empty body / null                      | 400      |
| Missing street                         | 400      |
| Street exceeds 200 chars               | 400      |
| Invalid zip code (special chars)       | 400      |
| Invalid country code (3 chars)         | 400      |
| Null state (valid — optional)          | 201      |
| Valid request with all fields           | 201      |

---

### 16. Add integration tests for address update

| Test case                              | Expected |
|----------------------------------------|----------|
| Update address on registered student   | 204      |
| Update address on approved student     | 204      |
| Update with invalid data               | 400      |
| Update unknown student                 | 404      |
| Verify GET returns updated address     | 200      |

---

### 17. Verify all existing tests still pass

Run full test suite. Fix any tests broken by the new required address parameter.

---

### 18. Update `scaffolding.md`

Document the following patterns:

- Value objects as `readonly record struct` with factory validation.
- Owned entities for value objects in EF Core.
- FluentValidation at the endpoint boundary (not in domain).
- Validation returns `400 Bad Request`; domain exceptions return `409 Conflict`.
- Convention: validators live next to the endpoint they serve.

---

## Design Decisions

| Decision                                | Rationale                                              |
|-----------------------------------------|--------------------------------------------------------|
| Address is a **Value Object**, not an Entity | Address has no identity of its own. Two addresses with the same fields are equal by value. If multiple students share the same physical address, each holds an independent copy — no shared row, no FK. Replacing an address means creating a new value object, not mutating the existing one. This is the canonical DDD treatment of Address. |
| Owned entity, not separate table        | Since Address is a value object with no identity, it is embedded as columns in the `Students` table (EF Core owned type). No separate table, no PK, no deduplication. |
| Address on base `Student`, not subtypes | Address is universal — both Registered and Approved need it. |
| `State` is nullable/optional            | Not all countries have states/provinces. |
| Value types enforce invariants          | Defence in depth — domain rejects bad data even if validation is bypassed. |
| FluentValidation at endpoint boundary   | Fast feedback to clients; domain validation is a second safety net. |
| Validator file beside endpoint file     | Co-location — easy to find and maintain.               |
| `readonly record struct` for value types | Zero allocation, value equality, immutability.         |
| Database constraints mirror domain rules | Defence in depth — DB rejects bad data even if app layer is bypassed. |
| Default address for existing rows       | Non-nullable columns require a migration default. Existing students receive a placeholder address (`'Unknown'`, `'00000'`, `'US'`). |

---

## Resolved Questions

| # | Question | Decision |
|---|----------|----------|
| 1 | Should `State` be a free-text field or limited to known subdivisions? | Free text, max 100 chars. |
| 2 | Should the address be updatable after registration? | **Yes.** An `UpdateAddress` endpoint is added. |
| 3 | Should `ApproveStudent` response return the address? | No — approval returns just the ID. |
| 4 | Is a second address line needed? | No — single `Street` field. |
| 5 | Should existing students receive a default address? | **Yes.** Non-nullable columns (except State) with a default placeholder value in the migration. State is nullable. |
