---
description: "Use when creating or modifying integration tests, test factories, test base classes, or workflow/journey tests. Covers Testcontainers patterns and test organization."
applyTo: "**/tests/**"
---
# Integration Test Conventions

## Stack

- xUnit
- Testcontainers (PostgreSQL) — real DB per test class
- `WebApplicationFactory<Program>`
- No mocks for infrastructure — test against real PostgreSQL

## IntegrationTestWebAppFactory

```csharp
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

    public new async Task DisposeAsync() => await _postgres.StopAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>));
            if (descriptor is not null) services.Remove(descriptor);
            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseNpgsql(_postgres.GetConnectionString()));
        });
        builder.UseEnvironment("Testing");
    }
}
```

## IntegrationTestBase

Shared base class with helper methods. Each test class inherits and receives factory via `IClassFixture<>`.

```csharp
public abstract class IntegrationTestBase(IntegrationTestWebAppFactory factory)
    : IClassFixture<IntegrationTestWebAppFactory>
{
    protected readonly HttpClient Client = factory.CreateClient();
    // Add helper methods for common setup operations
}
```

## Folder Structure

Mirror the `src/Endpoints/` structure:

```
tests/MyApp.IntegrationTests/
├── Endpoints/
│   ├── Items/
│   │   └── ItemEndpointTests.cs
│   └── Orders/
│       └── OrderEndpointTests.cs
└── Workflows/
    └── ItemWorkflowTests.cs
```

## Endpoint Tests

Test individual operations — happy paths, validation failures, not-found cases.

```csharp
public sealed class ItemEndpointTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task PostItem_Returns201WithId() { /* ... */ }

    [Fact]
    public async Task GetItemById_UnknownId_Returns404() { /* ... */ }
}
```

## Workflow (Journey) Tests

Verify multiple operations compose correctly across a full user journey.

**Rules:**
- Each workflow test class gets its own PostgreSQL container (via `IClassFixture`)
- Implement `IAsyncLifetime` on test class to reset non-seed data before each `[Fact]`
- Keep to high-value journeys only (3–5 per bounded context)
- Each `[Fact]` is a complete story with numbered steps and inline comments
- Do NOT duplicate edge-case coverage already handled by endpoint tests
- Place in `Workflows/` folder

```csharp
public sealed class ItemWorkflowTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory), IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        // Reset to seed-only state before each journey test
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Items.RemoveRange(db.Items);
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CreateThenRetrieve_FullLifecycle()
    {
        // 1. Create an item
        // 2. Retrieve it
        // 3. Assert consistency
    }
}
```
