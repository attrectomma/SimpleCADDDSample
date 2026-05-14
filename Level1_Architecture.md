# Scaffold Prompt: Minimal Clean Architecture + DDD (Single Project)

Use this prompt in a new session to scaffold the same architecture style used in this repository.

---

## Architecture Overview

```
Single .NET project
│
├── Domain/           ← pure business logic, zero infrastructure deps
│   ├── TodoItemId.cs
│   └── TodoItem.cs
│
├── Data/             ← EF Core infrastructure, depends on Domain
│   ├── IRepository.cs
│   ├── IUnitOfWork.cs
│   ├── ITodoItemQueries.cs
│   ├── TodoItemConfiguration.cs
│   ├── ApplicationDbContext.cs          ← partial (core)
│   ├── ApplicationDbContextTodoItem.cs  ← partial (TodoItem repository impl)
│   └── Queries/
│       └── DbContextTodoItemQueries.cs
│
├── Endpoints/        ← thin orchestration, depends on Data abstractions
│   ├── CreateTodoEndpoint.cs
│   └── GetTodoByIdEndpoint.cs
│
└── Program.cs        ← DI wiring and app bootstrap
```

### Dependency rules (enforced by convention, not project separation)

| Layer     | May depend on      | Must NOT depend on          |
|-----------|--------------------|-----------------------------|
| Domain    | nothing            | Data, Endpoints, EF Core    |
| Data      | Domain             | Endpoints                   |
| Endpoints | Data abstractions  | EF Core types directly      |

### Pattern mapping

| Classic pattern     | This codebase's equivalent                              |
|---------------------|--------------------------------------------------------|
| Repository          | `DbSet<T>` — EF Core IS the repository                |
| Unit of Work        | `ApplicationDbContext` — EF Core IS the unit of work  |
| Specification       | LINQ-to-Entities inline in query classes               |
| Service layer       | Not present — endpoints orchestrate directly           |

---

## Prompt

Scaffold a simple ASP.NET Core Web API with EF Core using SQL Server.

Follow these architecture rules:

- Keep it in a single project (no multi-project boilerplate).
- Follow Clean Architecture dependency direction by folder boundaries:
  - Domain has no infrastructure dependencies.
  - Data depends on Domain.
  - Endpoints are thin and orchestrate use cases.
- Use DDD tactical patterns with minimal abstractions:
  - Strongly typed IDs (record struct).
  - Aggregates default to sealed record with private setters.
  - Aggregate creation through static factory methods.
  - DbSet is treated as repository.
  - ApplicationDbContext is treated as unit of work.
  - LINQ-to-Entities queries are treated as specification style on query side.
- Keep abstractions opinionated and intentionally small.

---

## File-by-File Implementation

### `Domain/TodoItemId.cs`

Strongly typed ID prevents primitive obsession. The `readonly record struct` gives value equality,
immutability, and zero heap allocation. `New()` and `From()` are the only factory methods needed —
never accept a raw `Guid` in domain or application code.

```csharp
namespace MyApp.Domain;

public readonly record struct TodoItemId(Guid Value)
{
    public static TodoItemId New() => new(Guid.NewGuid());

    public static TodoItemId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
```

---

### `Domain/TodoItem.cs`

Aggregate root as a `sealed record`. Private setters enforce that state changes go through the
domain model. The private parameterless constructor exists only for EF Core's materialiser.
`Create` is the single authoritative factory — it owns all invariant checks.

No `Update` method is needed because EF Core change-tracking handles mutations after load;
the domain just exposes the properties.

```csharp
namespace MyApp.Domain;

public sealed record TodoItem
{
    public TodoItemId Id { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public DateTime CreatedAtUtc { get; private set; }

    // Required by EF Core materialiser. Private so nothing outside EF can call it.
    private TodoItem() { }

    public static TodoItem Create(string title)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            throw new ArgumentException("Title must not be empty.", nameof(title));

        return new()
        {
            Id = TodoItemId.New(),
            Title = trimmed,
            CreatedAtUtc = DateTime.UtcNow
        };
    }
}
```

---

### `Data/IRepository.cs`

Intentionally minimal. No `Update` — EF change-tracking makes it redundant. `DeleteAsync` is a
default interface method so partial implementations (one per aggregate partial file) don't need
to repeat the load-then-delete dance.

```csharp
namespace MyApp.Data;

public interface IRepository<TAggregate, TKey>
{
    Task<TAggregate?> TryFindAsync(TKey id, CancellationToken cancellationToken = default);

    void Add(TAggregate aggregate);

    // No Update: EF change-tracking handles mutations after TryFindAsync.

    void Delete(TAggregate aggregate);

    // Default implementation so individual aggregate partial files don't need to repeat it.
    public async Task DeleteAsync(TKey id, CancellationToken cancellationToken = default)
    {
        var aggregate = await TryFindAsync(id, cancellationToken)
            ?? throw new ArgumentException("Key not found", nameof(id));
        Delete(aggregate);
    }
}
```

---

### `Data/IUnitOfWork.cs`

`GetRepository<TAggregate, TKey>` is the access point for the write side. The implementation
(ApplicationDbContext) uses a type-check cast so each partial file just needs to implement the
matching `IRepository<,>` interface — no registry or dictionary required.

No `Rollback` — DbContext manages short-lived transactions internally. The IoC container
disposes the scope, which rolls back any uncommitted changes automatically.

```csharp
namespace MyApp.Data;

public interface IUnitOfWork
{
    IRepository<TAggregate, TKey> GetRepository<TAggregate, TKey>() where TAggregate : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    // No Rollback: DbContext uses optimistic concurrency and short-lived transactions.
    // The DI scope lifetime handles cleanup automatically.
}
```

---

### `Data/ITodoItemQueries.cs`

Read-side interface. The nested `TodoItemDto` record is declared here so the interface, DTO shape,
and query contract are co-located. Query implementations project directly to this DTO via LINQ —
no domain objects are loaded on the read path.

```csharp
using MyApp.Domain;

namespace MyApp.Data;

public interface ITodoItemQueries
{
    // DTO lives next to the query interface that owns it.
    public record TodoItemDto(Guid Id, string Title, DateTime CreatedAtUtc);

    Task<TodoItemDto?> GetByIdAsync(TodoItemId id, CancellationToken cancellationToken = default);
}
```

---

### `Data/TodoItemConfiguration.cs`

Explicit EF mapping for strongly typed IDs via `HasConversion`. `ValueGeneratedNever` is required
because EF must not try to generate the PK — the domain assigns it in `Create()`.

```csharp
using MyApp.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MyApp.Data;

public sealed class TodoItemConfiguration : IEntityTypeConfiguration<TodoItem>
{
    public void Configure(EntityTypeBuilder<TodoItem> builder)
    {
        builder.ToTable("TodoItems");

        builder.HasKey(x => x.Id);

        // Strongly typed ID <-> database column conversion.
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, value => TodoItemId.From(value))
            .HasColumnType("uniqueidentifier")
            .ValueGeneratedNever(); // The domain assigns the ID, not the database.

        builder.Property(x => x.Title)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(x => x.CreatedAtUtc)
            .IsRequired();
    }
}
```

---

### `Data/ApplicationDbContext.cs`  *(partial — core file)*

The context is a `partial class` so each aggregate gets its own file for `IRepository<,>`
implementation. The core file owns `DbSet`, `GetRepository`, and `OnModelCreating`.

`GetRepository` uses a runtime type-check cast. It is O(1), allocation-free, and self-documenting:
if you forget to add a partial file for a new aggregate, you get a clear `NotSupportedException`
at startup rather than a null reference at runtime.

```csharp
using MyApp.Domain;
using Microsoft.EntityFrameworkCore;

namespace MyApp.Data;

public partial class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options),
      IUnitOfWork,
      IRepository<TodoItem, TodoItemId>   // ← add one per aggregate
{
    public DbSet<TodoItem> TodoItems => Set<TodoItem>();

    public IRepository<TAggregate, TKey> GetRepository<TAggregate, TKey>() where TAggregate : class
    {
        if (this is IRepository<TAggregate, TKey> repository)
            return repository;

        throw new NotSupportedException(
            $"No repository registered for aggregate '{typeof(TAggregate).Name}' " +
            $"with key '{typeof(TKey).Name}'.");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new TodoItemConfiguration());
        // Add more ApplyConfiguration calls here as new aggregates are added.
    }
}
```

---

### `Data/ApplicationDbContextTodoItem.cs`  *(partial — TodoItem repository implementation)*

One partial file per aggregate. Explicit interface implementation keeps these methods off the
public `ApplicationDbContext` surface — callers must go through `IUnitOfWork.GetRepository<,>`.

```csharp
using MyApp.Domain;
using Microsoft.EntityFrameworkCore;

namespace MyApp.Data;

public partial class ApplicationDbContext
{
    Task<TodoItem?> IRepository<TodoItem, TodoItemId>.TryFindAsync(
        TodoItemId id, CancellationToken cancellationToken)
        => TodoItems.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    void IRepository<TodoItem, TodoItemId>.Add(TodoItem aggregate)
        => TodoItems.Add(aggregate);

    void IRepository<TodoItem, TodoItemId>.Delete(TodoItem aggregate)
        => TodoItems.Remove(aggregate);
}
```

---

### `Data/Queries/DbContextTodoItemQueries.cs`

Read-side implementation. Uses `AsNoTracking()` because no change-tracking is needed on the
read path. Projects directly to `TodoItemDto` in SQL via `Select` — the full entity is never
materialised in memory.

This is the "LINQ-to-Entities as specification" pattern: the `Where` clause encodes the filter
inline, no separate Specification class required.

```csharp
using MyApp.Domain;
using Microsoft.EntityFrameworkCore;

namespace MyApp.Data.Queries;

public sealed class DbContextTodoItemQueries(ApplicationDbContext dbContext) : ITodoItemQueries
{
    public async Task<ITodoItemQueries.TodoItemDto?> GetByIdAsync(
        TodoItemId id, CancellationToken cancellationToken = default)
    {
        return await dbContext.TodoItems
            .Where(t => t.Id == id)                             // ← filter (specification)
            .Select(t => new ITodoItemQueries.TodoItemDto(      // ← project in SQL, not in memory
                t.Id.Value,
                t.Title,
                t.CreatedAtUtc))
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
    }
}
```

---

### `Endpoints/CreateTodoEndpoint.cs`

Write-side endpoint. Thin orchestration: validate input, call domain factory, persist via
`IUnitOfWork`. Returns `201 Created` with a response body that mirrors the saved state.

The endpoint record types (`CreateTodoRequest`, `TodoResponse`) are nested inside the static
class to keep the contract co-located with the handler.

```csharp
using MyApp.Data;
using MyApp.Domain;

namespace MyApp.Endpoints;

public static class CreateTodoEndpoint
{
    public static IEndpointRouteBuilder MapCreateTodoEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/todos", async (
            CreateTodoRequest request,
            IUnitOfWork unitOfWork,
            CancellationToken cancellationToken) =>
        {
            // Domain factory owns invariant checks (empty title, etc.).
            var todo = TodoItem.Create(request.Title);

            var repository = unitOfWork.GetRepository<TodoItem, TodoItemId>();
            repository.Add(todo);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Results.Created(
                $"/api/todos/{todo.Id.Value}",
                new TodoResponse(todo.Id.Value, todo.Title, todo.CreatedAtUtc));
        })
        .WithName("CreateTodo");

        return app;
    }

    public sealed record CreateTodoRequest(string Title);

    public sealed record TodoResponse(Guid Id, string Title, DateTime CreatedAtUtc);
}
```

---

### `Endpoints/GetTodoByIdEndpoint.cs`

Read-side endpoint. Accepts a raw `Guid` from the route (HTTP boundary), converts to `TodoItemId`
immediately, then delegates to the query interface. Never touches `IUnitOfWork` or a repository —
the read path is fully decoupled from the write path.

```csharp
using MyApp.Data;
using MyApp.Domain;

namespace MyApp.Endpoints;

public static class GetTodoByIdEndpoint
{
    public static IEndpointRouteBuilder MapGetTodoByIdEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/todos/{id:guid}", async (
            Guid id,
            ITodoItemQueries queries,
            CancellationToken cancellationToken) =>
        {
            // Convert raw Guid from route to strongly typed ID at the boundary.
            var todoId = TodoItemId.From(id);

            var todo = await queries.GetByIdAsync(todoId, cancellationToken);

            return todo is null ? Results.NotFound() : Results.Ok(todo);
        })
        .WithName("GetTodoById");

        return app;
    }
}
```

---

### `Program.cs`

`ApplicationDbContext` is registered once as its concrete type. `IUnitOfWork` resolves the
already-scoped context instance rather than creating a second one — this is critical so that
`Add` / `SaveChangesAsync` share the same `DbContext` within a request.

```csharp
using MyApp.Data;
using MyApp.Data.Queries;
using MyApp.Endpoints;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// IUnitOfWork resolves the already-scoped ApplicationDbContext.
// Do NOT use AddScoped<IUnitOfWork, ApplicationDbContext>() — that creates a second instance.
builder.Services.AddScoped<IUnitOfWork>(sp =>
    sp.GetRequiredService<ApplicationDbContext>());

builder.Services.AddScoped<ITodoItemQueries, DbContextTodoItemQueries>();

var app = builder.Build();

app.UseHttpsRedirection();

app.MapCreateTodoEndpoint();
app.MapGetTodoByIdEndpoint();

app.Run();
```

---

### `appsettings.json`

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=MyAppDb;Trusted_Connection=True;"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

---

## Constraints

- Do not introduce extra repository/service/specification abstractions beyond the above.
- Keep code concise and practical.
- Prefer immutable domain modeling defaults.
- Use explicit EF mapping for strongly typed IDs.
- No `Update` method on `IRepository` — EF change-tracking makes it redundant.
- No `Rollback` on `IUnitOfWork` — scope lifetime and EF optimistic concurrency handle it.
- No separate `IRepository` and `IUnitOfWork` implementations — `ApplicationDbContext` IS both.

---

## Adding a Second Aggregate (checklist)

When adding, e.g., `OrderItem` with `OrderItemId`:

1. `Domain/OrderItemId.cs` — `readonly record struct` wrapping `Guid`.
2. `Domain/OrderItem.cs` — `sealed record` with `static Create(...)`.
3. `Data/OrderItemConfiguration.cs` — `IEntityTypeConfiguration<OrderItem>` with `HasConversion`.
4. `Data/ApplicationDbContextOrderItem.cs` — partial implementing `IRepository<OrderItem, OrderItemId>`.
5. `Data/ApplicationDbContext.cs` — add `: IRepository<OrderItem, OrderItemId>` to the class declaration and `ApplyConfiguration(new OrderItemConfiguration())` in `OnModelCreating`.
6. `Data/IOrderItemQueries.cs` + `Data/Queries/DbContextOrderItemQueries.cs` — read side.
7. New endpoint files in `Endpoints/`.
8. Wire `IOrderItemQueries` in `Program.cs`.

---

## Expected Outcome

- A running Web API with one write endpoint (`POST /api/todos`) and one query endpoint (`GET /api/todos/{id}`).
- Clean folder-level dependency boundaries enforced by convention.
- Minimal but expressive DDD structure with low boilerplate.
- EF Core is the only infrastructure dependency — no Mediator, no extra libraries.
