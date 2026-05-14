---
description: "Use when creating or modifying service classes for cross-aggregate orchestration or complex business logic spanning multiple aggregates."
applyTo: "**/Services/**"
---
# Service Conventions

## When to Introduce a Service

- Cross-aggregate coordination (e.g., borrowing a book touches both Book and Member).
- Complex business logic spanning multiple steps beyond a single aggregate boundary.
- Do NOT create a service for simple CRUD on one aggregate — use transaction script in the endpoint.

## Structure

```csharp
public interface IItemAssignmentService
{
    Task AssignAsync(ItemId itemId, OtherAggregateId targetId, CancellationToken cancellationToken);
}

public sealed class ItemAssignmentService(IUnitOfWork unitOfWork) : IItemAssignmentService
{
    public async Task AssignAsync(
        ItemId itemId, OtherAggregateId targetId, CancellationToken cancellationToken)
    {
        var itemRepo = unitOfWork.GetRepository<Item, ItemId>();
        var item = await itemRepo.TryFindAsync(itemId, cancellationToken)
            ?? throw new NotFoundException("Item not found.");

        var targetRepo = unitOfWork.GetRepository<OtherAggregate, OtherAggregateId>();
        var target = await targetRepo.TryFindAsync(targetId, cancellationToken)
            ?? throw new NotFoundException("Target not found.");

        // Domain validates invariants on the item side
        item.AssignTo(target);

        // Service validates cross-aggregate invariants
        if (target.Items.Count >= OtherAggregate.MaxItems)
            throw new DomainException("Target has reached maximum capacity.");

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
```

## Rules

- Service takes `IUnitOfWork` — gets repositories from it.
- Throws `NotFoundException` / `DomainException` — GlobalExceptionHandler maps them.
- No try/catch in the service or calling endpoint.
- Wire in `Program.cs`: `builder.Services.AddScoped<IService, ServiceImpl>();`
- Folder: `Services/{FeatureName}/` with interface + implementation.
