---
description: "Use when creating or modifying EF Core configurations, query interfaces, query implementations, repository partials, ApplicationDbContext, or migrations. Covers data layer patterns including concurrency."
applyTo: "**/Data/**"
---
# Data Layer Conventions

## ApplicationDbContext

- `partial class` — each aggregate gets its own file for `IRepository<,>` implementation.
- Implements `IUnitOfWork` and `IRepository<Aggregate, AggregateId>` per aggregate.
- `DbSet<T>` IS the repository. No extra abstraction.

## IRepository<TAggregate, TKey>

Intentionally minimal. No `Update` — EF change-tracking makes it redundant.

```csharp
public interface IRepository<TAggregate, TKey>
{
    Task<TAggregate?> TryFindAsync(TKey id, CancellationToken cancellationToken = default);
    void Add(TAggregate aggregate);
    void Delete(TAggregate aggregate);
    public async Task DeleteAsync(TKey id, CancellationToken cancellationToken = default)
    {
        var aggregate = await TryFindAsync(id, cancellationToken)
            ?? throw new ArgumentException("Key not found", nameof(id));
        Delete(aggregate);
    }
}
```

## IUnitOfWork

```csharp
public interface IUnitOfWork
{
    IRepository<TAggregate, TKey> GetRepository<TAggregate, TKey>() where TAggregate : class;
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
```

`GetRepository` uses type-check cast — each partial file implements the matching interface.

## Partial Repository Implementation

One partial file per aggregate. Explicit interface implementation keeps methods off the public surface.

```csharp
public partial class ApplicationDbContext
{
    Task<Item?> IRepository<Item, ItemId>.TryFindAsync(
        ItemId id, CancellationToken cancellationToken)
        => Items.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    void IRepository<Item, ItemId>.Add(Item aggregate) => Items.Add(aggregate);
    void IRepository<Item, ItemId>.Delete(Item aggregate) => Items.Remove(aggregate);
}
```

When aggregate has child entities, include `.Include()`:

```csharp
Task<Item?> IRepository<Item, ItemId>.TryFindAsync(
    ItemId id, CancellationToken cancellationToken)
    => Items.Include(i => i.Parts).FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
```

## Entity Configuration

Explicit EF mapping with `HasConversion` for strongly typed IDs. `ValueGeneratedNever` because domain assigns PKs.

```csharp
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

### Child Entities — OwnsMany

```csharp
builder.OwnsMany(i => i.Parts, pb =>
{
    pb.ToTable("ItemParts");
    pb.HasKey(p => p.Id);
    pb.Property(p => p.Id)
        .HasConversion(id => id.Value, value => PartId.From(value))
        .HasColumnType("uuid")
        .ValueGeneratedNever();
    pb.Property(p => p.Name).HasMaxLength(200).IsRequired();
});
```

### Composite Value Objects — OwnsOne

```csharp
builder.OwnsOne(s => s.Address, address =>
{
    address.Property(a => a.Street)
        .HasConversion(v => v.Value, s => Street.From(s))
        .HasColumnName("Address_Street")
        .HasMaxLength(200)
        .IsRequired();
    // ... other properties
});
builder.Navigation(s => s.Address).IsRequired();
```

## Query Interfaces (Read Side)

- DTO records live inside the query interface (co-located).
- Separate list DTO — lightweight, excludes fields not needed in list view.

```csharp
public interface IItemQueries
{
    public record ItemDto(Guid Id, string Title);
    public record ItemListDto(Guid Id, string Title);

    Task<ItemDto?> GetByIdAsync(ItemId id, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<ItemListDto> Items, int TotalCount)> ListAsync(
        int page, int pageSize, CancellationToken cancellationToken = default);
}
```

## Query Implementation

`AsNoTracking()` always. Project directly to DTO via `Select` (SQL translation).

```csharp
public sealed class DbContextItemQueries(ApplicationDbContext dbContext) : IItemQueries
{
    public async Task<IItemQueries.ItemDto?> GetByIdAsync(
        ItemId id, CancellationToken cancellationToken = default)
    {
        return await dbContext.Items
            .Where(t => t.Id == id)
            .Select(t => new IItemQueries.ItemDto(t.Id.Value, t.Title.Value))
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
    }
}
```

## Paging Conventions

- Default page = 1, default pageSize = 10, max pageSize = 50.
- `OrderBy(x => x.Id)` for deterministic ordering.
- Two DB round-trips: `CountAsync` for total, then `Skip`/`Take` for items.

## Optimistic Concurrency (Opt-in)

Only when PRD explicitly requires it. Uses PostgreSQL `xmin` system column.

### Configuration

```csharp
builder.Property<uint>("xmin").HasColumnType("xid").IsRowVersion();
builder.Property<int>("Version").HasDefaultValue(0);
```

### Custom SaveChangesAsync

Auto-increments `Version` when navigations change (forces row update so `xmin` advances):

```csharp
public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
{
    ChangeTracker.DetectChanges();
    foreach (var entry in ChangeTracker.Entries())
    {
        if (entry.State is EntityState.Detached or EntityState.Deleted) continue;
        if (entry.Metadata.FindProperty("Version") is null) continue;
        if (entry.Navigations.Any(n => n.IsModified))
            entry.Property("Version").CurrentValue = (int)entry.Property("Version").CurrentValue! + 1;
    }
    return await base.SaveChangesAsync(cancellationToken);
}
```

## Adding a New Aggregate Checklist

1. `Domain/{Aggregate}/{AggregateId}.cs`
2. `Domain/{Aggregate}/{Aggregate}.cs`
3. `Data/{Aggregate}/{AggregateConfiguration}.cs`
4. `Data/{Aggregate}/ApplicationDbContext{Aggregate}.cs` (partial, implements IRepository)
5. `Data/ApplicationDbContext.cs` — add `: IRepository<Aggregate, AggregateId>` + `ApplyConfiguration`
6. `Data/{Aggregate}/I{Aggregate}Queries.cs` + `DbContext{Aggregate}Queries.cs`
7. Wire `I{Aggregate}Queries` in `Program.cs`
