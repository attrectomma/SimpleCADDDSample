# Scaffold Prompt: Minimal Clean Architecture + DDD (Single Project)

Use this prompt in a new session to scaffold the same architecture style used in this repository.
This is a **technical blueprint** — the placeholder entity (`Item`) carries no domain significance.
Replace it with your actual aggregates.

---

## Architecture Overview

```
Single .NET project
│
├── Domain/
│   ├── Items/                               ← plural folder avoids type/namespace collision
│   │   ├── ItemId.cs
│   │   ├── Title.cs                         ← value object (even for simple strings)
│   │   └── Item.cs
│   ├── DomainException.cs
│   └── NotFoundException.cs
│
├── Data/
│   ├── IRepository.cs
│   ├── IUnitOfWork.cs
│   ├── ApplicationDbContext.cs              ← partial (core + concurrency logic)
│   └── Item/
│       ├── IItemQueries.cs
│       ├── ItemConfiguration.cs
│       ├── ApplicationDbContextItem.cs      ← partial (Item repository impl)
│       └── DbContextItemQueries.cs
│
├── Services/
│   └── (introduced only for cross-aggregate or complex logic)
│
├── Infrastructure/
│   ├── GlobalExceptionHandler.cs
│   └── Log.cs
│
├── Endpoints/
│   ├── Items/
│   │   ├── CreateItemEndpoint.cs
│   │   └── GetItemByIdEndpoint.cs
│   └── (one subfolder per logical feature group)
│
├── Program.cs
│
└── tests/
    └── MyApp.IntegrationTests/
        ├── IntegrationTestWebAppFactory.cs
        ├── IntegrationTestBase.cs
        ├── Endpoints/
        │   └── Items/
        │       └── ItemEndpointTests.cs
        └── Workflows/
            └── ItemWorkflowTests.cs          ← journey/scenario tests
```

### Why plural Domain folders?

Domain folders use plural names (`Items/`, `Students/`, `Courses/`) so that the namespace
(`MyApp.Domain.Items`) does not collide with the type name (`Item`). In C#, a namespace
segment with the same name as a type in that namespace causes CS0118 errors. Plural folders
eliminate this ambiguity cleanly.

### Dependency rules (enforced by convention, not project separation)

| Layer     | May depend on      | Must NOT depend on          |
|-----------|--------------------|-----------------------------|
| Domain    | nothing            | Data, Endpoints, EF Core    |
| Data      | Domain             | Endpoints, Services         |
| Services  | Data abstractions, Domain | Endpoints            |
| Endpoints | Data abstractions, Services | EF Core types directly |

### Pattern mapping

| Classic pattern     | This codebase's equivalent                              |
|---------------------|--------------------------------------------------------|
| Repository          | `DbSet<T>` — EF Core IS the repository                |
| Unit of Work        | `ApplicationDbContext` — EF Core IS the unit of work  |
| Specification       | LINQ-to-Entities inline in query classes               |
| Service layer       | Introduced only for cross-aggregate orchestration      |
| Transaction script  | Simple single-aggregate mutations directly in endpoint |

### When to use a Service vs. Transaction Script in the Endpoint

| Scenario                                          | Approach                |
|---------------------------------------------------|------------------------|
| Simple CRUD on one aggregate, no complex rules    | Endpoint orchestrates directly (transaction script) |
| Cross-aggregate coordination (e.g., subscribe student to course) | Dedicated service class |
| Complex business logic spanning multiple steps    | Dedicated service class |

---

## Concurrency & Consistency (Opt-in)

Optimistic concurrency is **opt-in** — only introduce it when the PRD or business requirements
explicitly state rules about concurrent access (e.g., "two users must not borrow the last copy
simultaneously"). Most simple CRUD apps do not need it.

When required, the architecture uses PostgreSQL's `xmin` system column as a row version.
See **Appendix: Concurrency** at the end of this document for full implementation details
(configuration, `SaveChangesAsync` override, and `Version` shadow property).

The `GlobalExceptionHandler` already maps `DbUpdateConcurrencyException` to `409 Conflict`,
so endpoints need no special handling.

---

## Prompt

Scaffold a simple ASP.NET Core Web API with EF Core using PostgreSQL.

Follow these architecture rules:

- Keep it in a single project (no multi-project boilerplate).
- Follow Clean Architecture dependency direction by folder boundaries:
  - Domain has no infrastructure dependencies.
  - Data depends on Domain.
  - Endpoints are thin and orchestrate use cases.
- Use DDD tactical patterns with minimal abstractions:
  - Strongly typed IDs (record struct).
  - Value objects for ALL domain properties — never use bare primitives (`string`,
    `int`, `decimal`) as aggregate properties or factory/method parameters when two
    or more parameters share the same CLR type. Even when no complex validation
    exists yet, the value type prevents accidental argument transposition at compile
    time. A `readonly record struct` with a `From(...)` factory is the default shape.
    Exception: a bare primitive is acceptable when a factory or method has only ONE
    parameter of that CLR type (e.g., `Create(string name)`) — there is nothing to
    confuse it with. Introduce a value type the moment a second parameter of the
    same type is added.
  - Entities (aggregates + child entities) are `sealed class` with private setters (reference equality; EF Core change tracker depends on this).
  - Value objects and IDs remain `readonly record struct` (value equality is correct for these).
  - DTOs / requests / responses are `record` (immutable data carriers).
  - Aggregate creation through static factory methods.
  - DbSet is treated as repository.
  - ApplicationDbContext is treated as unit of work.
  - LINQ-to-Entities queries are treated as specification style on query side.
- Simple single-aggregate mutations follow the transaction script pattern directly
  in the endpoint — no service class for trivial orchestration.
- Introduce a service class only when business logic spans multiple aggregates or
  involves complex invariant enforcement beyond a single aggregate boundary.
- Optimistic concurrency via `xmin` is opt-in — see Appendix: Concurrency.
- Keep abstractions opinionated and intentionally small.

---

## File-by-File Implementation

### `Domain/Items/ItemId.cs`

Strongly typed ID prevents primitive obsession. The `readonly record struct` gives value equality,
immutability, and zero heap allocation.

```csharp
namespace MyApp.Domain.Items;

public readonly record struct ItemId(Guid Value)
{
    public static ItemId New() => new(Guid.NewGuid());

    public static ItemId From(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}
```

---

### `Domain/Items/Title.cs`

Value object wrapping a string property. Even without complex invariants, the distinct type
prevents callers from accidentally passing an author where a title is expected — a compile-time
guarantee that no amount of runtime validation can replicate.

```csharp
namespace MyApp.Domain.Items;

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

---

### `Domain/Items/Item.cs`

Aggregate root as a `sealed class`. Private setters enforce that state changes go through the
domain model. The private parameterless constructor exists only for EF Core's materialiser.
`Create` is the single authoritative factory — it owns all invariant checks.

Entities use `sealed class` (not `record`) because EF Core's change tracker relies on reference
equality. Two entities are the same if their ID matches — value equality from records would
cause subtle tracking bugs.

Note: the factory accepts `Title` (value object), not `string`. This makes argument
transposition a compile-time error.

```csharp
namespace MyApp.Domain.Items;

public sealed class Item
{
    public ItemId Id { get; private set; }

    public Title Title { get; private set; }

    // Required by EF Core materialiser. Private so nothing outside EF can call it.
    private Item() { }

    public static Item Create(Title title)
    {
        return new()
        {
            Id = ItemId.New(),
            Title = title
        };
    }
}
```

---

### `Domain/DomainException.cs`

Single domain exception type. The global exception handler maps it to `409 Conflict`.

```csharp
namespace MyApp.Domain;

public sealed class DomainException(string message) : Exception(message);
```

---

### `Domain/NotFoundException.cs`

Thrown when an aggregate is not found. The global exception handler maps it to `404 Not Found`.

```csharp
namespace MyApp.Domain;

public sealed class NotFoundException(string message) : Exception(message);
```

---

### `Data/IRepository.cs`

Intentionally minimal. No `Update` — EF change-tracking makes it redundant. `DeleteAsync` is a
default interface method so partial implementations don't need to repeat the load-then-delete dance.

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
uses a type-check cast so each partial file just needs to implement the matching `IRepository<,>`
interface — no registry or dictionary required.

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

### `Data/Item/IItemQueries.cs`

Read-side interface. The nested DTO record is declared here so the interface, DTO shape,
and query contract are co-located. List endpoints use a **separate, lightweight DTO** —
do not reuse the detail DTO.

```csharp
using MyApp.Domain.Items;

namespace MyApp.Data;

public interface IItemQueries
{
    // DTO lives next to the query interface that owns it.
    public record ItemDto(Guid Id, string Title);

    // Separate list DTO — lightweight, excludes fields not needed in a list view.
    public record ItemListDto(Guid Id, string Title);

    Task<ItemDto?> GetByIdAsync(ItemId id, CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<ItemListDto> Items, int TotalCount)> ListAsync(
        int page, int pageSize, CancellationToken cancellationToken = default);
}
```

---

### `Data/Item/ItemConfiguration.cs`

Explicit EF mapping for strongly typed IDs via `HasConversion`. `ValueGeneratedNever` is required
because the domain assigns the PK.

```csharp
using MyApp.Domain.Items;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MyApp.Data;

public sealed class ItemConfiguration : IEntityTypeConfiguration<Item>
{
    public void Configure(EntityTypeBuilder<Item> builder)
    {
        builder.ToTable("Items");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, value => ItemId.From(value))
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(x => x.Title)
            .HasConversion(t => t.Value, s => Title.From(s))
            .IsRequired()
            .HasMaxLength(500);
    }
}
```

---

### `Data/ApplicationDbContext.cs` *(partial — core file)*

The context is a `partial class` so each aggregate gets its own file for `IRepository<,>`
implementation.

```csharp
using MyApp.Domain.Items;
using Microsoft.EntityFrameworkCore;

namespace MyApp.Data;

public partial class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options),
      IUnitOfWork,
      IRepository<Item, ItemId>
{
    public DbSet<Item> Items => Set<Item>();

    public IRepository<TAggregate, TKey> GetRepository<TAggregate, TKey>() where TAggregate : class
    {
        if (this is IRepository<TAggregate, TKey> repository)
            return repository;

        throw new NotSupportedException(
            $"No repository registered for aggregate '{typeof(TAggregate).Name}' " +
            $"with key '{typeof(TKey).Name}'.\u0022);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new ItemConfiguration());
    }
}
```

---

### `Data/Item/ApplicationDbContextItem.cs` *(partial — Item repository implementation)*

One partial file per aggregate. Explicit interface implementation keeps these methods off the
public `ApplicationDbContext` surface — callers go through `IUnitOfWork.GetRepository<,>`.

```csharp
using MyApp.Domain.Items;
using Microsoft.EntityFrameworkCore;

namespace MyApp.Data;

public partial class ApplicationDbContext
{
    Task<Item?> IRepository<Item, ItemId>.TryFindAsync(
        ItemId id, CancellationToken cancellationToken)
        => Items.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    void IRepository<Item, ItemId>.Add(Item aggregate)
        => Items.Add(aggregate);

    void IRepository<Item, ItemId>.Delete(Item aggregate)
        => Items.Remove(aggregate);
}
```

---

### `Data/Item/DbContextItemQueries.cs`

Read-side implementation. `AsNoTracking()` because no change-tracking is needed.
Projects directly to DTO in SQL via `Select`.

```csharp
using MyApp.Domain.Items;
using Microsoft.EntityFrameworkCore;

namespace MyApp.Data;

public sealed class DbContextItemQueries(ApplicationDbContext dbContext) : IItemQueries
{
    public async Task<IItemQueries.ItemDto?> GetByIdAsync(
        ItemId id, CancellationToken cancellationToken = default)
    {
        return await dbContext.Items
            .Where(t => t.Id == id)
            .Select(t => new IItemQueries.ItemDto(
                t.Id.Value,
                t.Title))
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<IItemQueries.ItemListDto> Items, int TotalCount)> ListAsync(
        int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Items.AsNoTracking();

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new IItemQueries.ItemListDto(t.Id.Value, t.Title))
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
```

---

### `Endpoints/Items/CreateItemEndpoint.cs` — Transaction Script Style

Simple single-aggregate mutation. No service class needed — the endpoint orchestrates directly.
This is the transaction script approach for straightforward operations.

```csharp
using MyApp.Data;
using MyApp.Domain.Items;

namespace MyApp.Endpoints.Items;

public static class CreateItemEndpoint
{
    public static IEndpointRouteBuilder MapCreateItemEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/items", async (
            IUnitOfWork unitOfWork,
            CancellationToken cancellationToken) =>
        {
            var item = Item.Create("New Item");

            var repository = unitOfWork.GetRepository<Item, ItemId>();
            repository.Add(item);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Results.Created(
                $"/api/items/{item.Id.Value}",
                new ItemResponse(item.Id.Value));
        })
        .WithName("CreateItem");

        return app;
    }

    public sealed record ItemResponse(Guid Id);
}
```

---

### `Endpoints/Items/GetItemByIdEndpoint.cs`

Read-side endpoint. Accepts a raw `Guid` from the route, converts to strongly typed ID
immediately, then delegates to the query interface.

```csharp
using MyApp.Data;
using MyApp.Domain.Items;

namespace MyApp.Endpoints.Items;

public static class GetItemByIdEndpoint
{
    public static IEndpointRouteBuilder MapGetItemByIdEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/items/{id:guid}", async (
            Guid id,
            IItemQueries queries,
            CancellationToken cancellationToken) =>
        {
            var itemId = ItemId.From(id);

            var item = await queries.GetByIdAsync(itemId, cancellationToken);

            return item is null ? Results.NotFound() : Results.Ok(item);
        })
        .WithName("GetItemById");

        return app;
    }
}
```

---

### `Endpoints/Items/ListItemsEndpoint.cs` — Paged List Endpoint

List endpoints use offset-based paging with `page` (1-indexed) and `pageSize` query parameters.
The endpoint clamps inputs to safe defaults — no validator needed. The response wraps items with
paging metadata.

```csharp
using MyApp.Data;

namespace MyApp.Endpoints.Items;

public static class ListItemsEndpoint
{
    public static IEndpointRouteBuilder MapListItemsEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/items", async (
            int? page,
            int? pageSize,
            IItemQueries queries,
            CancellationToken cancellationToken) =>
        {
            var p = Math.Max(page ?? 1, 1);
            var ps = Math.Clamp(pageSize ?? 10, 1, 50);

            var (items, totalCount) = await queries.ListAsync(p, ps, cancellationToken);

            return Results.Ok(new ListItemsResponse(items, p, ps, totalCount));
        })
        .WithName("ListItems");

        return app;
    }

    public sealed record ListItemsResponse(
        IReadOnlyList<IItemQueries.ItemListDto> Items,
        int Page,
        int PageSize,
        int TotalCount);
}
```

**Paging conventions:**

- Default page = 1, default pageSize = 10, max pageSize = 50.
- Query uses `OrderBy(x => x.Id)` for deterministic ordering.
- Two DB round-trips: `CountAsync` for total, then `Skip`/`Take` for items.
- Response shape: `{ items, page, pageSize, totalCount }`.
- Each aggregate gets its own list DTO (do not reuse the detail DTO).
```

---

### `Services/` — Cross-Aggregate Service Example

A service is introduced **only** when business logic spans multiple aggregates or enforces
invariants that require coordination. For example, subscribing a student to a course touches
both the Student and Course aggregates:

```csharp
using MyApp.Data;
using MyApp.Domain;
using MyApp.Domain.Items;

namespace MyApp.Services;

public interface IItemAssignmentService
{
    Task AssignAsync(ItemId itemId, OtherAggregateId targetId, CancellationToken cancellationToken);
}

public sealed class ItemAssignmentService(IUnitOfWork unitOfWork) : IItemAssignmentService
{
    public async Task AssignAsync(ItemId itemId, OtherAggregateId targetId, CancellationToken cancellationToken)
    {
        var itemRepo = unitOfWork.GetRepository<Item, ItemId>();
        var item = await itemRepo.TryFindAsync(itemId, cancellationToken)
            ?? throw new NotFoundException("Item not found.");

        var targetRepo = unitOfWork.GetRepository<OtherAggregate, OtherAggregateId>();
        var target = await targetRepo.TryFindAsync(targetId, cancellationToken)
            ?? throw new NotFoundException("Target not found.");

        // Domain validates invariants on the item side.
        item.AssignTo(target);

        // Service validates cross-aggregate invariants (e.g., capacity limits on target).
        if (target.Items.Count >= 3)
            throw new DomainException("Target has reached maximum capacity.");

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
```

The corresponding endpoint catches domain and concurrency exceptions:

```csharp
using Microsoft.EntityFrameworkCore;
using MyApp.Domain;
using MyApp.Domain.Items;
using MyApp.Services;

namespace MyApp.Endpoints.Items;

public static class AssignItemEndpoint
{
    public static IEndpointRouteBuilder MapAssignItemEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/items/{itemId:guid}/targets/{targetId:guid}", async (
            Guid itemId,
            Guid targetId,
            IItemAssignmentService service,
            CancellationToken cancellationToken) =>
        {
            await service.AssignAsync(
                ItemId.From(itemId), OtherAggregateId.From(targetId), cancellationToken);

            return Results.NoContent();
        })
        .WithName("AssignItem");

        return app;
    }
}
```

---

### `Program.cs`

`ApplicationDbContext` is registered once as its concrete type. `IUnitOfWork` resolves the
already-scoped context instance. Services are registered only when they exist.

```csharp
using FluentValidation;
using MyApp.Data;
using MyApp.Endpoints.Items;
using MyApp.Services;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// IUnitOfWork resolves the already-scoped ApplicationDbContext.
// Do NOT use AddScoped<IUnitOfWork, ApplicationDbContext>() — that creates a second instance.
builder.Services.AddScoped<IUnitOfWork>(sp =>
    sp.GetRequiredService<ApplicationDbContext>());

builder.Services.AddScoped<IItemQueries, DbContextItemQueries>();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
// Register services only when cross-aggregate logic exists:
// builder.Services.AddScoped<IItemAssignmentService, ItemAssignmentService>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();

app.MapOpenApi();
app.MapScalarApiReference();

app.MapGet("/", () => Results.Redirect("/scalar/v1")).ExcludeFromDescription();

app.UseHttpsRedirection();

app.MapCreateItemEndpoint();
app.MapGetItemByIdEndpoint();

app.Run();

// Exposed for WebApplicationFactory in integration tests.
public partial class Program { }
```

---

### `appsettings.json`

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=myapp;Username=postgres;Password=postgres"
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

### `Dockerfile` (at `src/MyApp/Dockerfile`)

Multi-stage build for the API project.

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/MyApp/MyApp.csproj", "src/MyApp/"]
RUN dotnet restore "src/MyApp/MyApp.csproj"
COPY . .
WORKDIR /src/src/MyApp
RUN dotnet publish -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "MyApp.dll"]
```

---

### `docker-compose.yml` (at solution root)

Runs PostgreSQL and the app. The root `/` redirects to Scalar, so clicking the port link
in Docker Desktop opens the API testing UI directly.

```yaml
services:
  postgres:
    image: postgres:17-alpine
    environment:
      POSTGRES_DB: myapp
      POSTGRES_USER: postgres
      POSTGRES_PASSWORD: postgres
    ports:
      - "5432:5432"
    volumes:
      - postgres_data:/var/lib/postgresql/data
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U postgres"]
      interval: 5s
      timeout: 3s
      retries: 5

  myapp:
    build:
      context: .
      dockerfile: src/MyApp/Dockerfile
    ports:
      - "5172:8080"
    environment:
      ASPNETCORE_ENVIRONMENT: Development
      ConnectionStrings__DefaultConnection: "Host=postgres;Database=myapp;Username=postgres;Password=postgres"
    depends_on:
      postgres:
        condition: service_healthy

volumes:
  postgres_data:
```

---

## Integration Tests

Tests use [Testcontainers](https://dotnet.testcontainers.org/) to spin up a real PostgreSQL
instance per test class. The test project mirrors the src `Endpoints/` folder structure.

### `IntegrationTestWebAppFactory.cs`

```csharp
using DotNet.Testcontainers.Builders;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyApp.Data;
using Testcontainers.PostgreSql;
using Xunit;

namespace MyApp.IntegrationTests;

public sealed class IntegrationTestWebAppFactory
    : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:17-alpine")
        .WithDatabase("myapp_test")
        .WithUsername("test")
        .WithPassword("test")
        .WithWaitStrategy(Wait.ForUnixContainer().UntilPortIsAvailable(5432))
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();
    }

    public new async Task DisposeAsync()
    {
        await _postgres.StopAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>));
            if (descriptor is not null)
                services.Remove(descriptor);

            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseNpgsql(_postgres.GetConnectionString()));
        });

        builder.UseEnvironment("Testing");
    }
}
```

### `IntegrationTestBase.cs`

Shared base class with helper methods. Each test class inherits from this and receives
the factory via primary constructor + `IClassFixture<>`.

```csharp
using System.Net.Http.Json;
using Xunit;

namespace MyApp.IntegrationTests;

public abstract class IntegrationTestBase(IntegrationTestWebAppFactory factory)
    : IClassFixture<IntegrationTestWebAppFactory>
{
    protected readonly HttpClient Client = factory.CreateClient();

    protected async Task<Guid> CreateItemAsync()
    {
        var response = await Client.PostAsync("/api/items", null);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<IdResponse>();
        return body!.Id;
    }

    protected sealed record IdResponse(Guid Id);
}
```

### `Endpoints/Items/ItemEndpointTests.cs`

```csharp
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace MyApp.IntegrationTests.Endpoints.Item;

public sealed class ItemEndpointTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task PostItem_Returns201WithId()
    {
        var response = await Client.PostAsync("/api/items", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<IdResponse>();
        Assert.NotNull(body);
        Assert.NotEqual(Guid.Empty, body.Id);
    }

    [Fact]
    public async Task GetItemById_AfterCreate_Returns200()
    {
        var itemId = await CreateItemAsync();

        var response = await Client.GetAsync($"/api/items/{itemId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetItemById_UnknownId_Returns404()
    {
        var response = await Client.GetAsync($"/api/items/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
```

---

### Workflow (Journey) Tests

In addition to endpoint tests that validate individual operations, include a small number of
**workflow tests** that verify multiple operations compose correctly across a full user journey.
These catch integration bugs that isolated endpoint tests cannot detect (e.g., state not properly
updated between steps).

**Isolation strategy:**
- Each workflow test class gets its own PostgreSQL container (via `IClassFixture` per class)
- Implement `IAsyncLifetime` on the test class to reset non-seed data before each `[Fact]`
- This guarantees each journey starts with a pristine database

**Guidelines:**
- Keep workflow tests to the high-value journeys only (3–5 per bounded context)
- Each `[Fact]` is a complete story with numbered steps and inline comments
- Do NOT duplicate edge-case coverage already handled by endpoint tests
- Place in a `Workflows/` folder to signal their different intent

```csharp
using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;

namespace MyApp.IntegrationTests.Workflows;

public sealed class ItemWorkflowTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory), IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        // Reset to seed-only state before each journey test
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Items.RemoveRange(db.Items);
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CreateThenRetrieve_FullLifecycle()
    {
        // 1. Create an item
        var createResponse = await Client.PostAsync("/api/items", null);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<IdResponse>();

        // 2. Retrieve it
        var getResponse = await Client.GetAsync($"/api/items/{created!.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    }
}
```

---

## Constraints

- Do not introduce extra repository/service/specification abstractions beyond the above.
- Simple single-aggregate mutations live directly in the endpoint (transaction script).
- Introduce a service class only for cross-aggregate coordination or complex multi-step logic.
- Keep code concise and practical.
- Prefer immutable domain modeling defaults.
- Use explicit EF mapping for strongly typed IDs.
- Optimistic concurrency (`xmin` + `Version`) is opt-in — only when PRD requires it (see Appendix).
- No `Update` method on `IRepository` — EF change-tracking makes it redundant.
- No `Rollback` on `IUnitOfWork` — scope lifetime and EF optimistic concurrency handle it.
- No separate `IRepository` and `IUnitOfWork` implementations — `ApplicationDbContext` IS both.
- Group files by entity within each layer folder.
- Validate at the endpoint boundary with FluentValidation; domain value types are the second safety net.
- Always register OpenAPI (`AddOpenApi` / `MapOpenApi`) and Scalar (`MapScalarApiReference`) for endpoint testing UI.
- Root path (`/`) redirects to `/scalar/v1` so Docker Desktop port links open the Scalar UI.
- Solution root includes a `docker-compose.yml` with PostgreSQL and the app container.
- No magic numbers — domain policy values (limits, durations, thresholds) must be named constants
  on the relevant class (e.g., `public const int MaxActiveLoansPerMember = 3;`).

---

## Value Objects & Validation

### Value Objects (Domain Layer)

Value objects wrap primitives and enforce invariants at the domain level. They are `readonly record struct`
with a private constructor and a `From()` factory method. They live in the same subfolder as the aggregate
that owns them.

```csharp
namespace MyApp.Domain.Items;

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

    public override string ToString() => Value;
}
```

Compose value objects into a larger value object (e.g., `Address`):

```csharp
namespace MyApp.Domain.Items;

public sealed record Address(Street Street, City City, State? State, ZipCode ZipCode, Country Country);
```

### EF Core Owned Entity Mapping

Value objects map as **owned types** — their properties become columns in the parent's table.
No separate table, no PK, no FK.

```csharp
builder.OwnsOne(s => s.Address, address =>
{
    address.Property(a => a.Street)
        .HasConversion(v => v.Value, s => Street.From(s))
        .HasColumnName("Address_Street")
        .HasMaxLength(200)
        .IsRequired();

    address.Property(a => a.City)
        .HasConversion(v => v.Value, s => City.From(s))
        .HasColumnName("Address_City")
        .HasMaxLength(100)
        .IsRequired();

    // Nullable value type (State? is optional)
    address.Property(a => a.State)
        .HasConversion(
            v => v == null ? null : v.Value.Value,
            s => s == null ? null : State.From(s))
        .HasColumnName("Address_State")
        .HasMaxLength(100)
        .IsRequired(false);

    address.Property(a => a.ZipCode)
        .HasConversion(v => v.Value, s => ZipCode.From(s))
        .HasColumnName("Address_ZipCode")
        .HasMaxLength(20)
        .IsRequired();

    address.Property(a => a.Country)
        .HasConversion(v => v.Value, s => Country.From(s))
        .HasColumnName("Address_Country")
        .HasMaxLength(2)
        .IsRequired();
});

builder.Navigation(s => s.Address).IsRequired();
```

### FluentValidation (Endpoint Boundary)

Validation happens at the HTTP boundary before domain objects are constructed. This provides
fast feedback to API consumers without relying on exceptions.

**Package:** `FluentValidation.DependencyInjectionExtensions`

**Convention:** Validator classes live beside the endpoint they validate.

**Registration in `Program.cs`:**

```csharp
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
```

**Validator example:**

```csharp
using FluentValidation;
using static MyApp.Endpoints.Items.RegisterItemEndpoint;

namespace MyApp.Endpoints.Items;

public sealed class RegisterItemRequestValidator : AbstractValidator<RegisterItemRequest>
{
    public RegisterItemRequestValidator()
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
            .WithMessage("Country must be a valid ISO 3166-1 alpha-2 code.");
    }
}
```

**Endpoint usage pattern:**

```csharp
app.MapPost("/api/items", async (
    RegisterItemRequest request,
    IValidator<RegisterItemRequest> validator,
    IUnitOfWork unitOfWork,
    CancellationToken cancellationToken) =>
{
    var validationResult = await validator.ValidateAsync(request, cancellationToken);
    if (!validationResult.IsValid)
        return Results.ValidationProblem(validationResult.ToDictionary());

    var item = Item.Create(request.ToAddress());
    // persist...
});
```

### Request-to-Domain Mapping (C# 14 Extensions)

Mappings between request records and domain value objects use C# 14 `extension` blocks
in a dedicated static class per entity group. This keeps endpoints clean and mapping logic
co-located and testable.

**Convention:** Mapping files live beside the endpoints they serve, named `{Entity}RequestMappings.cs`.

```csharp
using MyApp.Domain.Items;
using static MyApp.Endpoints.Items.RegisterItemEndpoint;
using static MyApp.Endpoints.Items.UpdateItemAddressEndpoint;

namespace MyApp.Endpoints.Items;

public static class ItemRequestMappings
{
    extension(RegisterItemRequest request)
    {
        public Address ToAddress() => new(
            Street.From(request.Street),
            City.From(request.City),
            request.State is not null ? State.From(request.State) : null,
            ZipCode.From(request.ZipCode),
            Country.From(request.Country));
    }

    extension(UpdateItemAddressRequest request)
    {
        public Address ToAddress() => new(
            Street.From(request.Street),
            City.From(request.City),
            request.State is not null ? State.From(request.State) : null,
            ZipCode.From(request.ZipCode),
            Country.From(request.Country));
    }
}
```

**Rules:**
- LINQ-to-Entities projections in query classes do NOT use mapping extensions (they must remain expression trees for SQL translation).
- Extension mappings are only for request → domain and domain → response conversions in endpoint/service code.

### HTTP Status Code Conventions

| Scenario                    | Status Code        |
|-----------------------------|--------------------|
| Validation failure          | `400 Bad Request`  |
| Resource not found          | `404 Not Found`    |
| Domain rule violation       | `409 Conflict`     |
| Optimistic concurrency      | `409 Conflict`     |
| Successful creation         | `201 Created`      |
| Successful mutation (no body) | `204 No Content` |

### Global Exception Handler

A single `IExceptionHandler` maps domain exceptions to RFC 7807 ProblemDetails responses.
This eliminates repetitive try/catch blocks in endpoints — they stay pure happy-path code.

```csharp
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MyApp.Domain;

namespace MyApp.Infrastructure;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (statusCode, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Not Found"),
            DomainException => (StatusCodes.Status409Conflict, "Domain Rule Violation"),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Concurrent Modification"),
            _ => (0, (string?)null)
        };

        if (statusCode == 0)
            return false;

        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = exception.Message
        }, cancellationToken);

        return true;
    }
}
```

**Registration in `Program.cs`:**

```csharp
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// ...

app.UseExceptionHandler();
```

**Endpoint style (no try/catch):**

Endpoints do NOT catch `DomainException`, `NotFoundException`, or `DbUpdateConcurrencyException`.
They let exceptions propagate to the global handler. The only endpoint-level check that remains
is an explicit `null` check after `TryFindAsync` (for cases where "not found" is a routing
concern rather than a domain rule).

```csharp
app.MapPost("/api/items/{id:guid}/retire", async (
    Guid id,
    IUnitOfWork unitOfWork,
    CancellationToken cancellationToken) =>
{
    var repository = unitOfWork.GetRepository<Item, ItemId>();
    var item = await repository.TryFindAsync(ItemId.From(id), cancellationToken);
    if (item is null)
        return Results.NotFound();

    item.Retire();
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return Results.NoContent();
});
```

---

### Structured Logging

ASP.NET Core provides built-in structured logging via `ILogger<T>`. No third-party packages needed.

**What logs for free (no custom code):**

| Source | What it logs | Log level | Category prefix |
|--------|-------------|-----------|-----------------|
| Kestrel | Request start/end, status code, duration | Information | `Microsoft.AspNetCore.Hosting` |
| Routing | Matched endpoint name | Debug | `Microsoft.AspNetCore.Routing` |
| EF Core | Generated SQL queries | Debug | `Microsoft.EntityFrameworkCore.Database.Command` |
| EF Core | Migrations applied | Information | `Microsoft.EntityFrameworkCore.Migrations` |

These appear in the console during development automatically. Adjust visibility via `appsettings.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore.Database.Command": "Information"
    }
  }
}
```

**Custom logging — `[LoggerMessage]` source generator:**

For application-specific log events (exception handling, business-significant actions), use the
compile-time source generator. Zero-allocation, strongly typed, no external packages.

```csharp
using Microsoft.Extensions.Logging;

namespace MyApp.Infrastructure;

public static partial class Log
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Domain exception: {ExceptionMessage}")]
    public static partial void DomainExceptionOccurred(ILogger logger, string exceptionMessage);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Entity not found: {ExceptionMessage}")]
    public static partial void NotFoundOccurred(ILogger logger, string exceptionMessage);

    [LoggerMessage(Level = LogLevel.Error, Message = "Concurrency conflict: {ExceptionMessage}")]
    public static partial void ConcurrencyConflict(ILogger logger, string exceptionMessage);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception")]
    public static partial void UnhandledException(ILogger logger, Exception exception);
}
```

**Usage in `GlobalExceptionHandler`:**

The exception handler injects `ILogger<GlobalExceptionHandler>` and calls the source-generated
methods to produce structured log entries before writing the ProblemDetails response.

```csharp
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (statusCode, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Not Found"),
            DomainException => (StatusCodes.Status409Conflict, "Domain Rule Violation"),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Concurrent Modification"),
            _ => (0, (string?)null)
        };

        if (statusCode == 0)
        {
            Log.UnhandledException(logger, exception);
            return false;
        }

        switch (exception)
        {
            case NotFoundException:
                Log.NotFoundOccurred(logger, exception.Message);
                break;
            case DomainException:
                Log.DomainExceptionOccurred(logger, exception.Message);
                break;
            case DbUpdateConcurrencyException:
                Log.ConcurrencyConflict(logger, exception.Message);
                break;
        }

        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = exception.Message
        }, cancellationToken);

        return true;
    }
}
```

**Production JSON output (no packages, just config):**

```json
// appsettings.Production.json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore": "Warning"
    },
    "Console": {
      "FormatterName": "json"
    }
  }
}
```

**Conventions:**
- Do NOT add `ILogger` to endpoints — ASP.NET Core request logging already covers request/response lifecycle.
- Use `[LoggerMessage]` source generator in `Infrastructure/Log.cs` for custom log events.
- Log in the `GlobalExceptionHandler` and in services where business-significant actions occur.
- Use named parameters (`{BookId}`, `{MemberId}`) for structured fields — never string interpolation.

---

## Adding a Second Aggregate (checklist)

When adding, e.g., `Order` with `OrderId`:

1. `Domain/Order/OrderId.cs` — `readonly record struct` wrapping `Guid`.
2. `Domain/Order/Order.cs` — `sealed class` with `static Create(...)`.
3. `Data/Order/OrderConfiguration.cs` — `IEntityTypeConfiguration<Order>` with `HasConversion`.
4. `Data/Order/ApplicationDbContextOrder.cs` — partial implementing `IRepository<Order, OrderId>`.
5. `Data/ApplicationDbContext.cs` — add `: IRepository<Order, OrderId>` to the class declaration and `ApplyConfiguration(new OrderConfiguration())` in `OnModelCreating`.
6. `Data/Order/IOrderQueries.cs` + `Data/Order/DbContextOrderQueries.cs` — read side.
7. New endpoint files in `Endpoints/Order/`.
8. Wire `IOrderQueries` in `Program.cs`.

### Adding a Cross-Aggregate Service

When two aggregates need coordinated mutation (e.g., assigning an Item to an Order):

1. `Services/ItemOrderAssignment/IItemOrderAssignmentService.cs` — interface.
2. `Services/ItemOrderAssignment/ItemOrderAssignmentService.cs` — implementation.
3. `Endpoints/ItemOrderAssignment/AssignItemToOrderEndpoint.cs` — calls service; exceptions propagate to `GlobalExceptionHandler`.
4. Wire service in `Program.cs`.

---

## Multi-Entity Aggregates (Child Entities via the Aggregate Root)

An aggregate can contain **child entities** — objects with their own identity that only exist
within the boundary of the aggregate root. All access to child entities goes through the root;
they are never loaded, created, or deleted independently.

### Domain Design

The child entity has:

- Its own strongly typed ID (`readonly record struct`, same as aggregate root IDs).
- An `internal` parameterless constructor (for EF Core) and an `internal static Create(...)` factory.
  Using `internal` (not `private`) ensures only code within the same project — specifically the
  aggregate root — can create instances. External assemblies cannot.
- No public mutating methods that bypass the root (the root is the gatekeeper).

The aggregate root:

- Holds a `private List<ChildEntity>` backing field and exposes `IReadOnlyList<ChildEntity>`.
- Provides methods like `AddChild(...)` / `RemoveChild(...)` that enforce aggregate invariants
  (e.g., no duplicate names, maximum count).

```csharp
namespace MyApp.Domain.Items;

// ── Child entity ID ──
public readonly record struct PartId(Guid Value)
{
    public static PartId New() => new(Guid.NewGuid());
    public static PartId From(Guid value) => new(value);
    public override string ToString() => Value.ToString();
}

// ── Child entity ──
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

// ── Aggregate root with child collection ──
public sealed class Item
{
    public ItemId Id { get; private set; }

    private List<Part> _parts = [];
    public IReadOnlyList<Part> Parts => _parts.AsReadOnly();

    private Item() { }

    public static Item Create() => new() { Id = ItemId.New() };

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

### EF Core Mapping — `OwnsMany`

Child entities map with `OwnsMany` to reinforce that they have no independent existence.
They get their own table (named after the relationship), but EF treats them as part of the
aggregate and loads/saves them together.

```csharp
builder.OwnsMany(i => i.Parts, pb =>
{
    pb.ToTable("ItemParts");

    pb.HasKey(p => p.Id);

    pb.Property(p => p.Id)
        .HasConversion(id => id.Value, value => PartId.From(value))
        .HasColumnType("uuid")
        .ValueGeneratedNever();

    pb.Property(p => p.Name)
        .HasMaxLength(200)
        .IsRequired();
});
```

### Repository — Include child collections

When loading the aggregate, `.Include()` the child collection so the root has access to
enforce invariants:

```csharp
Task<Item?> IRepository<Item, ItemId>.TryFindAsync(
    ItemId id, CancellationToken cancellationToken)
    => Items
        .Include(i => i.Parts)
        .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
```

### Read-Side Queries

Add a query method that projects child entities to DTOs directly in SQL. This avoids loading
the full aggregate for read-only scenarios:

```csharp
public interface IItemQueries
{
    record ItemDto(Guid Id, string Title);
    record PartDto(Guid Id, string Name);

    Task<ItemDto?> GetByIdAsync(ItemId id, CancellationToken ct = default);
    Task<IReadOnlyList<PartDto>> GetPartsAsync(ItemId itemId, CancellationToken ct = default);
}
```

```csharp
public async Task<IReadOnlyList<IItemQueries.PartDto>> GetPartsAsync(
    ItemId itemId, CancellationToken cancellationToken = default)
{
    return await dbContext.Items
        .Where(i => i.Id == itemId)
        .SelectMany(i => i.Parts)
        .Select(p => new IItemQueries.PartDto(p.Id.Value, p.Name))
        .AsNoTracking()
        .ToListAsync(cancellationToken);
}
```

### Endpoints — CRUD through the root

All mutations load the aggregate root, call its method, then save. The routes are nested
under the root resource:

| Verb     | Route                                  | Purpose                    |
|----------|----------------------------------------|----------------------------|
| `POST`   | `/api/items/{itemId}/parts`            | Add child via root         |
| `DELETE` | `/api/items/{itemId}/parts/{partId}`   | Remove child via root      |
| `GET`    | `/api/items/{itemId}/parts`            | List children (read-side)  |

```csharp
// POST — Add child through aggregate root
app.MapPost("/api/items/{itemId:guid}/parts", async (
    Guid itemId,
    AddPartRequest request,
    IValidator<AddPartRequest> validator,
    IUnitOfWork unitOfWork,
    CancellationToken cancellationToken) =>
{
    var validationResult = await validator.ValidateAsync(request, cancellationToken);
    if (!validationResult.IsValid)
        return Results.ValidationProblem(validationResult.ToDictionary());

    var repository = unitOfWork.GetRepository<Item, ItemId>();
    var item = await repository.TryFindAsync(ItemId.From(itemId), cancellationToken);
    if (item is null)
        return Results.NotFound();

    var part = item.AddPart(request.Name);
    await unitOfWork.SaveChangesAsync(cancellationToken);

    return Results.Created(
        $"/api/items/{itemId}/parts/{part.Id.Value}",
        new PartResponse(part.Id.Value, part.Name));
});
```

### Checklist: Adding a Child Entity to an Existing Aggregate

1. `Domain/{Aggregate}/{ChildId}.cs` — strongly typed ID.
2. `Domain/{Aggregate}/{Child}.cs` — `internal` constructor + `internal static Create(...)`.
3. Modify aggregate root — add backing list, `IReadOnlyList`, `Add`/`Remove` methods with invariants.
4. `Data/{Aggregate}/{AggregateConfiguration}.cs` — add `OwnsMany` mapping.
5. `Data/{Aggregate}/ApplicationDbContext{Aggregate}.cs` — add `.Include(a => a.Children)`.
6. EF migration.
7. `Data/{Aggregate}/I{Aggregate}Queries.cs` — add child DTO + query method.
8. `Data/{Aggregate}/DbContext{Aggregate}Queries.cs` — implement query.
9. New endpoint files for add / remove / list children.
10. Wire endpoints in `Program.cs`.
11. Integration tests covering happy paths, invariant violations, and not-found cases.

---

## Expected Outcome

- A running Web API with write and query endpoints.
- Clean folder-level dependency boundaries enforced by convention.
- Minimal but expressive DDD structure with low boilerplate.
- Transaction script for simple mutations; service classes only for cross-aggregate logic.
- Integration tests with real PostgreSQL via Testcontainers, structured to mirror src layout.
- EF Core is the only infrastructure dependency — no Mediator, no extra libraries.
- Global exception handling via ProblemDetails — endpoints are pure happy-path code.

---

## Appendix: Concurrency (Opt-in)

Add this when the PRD explicitly requires optimistic concurrency (e.g., "two users must not
borrow the last copy simultaneously").

### 1. Entity Configuration — add `xmin` + `Version`

```csharp
// Inside Configure(EntityTypeBuilder<Item> builder):

builder.Property<uint>("xmin")
    .HasColumnType("xid")
    .IsRowVersion();

builder.Property<int>("Version")
    .HasDefaultValue(0);
```

`xmin` is PostgreSQL's built-in row version — EF Core uses it to detect concurrent writes
on direct column changes. `Version` is a shadow property incremented when only navigations
change (join-table inserts/removes don't touch the parent row otherwise).

### 2. Custom `SaveChangesAsync` — auto-increment `Version`

```csharp
public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
{
    ChangeTracker.DetectChanges();

    foreach (var entry in ChangeTracker.Entries())
    {
        if (entry.State is EntityState.Detached or EntityState.Deleted)
            continue;

        if (entry.Metadata.FindProperty("Version") is null)
            continue;

        if (entry.Navigations.Any(n => n.IsModified))
            entry.Property("Version").CurrentValue = (int)entry.Property("Version").CurrentValue! + 1;
    }

    return await base.SaveChangesAsync(cancellationToken);
}
```

Place this override in `ApplicationDbContext`. It forces a row UPDATE on the parent aggregate
when navigations change, advancing `xmin` so concurrent writes are detected.

### 3. GlobalExceptionHandler mapping

The `GlobalExceptionHandler` already maps `DbUpdateConcurrencyException` → `409 Conflict`.
No endpoint-level catch is needed.

### 4. When to use

- PRD states a resource must not be double-allocated.
- Business rule: "first writer wins" or "detect stale writes".
- If your domain is purely append-only or single-user, skip this entirely.

---

## Changelog

| Date | Change |
|------|--------|
| 2026-05-14 | Entities (aggregates + child entities) changed from `sealed record` to `sealed class` — EF Core change tracker relies on reference equality. Value objects and IDs remain `readonly record struct`. |
| 2026-05-14 | Optimistic concurrency (`xmin` + `Version` shadow property + custom `SaveChangesAsync`) made opt-in — only introduce when PRD/business requirements explicitly state concurrency rules. |
| 2026-05-14 | Added `GlobalExceptionHandler` (`IExceptionHandler`) — maps domain exceptions to RFC 7807 ProblemDetails. Endpoints no longer use try/catch for `DomainException`/`NotFoundException`/`DbUpdateConcurrencyException`. |
| 2026-05-14 | Added structured logging section — `[LoggerMessage]` source generator in `Infrastructure/Log.cs`, no third-party packages. Documents built-in ASP.NET Core/EF Core log categories. |
| 2026-05-14 | Added "no magic numbers" constraint — domain policy values must be named constants on the relevant class. |
