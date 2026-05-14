---
description: "Use when creating or modifying API endpoints, request/response records, FluentValidation validators, or request-to-domain mapping extensions. Covers endpoint patterns including transaction scripts."
applyTo: "**/Endpoints/**"
---
# Endpoint Conventions

## Transaction Script Style

Simple single-aggregate mutations live directly in the endpoint — no service class needed.

```csharp
app.MapPost("/api/items", async (
    CreateItemRequest request,
    IValidator<CreateItemRequest> validator,
    IUnitOfWork unitOfWork,
    CancellationToken cancellationToken) =>
{
    var validationResult = await validator.ValidateAsync(request, cancellationToken);
    if (!validationResult.IsValid)
        return Results.ValidationProblem(validationResult.ToDictionary());

    var item = Item.Create(Title.From(request.Title));
    var repository = unitOfWork.GetRepository<Item, ItemId>();
    repository.Add(item);
    await unitOfWork.SaveChangesAsync(cancellationToken);

    return Results.Created($"/api/items/{item.Id.Value}", new ItemResponse(item.Id.Value));
});
```

## Endpoint Structure

- One static class per endpoint, with a `Map*Endpoint` extension method on `IEndpointRouteBuilder`.
- Response/request records live in the same file as the endpoint.
- Route parameters accept raw `Guid`, convert to strongly typed ID immediately.

## No Try/Catch

Endpoints do NOT catch `DomainException`, `NotFoundException`, or `DbUpdateConcurrencyException`. They propagate to `GlobalExceptionHandler`. The only endpoint-level check is explicit `null` after `TryFindAsync`:

```csharp
var item = await repository.TryFindAsync(ItemId.From(id), cancellationToken);
if (item is null)
    return Results.NotFound();
```

## FluentValidation

- Validate at the HTTP boundary before domain objects are constructed.
- Validator classes live beside the endpoint they validate.
- Registration: `builder.Services.AddValidatorsFromAssemblyContaining<Program>();`

```csharp
public sealed class CreateItemRequestValidator : AbstractValidator<CreateItemRequest>
{
    public CreateItemRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(500);
    }
}
```

## Request-to-Domain Mapping (C# 14 Extensions)

Mapping files live beside the endpoints, named `{Entity}RequestMappings.cs`.

```csharp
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
}
```

**Rules:**
- LINQ-to-Entities projections in query classes do NOT use mapping extensions (must remain expression trees).
- Extensions are only for request → domain and domain → response conversions.

## Read Endpoints

```csharp
app.MapGet("/api/items/{id:guid}", async (
    Guid id,
    IItemQueries queries,
    CancellationToken cancellationToken) =>
{
    var item = await queries.GetByIdAsync(ItemId.From(id), cancellationToken);
    return item is null ? Results.NotFound() : Results.Ok(item);
});
```

## List Endpoints

Clamp inputs to safe defaults — no validator needed for paging params.

```csharp
app.MapGet("/api/items", async (
    int? page, int? pageSize,
    IItemQueries queries,
    CancellationToken cancellationToken) =>
{
    var p = Math.Max(page ?? 1, 1);
    var ps = Math.Clamp(pageSize ?? 10, 1, 50);
    var (items, totalCount) = await queries.ListAsync(p, ps, cancellationToken);
    return Results.Ok(new ListItemsResponse(items, p, ps, totalCount));
});
```

Response shape: `{ items, page, pageSize, totalCount }`.

## Child Entity Endpoints

Routes nested under the root resource:

| Verb     | Route                                  | Purpose                    |
|----------|----------------------------------------|----------------------------|
| `POST`   | `/api/items/{itemId}/parts`            | Add child via root         |
| `DELETE` | `/api/items/{itemId}/parts/{partId}`   | Remove child via root      |
| `GET`    | `/api/items/{itemId}/parts`            | List children (read-side)  |

All mutations load the aggregate root, call its method, then save.

## Logging

Do NOT add `ILogger` to endpoints — ASP.NET Core request logging covers request/response lifecycle. Log in `GlobalExceptionHandler` and services only.
