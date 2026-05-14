namespace MyApp.Data;

public interface IRepository<TAggregate, TKey>
{
    Task<TAggregate?> TryFindAsync(TKey id, CancellationToken cancellationToken = default);

    void Add(TAggregate aggregate);

    // No Update: EF change-tracking handles mutations after TryFindAsync.

    void Delete(TAggregate aggregate);

    // Default implementation so individual aggregate partial files don't need to repeat it.
    async Task DeleteAsync(TKey id, CancellationToken cancellationToken = default)
    {
        var aggregate = await TryFindAsync(id, cancellationToken)
            ?? throw new ArgumentException("Key not found", nameof(id));
        Delete(aggregate);
    }
}
