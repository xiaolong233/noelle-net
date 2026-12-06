using DotNetCore.CAP;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;

namespace NoelleNet.Uow;

/// <summary>
/// 支持 CAP 事务发布消息的 <see cref="IUnitOfWorkTransactionManager"/> 实现
/// </summary>
public class NoelleCapTransactionManager : UnitOfWorkTransactionManager
{
    private readonly ICapPublisher _capPublisher;

    public NoelleCapTransactionManager(DbContext dbContext, ICapPublisher capPublisher) : base(dbContext)
    {
        _capPublisher = capPublisher ?? throw new ArgumentNullException(nameof(capPublisher));
    }

    protected override Task<IDbContextTransaction> CreateDbContextTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(DbContext.Database.BeginTransaction(isolationLevel, _capPublisher, false));
    }
}
