# Feature 1 — Student Registration & Approval (Type-System Approach)

## Goal

Replace the single `Student` entity with two distinct types — `RegisteredStudent` and `ApprovedStudent` — so the compiler enforces which operations are available at each lifecycle stage. No enum, no status column; the type *is* the state.

## Current State

- `Student` is a single sealed record with `Create()` and `Subscribe(Course)`.
- EF maps it to a `Students` table.
- `CreateStudentEndpoint` calls `Student.Create()`.
- `StudentCourseSubscriptionEndpoint` calls `student.Subscribe(course)`.

## Design

### Domain (`Domain/`)

1. **Keep a single `StudentId`** — the identity stays the same across both stages.

2. **`RegisteredStudent`** (new sealed record)
   - Factory: `static RegisteredStudent Register()` — assigns a new `StudentId`.
   - Exposes: `ApprovedStudent Approve()` — returns an `ApprovedStudent` carrying the same `Id`.
   - No `Subscribe` method; compile-time guarantee.

3. **`ApprovedStudent`** (new sealed record)
   - Has `StudentId Id` and the `_courses` collection.
   - `void Subscribe(Course course)` — same logic as today's `Student.Subscribe`.
   - No `Approve` method; compile-time guarantee.

4. **Delete `Student.cs`** after migration.

### Persistence (`Data/`)

Use **TPH (Table-Per-Hierarchy)** with a discriminator column so both types live in the `Students` table.

1. **`StudentConfiguration`** — configure TPH discriminator:
   ```
   builder.HasDiscriminator<string>("StudentType")
       .HasValue<RegisteredStudent>("Registered")
       .HasValue<ApprovedStudent>("Approved");
   ```
2. **`ApplicationDbContext`** — replace `DbSet<Student>` with:
   ```
   DbSet<RegisteredStudent> RegisteredStudents => Set<RegisteredStudent>();
   DbSet<ApprovedStudent> ApprovedStudents => Set<ApprovedStudent>();
   ```
3. Implement `IRepository<RegisteredStudent, StudentId>` and `IRepository<ApprovedStudent, StudentId>` in the corresponding partial files.
4. **Approval persistence**: `Approve()` returns an `ApprovedStudent` in the domain, but EF tracks it as the *same row*. Change the discriminator value:
   - Remove the `RegisteredStudent` from the context, add the `ApprovedStudent` with the same PK. EF will update the discriminator. Alternatively, use `Entry(entity).Property("StudentType").CurrentValue = "Approved"` and copy the tracked entity.
   - The cleanest approach: execute in a single `SaveChangesAsync` call — delete the `RegisteredStudent` entry, add the `ApprovedStudent` entry. EF will turn this into an `UPDATE ... SET StudentType = 'Approved'` because the PK stays the same.

### EF Migration

- Add migration `AddStudentTypeDiscriminator`:
  - Adds `StudentType` column (`text NOT NULL DEFAULT 'Registered'`).
  - Backfills existing rows to `'Registered'` (or `'Approved'` depending on desired behaviour for legacy data).

### Endpoints (`Endpoints/`)

1. **Rename `CreateStudentEndpoint` → `RegisterStudentEndpoint`**
   - Route stays `POST /api/students`.
   - Calls `RegisteredStudent.Register()`.
   - Returns `201 Created`.

2. **New `ApproveStudentEndpoint`**
   - Route: `POST /api/students/{id}/approve`.
   - Loads `RegisteredStudent` by ID (returns 404 if not found, 409 Conflict if already approved).
   - Calls `student.Approve()`, persists transition, returns `200 OK`.

### Queries (`Data/Queries/`)

- `IStudentQueries.StudentDto` gains a `string Status` field (`"Registered"` / `"Approved"`).
- `DbContextStudentQueries` projects `StudentType` discriminator into the DTO.
- Alternatively query both `DbSet`s and union.

### Integration Tests

- `PostStudent_Returns201WithId` → rename to `RegisterStudent_Returns201WithId`.
- New test: `ApproveStudent_AfterRegister_Returns200`.
- New test: `ApproveStudent_UnknownId_Returns404`.
- New test: `ApproveStudent_AlreadyApproved_Returns409`.
- Subscription tests now require an approval step before subscribing.
- New test: `SubscribeRegisteredStudent_Returns422` (or 400) — must reject non-approved students.

## File Change Summary

| File | Action |
|---|---|
| `Domain/Student.cs` | Delete |
| `Domain/RegisteredStudent.cs` | Create |
| `Domain/ApprovedStudent.cs` | Create |
| `Data/StudentConfiguration.cs` | Rewrite (TPH discriminator) |
| `Data/ApplicationDbContext.cs` | Replace `DbSet<Student>` with two DbSets; update `IRepository` implementations |
| `Data/ApplicationDbContextStudent.cs` | Rewrite for new repo interfaces |
| `Data/IStudentQueries.cs` | Add `Status` to DTO |
| `Data/Queries/DbContextStudentQueries.cs` | Update projection |
| `Endpoints/CreateStudentEndpoint.cs` | Rename file + class → `RegisterStudentEndpoint`, call `Register()` |
| `Endpoints/ApproveStudentEndpoint.cs` | Create |
| `Endpoints/StudentCourseSubscriptionEndpoint.cs` | Load `ApprovedStudent` instead of `Student` |
| `Program.cs` | Wire new endpoint, update DI registrations |
| `Migrations/` | New migration |
| `tests/.../ApiIntegrationTests.cs` | Update + add tests |

## Open Questions

- Should legacy rows default to `Registered` or `Approved`? Recommend `Approved` so existing data isn't locked out.
- Should the `Approve` endpoint return the full student DTO or just `200 OK`?
