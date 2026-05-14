# Feature 6 — List Endpoints with Paging

List endpoints for both Students and Courses. No filtering yet — just offset-based paging.

---

## Task Tracking

| #  | Task                                                        | Status      |
|----|-------------------------------------------------------------|-------------|
| 1  | Add `CourseListItemDto` + `ListAsync` to `ICourseQueries`   | done        |
| 2  | Implement `ListAsync` in `DbContextCourseQueries`           | done        |
| 3  | Add `ListCoursesEndpoint.cs`                                | done        |
| 4  | Add `StudentListItemDto` + `ListAsync` to `IStudentQueries` | done        |
| 5  | Implement `ListAsync` in `DbContextStudentQueries`          | done        |
| 6  | Add `ListStudentsEndpoint.cs`                               | done        |
| 7  | Wire both endpoints in `Program.cs`                         | done        |
| 8  | Add integration tests for list courses                      | done        |
| 9  | Add integration tests for list students                     | done        |
| 10 | Verify all tests pass                                       | done        |

---

## New Files

| File | Purpose |
|------|---------|
| `Endpoints/Courses/ListCoursesEndpoint.cs` | `GET /api/courses?page=1&pageSize=10` |
| `Endpoints/Students/ListStudentsEndpoint.cs` | `GET /api/students?page=1&pageSize=10` |

## Changes to Existing Files

| File | Change |
|------|--------|
| `Data/Courses/ICourseQueries.cs` | Add `CourseListItemDto` + `ListAsync(page, pageSize)` |
| `Data/Courses/DbContextCourseQueries.cs` | Implement `ListAsync` with `Skip`/`Take` |
| `Data/Students/IStudentQueries.cs` | Add `StudentListItemDto` + `ListAsync(page, pageSize)` |
| `Data/Students/DbContextStudentQueries.cs` | Implement `ListAsync` with `Skip`/`Take` |
| `Program.cs` | Wire `MapListCoursesEndpoint()` and `MapListStudentsEndpoint()` |

## Test Files

| File |
|------|
| `tests/MyApp.IntegrationTests/Endpoints/Course/ListCoursesEndpointTests.cs` |
| `tests/MyApp.IntegrationTests/Endpoints/Student/ListStudentsEndpointTests.cs` |

---

## Design

### Paging Model

- Offset-based: `page` (1-indexed) + `pageSize` query parameters.
- Defaults: `page = 1`, `pageSize = 10`.
- Clamp `pageSize` to a max (e.g. 50) in the endpoint — no validator needed.

### Response Shape

```json
{
  "items": [ ... ],
  "page": 1,
  "pageSize": 10,
  "totalCount": 42
}
```

### DTOs (dedicated, not reusing existing)

- `CourseListItemDto(Guid Id, string Title, int MaxCapacity)` — lightweight, no description.
- `StudentListItemDto(Guid Id, string Status, string City, string Country)` — summary-level, no full address.

DTOs live as nested records inside their query interface, following existing convention.

### Query Interface

New method signature (on both interfaces):

```csharp
Task<(IReadOnlyList<T> Items, int TotalCount)> ListAsync(int page, int pageSize, CancellationToken cancellationToken);
```

### Implementation Notes

- `OrderBy(x => x.Id)` for deterministic paging.
- `AsNoTracking()` + `Select` projection to DTO.
- Two queries per call: one for items (Skip/Take), one for `CountAsync`.
- Endpoint is a static class with a `Map*Endpoint` extension method.
- Route: `GET /api/{resource}` (collection).
