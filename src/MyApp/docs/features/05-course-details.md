# Feature 5 — Course Details (Title, Description, Capacity)

## Goal

Enrich the `Course` aggregate with a small set of meaningful properties: a **Title**,
a **Description**, and a **MaxCapacity**. These are modelled as value objects following
the project's DDD conventions (no primitive obsession, factory method, validation at
creation time).

---

## Domain Concept

A Course currently has only an ID and child Sessions. In any real system a course needs
at minimum a human-readable title, a short description, and a limit on how many students
may subscribe.

| Property       | Value Object    | Underlying Type | Rules                                          |
|----------------|-----------------|-----------------|------------------------------------------------|
| `Title`        | `CourseTitle`   | `string`        | Non-empty, max 150 chars, trimmed              |
| `Description`  | `CourseDescription` | `string`   | Max 2000 chars, may be empty (default `""`)    |
| `MaxCapacity`  | `MaxCapacity`   | `int`           | Positive integer (1–500)                       |

---

## Design

### Domain (`Domain/Courses/`)

#### `CourseTitle` (new file)

```csharp
public readonly record struct CourseTitle
{
    public string Value { get; }

    private CourseTitle(string value) => Value = value;

    public static CourseTitle From(string value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            throw new DomainException("Course title must not be empty.");
        if (trimmed.Length > 150)
            throw new DomainException("Course title must not exceed 150 characters.");
        return new(trimmed);
    }

    public override string ToString() => Value;
}
```

#### `CourseDescription` (new file)

```csharp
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
```

#### `MaxCapacity` (new file)

```csharp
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
```

#### `Course` (modified)

Update the factory method to require the new properties and add an `Update` method:

```csharp
public sealed record Course
{
    public CourseId Id { get; private set; }
    public CourseTitle Title { get; private set; } = null!;
    public CourseDescription Description { get; private set; } = CourseDescription.Empty;
    public MaxCapacity MaxCapacity { get; private set; } = null!;

    // ... existing _students, _sessions ...

    private Course() { }

    public static Course Create(CourseTitle title, CourseDescription description, MaxCapacity maxCapacity)
    {
        return new()
        {
            Id = CourseId.New(),
            Title = title,
            Description = description,
            MaxCapacity = maxCapacity
        };
    }

    public void Update(CourseTitle title, CourseDescription description, MaxCapacity maxCapacity)
    {
        Title = title;
        Description = description;
        MaxCapacity = maxCapacity;
    }

    // ... existing session methods unchanged ...
}
```

---

### Persistence (`Data/Courses/`)

#### `CourseConfiguration` (modified)

Add column mappings for the new value objects:

```csharp
builder.Property(x => x.Title)
    .HasConversion(t => t.Value, v => CourseTitle.From(v))
    .HasMaxLength(150)
    .IsRequired();

builder.Property(x => x.Description)
    .HasConversion(d => d.Value, v => CourseDescription.From(v))
    .HasMaxLength(2000)
    .IsRequired();

builder.Property(x => x.MaxCapacity)
    .HasConversion(m => m.Value, v => MaxCapacity.From(v))
    .IsRequired();
```

#### EF Migration

Add a migration: `AddCourseDetails`.

Provide sensible defaults for existing rows (e.g. `Title = "Untitled"`, `Description = ""`,
`MaxCapacity = 30`).

#### `ICourseQueries` / `DbContextCourseQueries` (modified)

Update `CourseDto` to include the new fields:

```csharp
record CourseDto(Guid Id, string Title, string Description, int MaxCapacity);
```

---

### Endpoints (`Endpoints/Courses/`)

#### `CreateCourseEndpoint` (modified)

Accept a request body instead of an empty POST:

```
POST /api/courses
Body: { "title": "...", "description": "...", "maxCapacity": 30 }
Returns 201 + CourseResponse(Id, Title, Description, MaxCapacity)
```

#### `UpdateCourseEndpoint` (new)

```
PUT /api/courses/{id}
Body: { "title": "...", "description": "...", "maxCapacity": 30 }
Returns 200 + CourseResponse
Returns 404 if course not found
```

#### `GetCourseByIdEndpoint` (modified)

Response now includes Title, Description, and MaxCapacity.

#### Validation (FluentValidation)

| Endpoint       | Field          | Rule                                     |
|----------------|----------------|------------------------------------------|
| Create / Update | `Title`       | Not empty, max 150 chars                 |
| Create / Update | `Description` | Max 2000 chars (optional)                |
| Create / Update | `MaxCapacity` | Required, between 1 and 500              |

---

### Subscription Service Refactor (`Services/StudentCourseSubscription/`)

The current `StudentSubscriptionService` hard-codes the course-side capacity check:

```csharp
if (course.Students.Count >= 3)
    throw new DomainException("Course cannot have more than 3 students.");
```

This must be replaced with the course's own `MaxCapacity`:

```csharp
if (course.Students.Count >= course.MaxCapacity.Value)
    throw new DomainException($"Course has reached its maximum capacity of {course.MaxCapacity.Value} students.");
```

This also moves the limit from an arbitrary magic number to a per-course configurable value,
which is the correct DDD approach (the aggregate owns its own invariants).

---

### Tests (`tests/MyApp.IntegrationTests/Endpoints/Course/`)

| # | Test                                                              |
|---|-------------------------------------------------------------------|
| 1 | `CreateCourse_ReturnsCreated` — happy path with all fields        |
| 2 | `CreateCourse_MissingTitle_ReturnsBadRequest`                     |
| 3 | `CreateCourse_TitleTooLong_ReturnsBadRequest`                     |
| 4 | `CreateCourse_InvalidCapacity_ReturnsBadRequest`                  |
| 5 | `UpdateCourse_ReturnsOk` — happy path                             |
| 6 | `UpdateCourse_CourseNotFound_ReturnsNotFound`                     |
| 7 | `UpdateCourse_InvalidBody_ReturnsBadRequest`                      |
| 8 | `GetCourseById_IncludesNewFields`                                 |

### Tests (`tests/MyApp.IntegrationTests/Endpoints/StudentCourseSubscription/`)

The following tests currently rely on the hard-coded limit of 3 and must be refactored:

| # | Test                                              | Change Required                                    |
|---|---------------------------------------------------|----------------------------------------------------|
| 1 | `Subscribe_CourseLimit_FourthStudent_Returns409`   | Create course with `maxCapacity: 3`, keep logic    |
| 2 | `Subscribe_ConcurrentRequests_CourseLimit_OnlyOneSucceeds` | Create course with `maxCapacity: 3`, keep logic |

All subscription tests that call `CreateCourseAsync()` must be updated since `POST /api/courses`
now requires a body (title, description, maxCapacity).

The `IntegrationTestBase.CreateCourseAsync()` helper must be updated to send a JSON body:

```csharp
protected async Task<Guid> CreateCourseAsync(int maxCapacity = 30)
{
    var response = await Client.PostAsJsonAsync("/api/courses", new
    {
        Title = $"Course {Guid.NewGuid():N[..8]}",
        Description = "Test course",
        MaxCapacity = maxCapacity
    });
    response.EnsureSuccessStatusCode();
    var body = await response.Content.ReadFromJsonAsync<IdResponse>();
    return body!.Id;
}
```

The course-limit tests should call `CreateCourseAsync(maxCapacity: 3)` to preserve the
existing assertions while exercising the real per-course capacity.

---

## Task List

| #  | Task                                                          | Status      |
|----|---------------------------------------------------------------|-------------|
| 1  | Create `CourseTitle` value object                             | done        |
| 2  | Create `CourseDescription` value object                       | done        |
| 3  | Create `MaxCapacity` value object                             | done        |
| 4  | Update `Course` aggregate (factory + Update method)           | done        |
| 5  | Update `CourseConfiguration` EF mapping                       | done        |
| 6  | Add EF migration `AddCourseDetails`                           | done        |
| 7  | Update `ICourseQueries` / `DbContextCourseQueries`            | done        |
| 8  | Update `CreateCourseEndpoint` (accept body, return new fields)| done        |
| 9  | Add `CreateCourseRequestValidator`                            | done        |
| 10 | Add `UpdateCourseEndpoint` + validator                        | done        |
| 11 | Update `GetCourseByIdEndpoint` response                       | done        |
| 12 | Refactor `StudentSubscriptionService` — replace hard-coded 3 with `course.MaxCapacity` | done |
| 13 | Update `IntegrationTestBase.CreateCourseAsync()` helper       | done        |
| 14 | Update subscription tests (course-limit tests use explicit capacity) | done        |
| 15 | Add new integration tests for create/update/validation        | done        |
| 16 | Verify all tests pass                                         | done        |
