using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;

namespace NoelleNet.Uow;

/// <summary>
/// 基于 EF Core 的 <see cref="IUnitOfWorkTransactionManager"/> 默认实现
/// </summary>
public class UnitOfWorkTransactionManager : IUnitOfWorkTransactionManager
{
    private readonly DbContext _dbContext;
    private UnitOfWorkTransaction? _currentTransaction;

    public UnitOfWorkTransactionManager(DbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    protected DbContext DbContext => _dbContext;

    /// <inheritdoc/>
    public IUnitOfWorkTransaction? CurrentTransaction => _currentTransaction;

    /// <inheritdoc/>
    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction is not null)
        {
            throw new InvalidOperationException("当前已经存在活动的事务，无法开始新的事务");
        }

        var transaction = await CreateDbContextTransactionAsync(IsolationLevel.Unspecified, cancellationToken).ConfigureAwait(false);
        _currentTransaction = new UnitOfWorkTransaction(transaction, ClearTransaction);

        return _currentTransaction;
    }

    protected virtual Task<IDbContextTransaction> CreateDbContextTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken = default)
    {
        return DbContext.Database.BeginTransactionAsync(isolationLevel, cancellationToken);
    }

    /// <inheritdoc/>
    public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction is null)
        {
            throw new InvalidOperationException("当前没有活动的事务");
        }

        return _currentTransaction.CommitAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction is null)
        {
            throw new InvalidOperationException("当前没有活动的事务");
        }

        return _currentTransaction.RollbackAsync(cancellationToken);
    }

    private void ClearTransaction()
    {
        _currentTransaction = null;
    }
}
