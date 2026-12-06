using Microsoft.EntityFrameworkCore;
using NoelleNet.EntityFrameworkCore;

namespace NoelleNet.Uow;

/// <summary>
/// 基于 EF Core 的 <see cref="IUnitOfWork"/> 默认实现
/// </summary>
public class UnitOfWork : IUnitOfWork
{
    private readonly DbContext _dbContext;
    private readonly IUnitOfWorkTransactionManager _transactionManager;

    public UnitOfWork(DbContext dbContext, IUnitOfWorkTransactionManager transactionManager)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _transactionManager = transactionManager ?? throw new ArgumentNullException(nameof(transactionManager));
    }

    /// <inheritdoc/>
    public IUnitOfWorkTransactionManager TransactionManager => _transactionManager;

    /// <inheritdoc/>
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new NoelleConcurrencyException(ex);
        }
    }
}
