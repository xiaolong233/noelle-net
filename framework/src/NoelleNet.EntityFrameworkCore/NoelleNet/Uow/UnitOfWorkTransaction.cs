using Microsoft.EntityFrameworkCore.Storage;

namespace NoelleNet.Uow;

/// <summary>
/// 基于 EF Core 的 <see cref="IUnitOfWorkTransaction"/> 默认实现
/// </summary>
public class UnitOfWorkTransaction : IUnitOfWorkTransaction
{
    private readonly IDbContextTransaction _transaction;
    private readonly string _transactionId;
    private readonly Action? _clearTransaction;
    private bool _disposed;

    public UnitOfWorkTransaction(IDbContextTransaction transaction, Action? clearTransaction)
    {
        _transaction = transaction ?? throw new ArgumentNullException(nameof(transaction));
        _transactionId = transaction.TransactionId.ToString();
        _clearTransaction = clearTransaction;
    }

    /// <inheritdoc/>
    public string TransactionId => _transactionId;

    /// <inheritdoc/>
    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        await _transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        ClearTransaction();
    }

    /// <inheritdoc/>
    public async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        await _transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);

        ClearTransaction();
    }

    /// <inheritdoc/>
    public virtual void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        _transaction.Dispose();

        ClearTransaction();

        GC.SuppressFinalize(this);
    }

    /// <inheritdoc/>
    public virtual async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;

        await _transaction.DisposeAsync().ConfigureAwait(false);

        ClearTransaction();

        GC.SuppressFinalize(this);
    }

    private void ClearTransaction()
    {
        _clearTransaction?.Invoke();
    }
}
