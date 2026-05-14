namespace MyApp.Data;

public interface IUnitOfWork
{
    IRepository<TAggregate, TKey> GetRepository<TAggregate, TKey>() where TAggregate : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    // No Rollback: DbContext uses optimistic concurrency and short-lived transactions.
    // The DI scope lifetime handles cleanup automatically.
}
