# SimpleCADDDSample

A minimal Clean Architecture + DDD sample application built with ASP.NET Core, EF Core, and PostgreSQL.

## Architecture

Single .NET project following Clean Architecture dependency rules by folder convention:

- **Domain/** — Aggregates, value objects, domain exceptions (no infrastructure dependencies)
- **Data/** — EF Core DbContext, configurations, query implementations
- **Endpoints/** — Minimal API endpoints (thin, orchestrate use cases)
- **Services/** — Cross-aggregate coordination (introduced only when needed)

### Key Patterns

| Classic Pattern | Implementation |
|----------------|---------------|
| Repository | `DbSet<T>` — EF Core IS the repository |
| Unit of Work | `ApplicationDbContext` — EF Core IS the unit of work |
| Specification | LINQ-to-Entities inline in query classes |

## Running Locally

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)

### With Docker Compose

```bash
docker compose up -d --build
```

The app starts at `http://localhost:5172` with Scalar API UI at `http://localhost:5172/scalar/v1`.

Migrations are applied automatically in Development mode with seed data.

### Running Tests

```bash
dotnet test
```

Tests use [Testcontainers](https://dotnet.testcontainers.org/) — no external database required.

## Project Structure

```
src/MyApp/           — API application
tests/
  MyApp.IntegrationTests/  — Integration tests with Testcontainers
  MyApp.UnitTests/         — Unit tests
```

## License

MIT
