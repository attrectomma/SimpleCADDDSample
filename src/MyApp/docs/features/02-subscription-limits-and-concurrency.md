# Feature 2 — Subscription Limits, Service Layer & Optimistic Concurrency

## Goal

- An `ApprovedStudent` can subscribe to **at most 3 courses**.
- A `Course` can have **at most 3 students**.
- The same student cannot subscribe to the same course twice.
- These invariants hold under concurrent requests via **optimistic locking with `xmin`**.

## Current State

- `Student.Subscribe(Course)` is a simple idempotent add; no limit check.
- `Course` has no back-reference to students.
- No concurrency token configured.
- The subscription endpoint directly loads aggregates via `IUnitOfWork` and calls domain methods.

## Design

### Domain Changes

#### `ApprovedStudent`

```csharp
public void Subscribe(Course course)
{
    if (_courses.Count >= 3)
        throw new DomainException("Student cannot subscribe to more than 3 courses.");

    if (_courses.Any(c => c.Id == course.Id))
        throw new DomainException("Student is already subscribed to this course.");

    _courses.Add(course);
}
```

- Change from silent idempotency to explicit exception on duplicate — the service layer needs to distinguish "already subscribed" from "success".

#### `Course`

Add a back-reference to track enrolled students:

```csharp
private List<Student> _students = [];
public IReadOnlyList<Student> Students => _students.AsReadOnly();

// Called by the service layer, not directly by endpoints.
public void EnrollStudent(ApprovedStudent student)
{
    if (_students.Count >= 3)
        throw new DomainException("Course cannot have more than 3 students.");

    if (_students.Any(s => s.Id == student.Id))
        throw new DomainException("Student is already enrolled in this course.");

    _students.Add(student);
}
```

> Note: The many-to-many join table is the same (`StudentCourseSubscriptions`). Adding the navigation on `Course` means EF maps the other side of the existing relationship. Only one side should mutate; the service coordinates.

#### `DomainException`

New exception type in `Domain/`:

```csharp
public sealed class DomainException(string message) : Exception(message);
```

### Service Layer (`Services/`)

#### `IStudentSubscriptionService`

```csharp
public interface IStudentSubscriptionService
{
    Task SubscribeAsync(StudentId studentId, CourseId courseId, CancellationToken ct);
}
```

#### `StudentSubscriptionService`

```csharp
public sealed class StudentSubscriptionService(ApplicationDbContext db) : IStudentSubscriptionService
{
    public async Task SubscribeAsync(StudentId studentId, CourseId courseId, CancellationToken ct)
    {
        var student = await db.ApprovedStudents
            .Include(s => s.Courses)
            .FirstOrDefaultAsync(s => s.Id == studentId, ct)
            ?? throw new NotFoundException("Student not found or not approved.");

        var course = await db.Courses
            .Include(c => c.Students)
            .FirstOrDefaultAsync(c => c.Id == courseId, ct)
            ?? throw new NotFoundException("Course not found.");

        student.Subscribe(course);
        // No need to call course.EnrollStudent — the join table row is added
        // from the student side. The Course.Students count check uses the
        // loaded collection to validate the limit.

        // Alternative: validate course limit here in the service:
        if (course.Students.Count >= 3)
            throw new DomainException("Course cannot have more than 3 students.");

        await db.SaveChangesAsync(ct);
        // DbUpdateConcurrencyException is thrown if xmin changed → retry or fail.
    }
}
```

**Key decision**: Since both aggregates are loaded in the same `DbContext` scope, the `xmin` concurrency token on **both** rows ensures that if another request modifies either aggregate between our load and save, `SaveChangesAsync` throws `DbUpdateConcurrencyException`.

However, the join table is the source of truth for counts, and the `xmin` on `Student` / `Course` rows won't change when only a join-table row is inserted. **We need to ensure the aggregate row itself is touched on subscription.** Options:

1. **Add a `Version` / `SubscriptionCount` column** to both `Students` and `Courses` that increments on each subscription → `xmin` changes.
2. **Use `xmin` as a concurrency token** on both tables and explicitly set a dummy update (e.g., `LastModifiedAt = now`) so `xmin` advances.
3. **Use a `uint xmin` shadow property as the concurrency token** — PostgreSQL updates `xmin` on any row update. We force an update by setting a `LastModified` timestamp or `RowVersion` counter.

**Recommended approach**: Add a `uint xmin` concurrency token (Npgsql's built-in support) on both `Student` and `Course`, and add a `LastModifiedUtc` column that the service always updates to force the row update.

### Persistence Changes

#### Concurrency Token (`xmin`)

In `StudentConfiguration`:
```csharp
builder.Property<uint>("xmin")
    .HasColumnType("xid")
    .IsRowVersion();
```

In `CourseConfiguration`:
```csharp
builder.Property<uint>("xmin")
    .HasColumnType("xid")
    .IsRowVersion();
```

Npgsql handles `xmin` as a system column — configuring it as a concurrency token means EF adds `WHERE xmin = @loadedValue` to UPDATE statements.

#### Force Row Update

Add `LastModifiedUtc` (or a simple version counter) to both `Student` and `Course` domain entities (or as shadow properties). The service sets it before `SaveChangesAsync` so the row is actually updated and `xmin` advances.

**Alternative (simpler):** Since we're using `xmin` (which is a system column that Postgres updates on *any* row modification), we can use `db.Entry(student).Property("ConcurrencyStamp").CurrentValue = Guid.NewGuid()` with a shadow property. But the cleanest Npgsql approach is:

```csharp
builder.UseXminAsConcurrencyToken();
```

Then we force a dummy update on the entity so the row is physically updated:

```csharp
db.Entry(student).State = EntityState.Modified;
db.Entry(course).State = EntityState.Modified;
```

This marks the whole entity as modified and EF sends an UPDATE, which bumps `xmin`.

### Many-to-Many with Navigation on Both Sides

Update `StudentConfiguration`:
```csharp
builder.HasMany(s => s.Courses)
    .WithMany(c => c.Students)
    .UsingEntity(j => j.ToTable("StudentCourseSubscriptions"));
```

Remove the `()` on `WithMany` to make it bidirectional.

### Endpoint Changes

#### `StudentCourseSubscriptionEndpoint`

Replace direct aggregate manipulation with `IStudentSubscriptionService`:

```csharp
app.MapPost("/api/students/{studentId:guid}/courses/{courseId:guid}", async (
    Guid studentId,
    Guid courseId,
    IStudentSubscriptionService service,
    CancellationToken ct) =>
{
    try
    {
        await service.SubscribeAsync(StudentId.From(studentId), CourseId.From(courseId), ct);
        return Results.NoContent();
    }
    catch (NotFoundException)
    {
        return Results.NotFound();
    }
    catch (DomainException ex)
    {
        return Results.Conflict(new { error = ex.Message });
    }
    catch (DbUpdateConcurrencyException)
    {
        return Results.Conflict(new { error = "Concurrent modification detected. Please retry." });
    }
});
```

### DI Registration (`Program.cs`)

```csharp
builder.Services.AddScoped<IStudentSubscriptionService, StudentSubscriptionService>();
```

### EF Migration

- New migration `AddConcurrencyAndSubscriptionLimits`:
  - Configures `xmin` concurrency token on `Students` and `Courses` tables (no DDL needed — `xmin` is a Postgres system column; only the EF model changes).
  - Adds `Course.Students` navigation (no schema change — join table already exists).

### Integration Tests

#### Existing Tests to Update

- Subscription tests must first register *and approve* a student before subscribing.
- Idempotent subscription test changes: duplicate subscription now returns `409 Conflict` instead of `204`.

#### New Tests

1. **`Subscribe_StudentLimit_FourthCourse_Returns409`**
   - Create an approved student and 4 courses.
   - Subscribe to 3 courses (all succeed).
   - Subscribe to 4th course → `409 Conflict`.

2. **`Subscribe_CourseLimit_FourthStudent_Returns409`**
   - Create 4 approved students and 1 course.
   - Subscribe 3 students (all succeed).
   - Subscribe 4th student → `409 Conflict`.

3. **`Subscribe_DuplicateSubscription_Returns409`**
   - Approved student + course.
   - Subscribe once → `204`.
   - Subscribe again → `409 Conflict`.

4. **`Subscribe_RegisteredStudent_NotApproved_Returns404`**
   - Register student (don't approve).
   - Subscribe → `404` (student not found as `ApprovedStudent`).

5. **`Subscribe_ConcurrentRequests_CourseLimit_OnlyThreeSucceed`** ⬅ Key concurrency test
   - Create 1 course with 2 existing subscriptions (2 approved students already subscribed).
   - Create 4 more approved students.
   - Fire 4 concurrent `POST` subscription requests via `Task.WhenAll`.
   - Each request individually would see `course.Students.Count == 2` (< 3) and pass the check.
   - Assert: exactly **1** request returns `204`, the other **3** return `409`.
   - This validates that `xmin` concurrency control prevents the invariant violation.

   ```csharp
   [Fact]
   public async Task Subscribe_ConcurrentRequests_CourseLimit_OnlyOneSucceeds()
   {
       var courseId = await CreateCourseAsync();

       // Pre-fill the course with 2 students.
       var s1 = await CreateAndApproveStudentAsync();
       var s2 = await CreateAndApproveStudentAsync();
       await SubscribeAsync(s1, courseId);
       await SubscribeAsync(s2, courseId);

       // 4 more students try to grab the last spot concurrently.
       var contestants = new List<Guid>();
       for (int i = 0; i < 4; i++)
           contestants.Add(await CreateAndApproveStudentAsync());

       var tasks = contestants.Select(sid =>
           _client.PostAsync($"/api/students/{sid}/courses/{courseId}", null));

       var responses = await Task.WhenAll(tasks);

       var successes = responses.Count(r => r.StatusCode == HttpStatusCode.NoContent);
       var conflicts = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);

       Assert.Equal(1, successes);
       Assert.Equal(3, conflicts);
   }
   ```

6. **`Subscribe_ConcurrentRequests_StudentLimit_OnlyThreeSucceed`**
   - Same pattern but from the student side: 1 student, 2 existing courses, 4 new courses fire concurrently.

## File Change Summary

| File | Action |
|---|---|
| `Domain/DomainException.cs` | Create |
| `Domain/NotFoundException.cs` | Create |
| `Domain/ApprovedStudent.cs` | Add limit check + exception in `Subscribe` |
| `Domain/Course.cs` | Add `_students` collection + `Students` navigation |
| `Data/StudentConfiguration.cs` | Add `UseXminAsConcurrencyToken()` |
| `Data/CourseConfiguration.cs` | Add `UseXminAsConcurrencyToken()`, bidirectional nav |
| `Services/IStudentSubscriptionService.cs` | Create |
| `Services/StudentSubscriptionService.cs` | Create |
| `Endpoints/StudentCourseSubscriptionEndpoint.cs` | Inject service, handle exceptions |
| `Program.cs` | Register `IStudentSubscriptionService` |
| `Migrations/` | New migration |
| `tests/.../ApiIntegrationTests.cs` | Update + add concurrency tests |

## Concurrency Strategy Summary

```
 Request A                          Request B
 ─────────                          ─────────
 BEGIN                              BEGIN
 SELECT student WHERE xmin=100      SELECT student WHERE xmin=100
 SELECT course  WHERE xmin=200      SELECT course  WHERE xmin=200
 Check: count < 3 ✓                 Check: count < 3 ✓
 INSERT join row                    INSERT join row
 UPDATE student SET ... WHERE xmin=100 → succeeds, xmin→101
 UPDATE course  SET ... WHERE xmin=200 → succeeds, xmin→201
 COMMIT ✓                          UPDATE student SET ... WHERE xmin=100 → FAIL (xmin is now 101)
                                    DbUpdateConcurrencyException → 409
```

## Risks & Mitigations

| Risk | Mitigation |
|---|---|
| `xmin` only advances on row UPDATE; join-table INSERTs don't touch aggregate rows | Force aggregate row update by marking entity as modified or updating a timestamp |
| Under extreme contention all retries fail | No automatic retry in v1 — return 409 and let the client retry. Can add Polly retry later. |
| TPH discriminator from Feature 1 complicates this feature | Implement Feature 1 first; Feature 2 builds on it |
