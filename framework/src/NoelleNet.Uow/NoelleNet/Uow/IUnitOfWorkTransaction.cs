namespace NoelleNet.Uow;

/// <summary>
/// 针对工作单元的事务
/// </summary>
public interface IUnitOfWorkTransaction : IDisposable, IAsyncDisposable
{
    /// <summary>
    /// 事务标识
    /// </summary>
    string TransactionId { get; }

    /// <summary>
    /// 提交对当前事务中数据库所做的所有更改
    /// </summary>
    /// <param name="cancellationToken">传播取消操作的通知</param>
    /// <returns></returns>
    Task CommitAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 放弃对当前事务中数据库所做的所有更改
    /// </summary>
    /// <param name="cancellationToken">传播取消操作的通知</param>
    /// <returns></returns>
    Task RollbackAsync(CancellationToken cancellationToken = default);
}
