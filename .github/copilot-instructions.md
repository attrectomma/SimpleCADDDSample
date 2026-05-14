# Architecture Conventions

Single-project Clean Architecture + DDD. No multi-project separation.

## Dependency Rules

| Layer     | May depend on      | Must NOT depend on          |
|-----------|--------------------|-----------------------------|
| Domain    | nothing            | Data, Endpoints, EF Core    |
| Data      | Domain             | Endpoints, Services         |
| Services  | Data abstractions, Domain | Endpoints            |
| Endpoints | Data abstractions, Services | EF Core types directly |

## Pattern Mapping

| Classic pattern     | This codebase's equivalent                              |
|---------------------|--------------------------------------------------------|
| Repository          | `DbSet<T>` — EF Core IS the repository                |
| Unit of Work        | `ApplicationDbContext` — EF Core IS the unit of work  |
| Specification       | LINQ-to-Entities inline in query classes               |
| Service layer       | Introduced only for cross-aggregate orchestration      |
| Transaction script  | Simple single-aggregate mutations directly in endpoint |

## When to Use a Service vs Transaction Script

| Scenario                                          | Approach                |
|---------------------------------------------------|------------------------|
| Simple CRUD on one aggregate, no complex rules    | Endpoint orchestrates directly (transaction script) |
| Cross-aggregate coordination                      | Dedicated service class |
| Complex business logic spanning multiple steps    | Dedicated service class |

## Core Constraints

- No extra repository/service/specification abstractions beyond what's in the codebase.
- Strongly typed IDs (`readonly record struct`), value objects for domain properties.
- Entities (aggregates + child entities) are `sealed class` with private setters.
- Value objects and IDs are `readonly record struct`.
- DTOs / requests / responses are `record`.
- Aggregate creation through static factory methods.
- No magic numbers — domain policy values must be named constants on the relevant class.
- Validate at endpoint boundary with FluentValidation; domain value types are the second safety net.
- Endpoints do NOT catch domain exceptions — `GlobalExceptionHandler` maps them to ProblemDetails.
- Optimistic concurrency (`xmin`) is opt-in — only when PRD requires it.
- Always register OpenAPI + Scalar. Root `/` redirects to `/scalar/v1`.

## HTTP Status Codes

| Scenario                    | Status Code        |
|-----------------------------|--------------------|
| Validation failure          | `400 Bad Request`  |
| Resource not found          | `404 Not Found`    |
| Domain rule violation       | `409 Conflict`     |
| Optimistic concurrency      | `409 Conflict`     |
| Successful creation         | `201 Created`      |
| Successful mutation (no body) | `204 No Content` |

Full architecture details: [scaffolding.md](../../scaffolding.md)
