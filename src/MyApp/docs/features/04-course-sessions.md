# Feature 4 — Course Sessions (Child Entity inside Course Aggregate)

## Goal

Introduce a `Session` entity owned by the `Course` aggregate, with `Course` as the aggregate root.
This gives us a concrete example of **multiple entities forming an aggregate** — something the
codebase doesn't demonstrate yet. The feature is intentionally small: a Session is just a
titled time-slot that belongs to exactly one Course.

---

## Domain Concept

A **Session** represents a single scheduled meeting within a course (e.g. "Lecture 1",
"Lab — Week 3"). Real-world analogy: a university course has many sessions on its syllabus.

| Property    | Type          | Rules                                             |
|-------------|---------------|---------------------------------------------------|
| `SessionId` | strongly-typed ID (record struct, same style as `CourseId`) | Assigned by the domain via `Guid.NewGuid()` |
| `Title`     | `string`      | Non-empty, max 200 chars                          |
| `StartDate` | `DateOnly`    | Must not be in the past (at creation time)        |
| `EndDate`   | `DateOnly`    | Must be ≥ `StartDate`                             |

`Session` has **no public constructor** — it can only be created through `Course.AddSession(...)`.
This enforces the aggregate-root-as-gatekeeper pattern.

---

## Why This Feature Is a Good Fit

1. **Small surface area** — one child entity, a handful of fields, no cross-aggregate interactions.
2. **Aggregate invariant** — Course can enforce rules on its sessions (e.g. no duplicate titles,
   maximum number of sessions).
3. **CRUD through the root** — add / remove / list sessions all go through Course, showing
   the canonical DDD aggregate access pattern.
4. **No new external dependencies** — just domain code, EF mapping, endpoints, and tests.

---

## Design

### Domain (`Domain/Courses/`)

#### `SessionId` (new file)

```csharp
public readonly record struct SessionId(Guid Value)
{
    public static SessionId New() => new(Guid.NewGuid());
    public static SessionId From(Guid value) => new(value);
    public override string ToString() => Value.ToString();
}
```

#### `Session` (new file)

```csharp
public sealed record Session
{
    public SessionId Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }

    // EF Core materialiser only.
    internal Session() { }

    // Called exclusively by Course.AddSession().
    internal static Session Create(SessionId id, string title, DateOnly startDate, DateOnly endDate)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Session title must not be empty.");
        if (title.Length > 200)
            throw new DomainException("Session title must not exceed 200 characters.");
        if (endDate < startDate)
            throw new DomainException("Session end date must not be before start date.");

        return new()
        {
            Id = id,
            Title = title.Trim(),
            StartDate = startDate,
            EndDate = endDate
        };
    }
}
```

#### `Course` (modified)

Add a `_sessions` backing field + public read-only list, plus mutating methods:

```csharp
private List<Session> _sessions = [];
public IReadOnlyList<Session> Sessions => _sessions.AsReadOnly();

public Session AddSession(string title, DateOnly startDate, DateOnly endDate)
{
    if (_sessions.Any(s => s.Title == title.Trim()))
        throw new DomainException($"A session titled '{title.Trim()}' already exists in this course.");

    var session = Session.Create(SessionId.New(), title, startDate, endDate);
    _sessions.Add(session);
    return session;
}

public void RemoveSession(SessionId sessionId)
{
    var session = _sessions.FirstOrDefault(s => s.Id == sessionId)
        ?? throw new NotFoundException($"Session {sessionId} not found in this course.");
    _sessions.Remove(session);
}
```

**Aggregate invariant enforced**: no two sessions in the same course may share a title.

---

### Persistence (`Data/Courses/`)

#### `CourseConfiguration` (modified)

Map Session as an owned collection (or a regular dependent entity with FK):

```csharp
builder.OwnsMany(c => c.Sessions, sb =>
{
    sb.ToTable("CourseSessions");

    sb.HasKey(s => s.Id);

    sb.Property(s => s.Id)
        .HasConversion(id => id.Value, value => SessionId.From(value))
        .HasColumnType("uuid")
        .ValueGeneratedNever();

    sb.Property(s => s.Title)
        .HasMaxLength(200)
        .IsRequired();

    sb.Property(s => s.StartDate)
        .IsRequired();

    sb.Property(s => s.EndDate)
        .IsRequired();
});
```

Using `OwnsMany` reinforces that Session has no independent identity outside its Course —
consistent with aggregate semantics.

#### EF Migration

Add a migration: `AddCourseSessions`.

#### `ICourseQueries` / `DbContextCourseQueries` (modified)

Extend the existing `CourseDto` (or add a new query method) to include sessions:

```csharp
record SessionDto(Guid Id, string Title, DateOnly StartDate, DateOnly EndDate);
record CourseDetailDto(Guid Id, IReadOnlyList<SessionDto> Sessions);

Task<CourseDetailDto?> GetDetailByIdAsync(CourseId id, CancellationToken ct = default);
```

---

### Endpoints (`Endpoints/Courses/`)

| Verb     | Route                                       | Handler                       | Notes                             |
|----------|---------------------------------------------|-------------------------------|-----------------------------------|
| `POST`   | `/api/courses/{courseId}/sessions`           | `AddCourseSessionEndpoint`    | Body: `{ title, startDate, endDate }`. Returns 201 + session. |
| `DELETE` | `/api/courses/{courseId}/sessions/{sessionId}` | `RemoveCourseSessionEndpoint` | Returns 204 on success.           |
| `GET`    | `/api/courses/{courseId}/sessions`           | `GetCourseSessionsEndpoint`   | Returns list of SessionDto.       |

All three endpoints load the Course aggregate (including sessions), perform the operation through
the aggregate root, then call `SaveChangesAsync`.

#### Validation (FluentValidation)

Validate the `AddCourseSessionRequest`:

| Field       | Rule                           |
|-------------|--------------------------------|
| `Title`     | Not empty, max 200 chars       |
| `StartDate` | Not empty                      |
| `EndDate`   | Not empty, ≥ StartDate         |

---

### Tests (`tests/MyApp.IntegrationTests/Endpoints/Course/`)

| # | Test                                                         |
|---|--------------------------------------------------------------|
| 1 | `AddSession_ReturnsCreated` — happy path                     |
| 2 | `AddSession_DuplicateTitle_ReturnsConflict` — aggregate rule |
| 3 | `AddSession_InvalidDates_ReturnsBadRequest` — validation     |
| 4 | `AddSession_CourseNotFound_ReturnsNotFound`                   |
| 5 | `RemoveSession_ReturnsNoContent` — happy path                |
| 6 | `RemoveSession_SessionNotFound_ReturnsNotFound`               |
| 7 | `GetSessions_ReturnsList` — includes sessions added earlier  |
| 8 | `GetSessions_EmptyCourse_ReturnsEmptyList`                   |

---

## Task List

| #  | Task                                                         | Status      |
|----|--------------------------------------------------------------|-------------|
| 1  | Create `SessionId` value type in `Domain/Courses/`           | done        |
| 2  | Create `Session` entity in `Domain/Courses/`                 | done        |
| 3  | Add `AddSession` / `RemoveSession` to `Course`               | done        |
| 4  | Update `CourseConfiguration` with `OwnsMany` mapping         | done        |
| 5  | Add EF migration `AddCourseSessions`                         | done        |
| 6  | Add `SessionDto` and query method to `ICourseQueries`        | done        |
| 7  | Implement query in `DbContextCourseQueries`                  | done        |
| 8  | Create `AddCourseSessionEndpoint` + validator                | done        |
| 9  | Create `RemoveCourseSessionEndpoint`                         | done        |
| 10 | Create `GetCourseSessionsEndpoint`                           | done        |
| 11 | Wire new endpoints in `Program.cs`                           | done        |
| 12 | Add integration tests for add / remove / list sessions       | done        |
| 13 | Verify all existing tests still pass                         | done        |
