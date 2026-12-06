namespace NoelleNet.Uow;

/// <summary>
/// 创建和管理当前事务
/// </summary>
public interface IUnitOfWorkTransactionManager
{
    /// <summary>
    /// 当前事务
    /// </summary>
    IUnitOfWorkTransaction? CurrentTransaction { get; }

    /// <summary>
    /// 开启一个新的事务
    /// </summary>
    /// <param name="cancellationToken">传播取消操作的通知</param>
    /// <returns></returns>
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 提交对当前事务中数据库所做的所有更改
    /// </summary>
    /// <param name="cancellationToken">传播取消操作的通知</param>
    /// <returns></returns>
    Task CommitTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 放弃对当前事务中数据库所做的所有更改
    /// </summary>
    /// <param name="cancellationToken">传播取消操作的通知</param>
    /// <returns></returns>
    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
}
