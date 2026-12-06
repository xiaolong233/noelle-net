using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using System.Data;

namespace NoelleNet.Uow;

/// <summary>
/// <see cref="UnitOfWorkTransactionManager"/> 的单元测试：事务生命周期、防重入、基线与失败状态
/// </summary>
public class UnitOfWorkTransactionManagerTests
{
    #region Constructor / Initial state

    /// <summary>
    /// 传入 null 的 DbContext 时应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public void Constructor_WithNullDbContext_ShouldThrowArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new TestUnitOfWorkTransactionManager(null!, () => CreateTransaction().Object));
    }

    /// <summary>
    /// 初始状态不应存在当前事务
    /// </summary>
    [Fact]
    public void InitialState_ShouldHaveNoCurrentTransaction()
    {
        var manager = CreateManager(out _);

        Assert.Null(manager.CurrentTransaction);
    }

    #endregion

    #region Begin

    /// <summary>
    /// 开启事务后应返回事务实例，并且与 CurrentTransaction 是同一个引用
    /// </summary>
    [Fact]
    public async Task BeginTransactionAsync_ShouldExposeCurrentTransaction()
    {
        var manager = CreateManager(out _);

        var transaction = await manager.BeginTransactionAsync();

        Assert.NotNull(transaction);
        Assert.Same(transaction, manager.CurrentTransaction);
        Assert.False(string.IsNullOrWhiteSpace(transaction.TransactionId));
    }

    /// <summary>
    /// 未指定隔离级别时应把 IsolationLevel.Unspecified 交给底层，由数据库决定默认级别
    /// </summary>
    [Fact]
    public async Task BeginTransactionAsync_ShouldUseUnspecifiedIsolationLevel()
    {
        var manager = CreateManager(out _);

        await manager.BeginTransactionAsync();

        var call = Assert.Single(manager.Calls);
        Assert.Equal(IsolationLevel.Unspecified, call.IsolationLevel);
    }

    /// <summary>
    /// 开启事务应把取消令牌透传给底层
    /// </summary>
    [Fact]
    public async Task BeginTransactionAsync_ShouldPassCancellationToken()
    {
        var manager = CreateManager(out _);
        using var cts = new CancellationTokenSource();

        await manager.BeginTransactionAsync(cts.Token);

        var call = Assert.Single(manager.Calls);
        Assert.Equal(cts.Token, call.CancellationToken);
    }

    /// <summary>
    /// 已存在活动事务时重复开启应抛出 InvalidOperationException，且不再创建底层事务
    /// </summary>
    [Fact]
    public async Task BeginTransactionAsync_WhenTransactionAlreadyActive_ShouldThrowAndNotCreateAnother()
    {
        var manager = CreateManager(out _);
        var transaction = await manager.BeginTransactionAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.BeginTransactionAsync());

        Assert.Single(manager.Calls);
        Assert.Same(transaction, manager.CurrentTransaction);
    }

    /// <summary>
    /// 创建底层事务失败时应保持无事务状态，之后仍能正常开启
    /// </summary>
    [Fact]
    public async Task BeginTransactionAsync_WhenCreateTransactionThrows_ShouldLeaveStateClean()
    {
        var manager = CreateManager(out _);
        manager.CreateException = new InvalidOperationException("create failed");

        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.BeginTransactionAsync());
        Assert.Null(manager.CurrentTransaction);

        manager.CreateException = null;
        await manager.BeginTransactionAsync();

        Assert.Equal(2, manager.Calls.Count);
        Assert.NotNull(manager.CurrentTransaction);
    }

    #endregion

    #region Commit / Rollback

    /// <summary>
    /// 没有活动事务时提交应抛出 InvalidOperationException
    /// </summary>
    [Fact]
    public async Task CommitTransactionAsync_WhenNoCurrentTransaction_ShouldThrow()
    {
        var manager = CreateManager(out _);

        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.CommitTransactionAsync());
    }

    /// <summary>
    /// 没有活动事务时回滚应抛出 InvalidOperationException
    /// </summary>
    [Fact]
    public async Task RollbackTransactionAsync_WhenNoCurrentTransaction_ShouldThrow()
    {
        var manager = CreateManager(out _);

        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.RollbackTransactionAsync());
    }

    /// <summary>
    /// 提交应转发到底层事务并清空当前事务
    /// </summary>
    [Fact]
    public async Task CommitTransactionAsync_ShouldCommitUnderlyingAndClearCurrentTransaction()
    {
        var manager = CreateManager(out var underlying);
        await manager.BeginTransactionAsync();

        await manager.CommitTransactionAsync();

        underlying.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
        Assert.Null(manager.CurrentTransaction);
    }

    /// <summary>
    /// 回滚应转发到底层事务并清空当前事务
    /// </summary>
    [Fact]
    public async Task RollbackTransactionAsync_ShouldRollbackUnderlyingAndClearCurrentTransaction()
    {
        var manager = CreateManager(out var underlying);
        await manager.BeginTransactionAsync();

        await manager.RollbackTransactionAsync();

        underlying.Verify(t => t.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
        Assert.Null(manager.CurrentTransaction);
    }

    /// <summary>
    /// 提交后应允许开启新事务
    /// </summary>
    [Fact]
    public async Task BeginTransactionAsync_AfterCommit_ShouldAllowNewTransaction()
    {
        var manager = CreateManager(out _);
        await manager.BeginTransactionAsync();
        await manager.CommitTransactionAsync();

        await manager.BeginTransactionAsync();

        Assert.NotNull(manager.CurrentTransaction);
        Assert.Equal(2, manager.Calls.Count);
    }

    /// <summary>
    /// 管理器级提交只负责提交，不释放事务对象；释放仍由持有事务的调用方完成
    /// </summary>
    [Fact]
    public async Task CommitTransactionAsync_ShouldNotDisposeTransaction()
    {
        var manager = CreateManager(out var underlying);
        var transaction = await manager.BeginTransactionAsync();

        await manager.CommitTransactionAsync();

        underlying.Verify(t => t.Dispose(), Times.Never);
        underlying.Verify(t => t.DisposeAsync(), Times.Never);

        transaction.Dispose();

        underlying.Verify(t => t.Dispose(), Times.Once);
    }

    /// <summary>
    /// 提交失败时应保留当前事务，便于调用方补救，释放后再清空
    /// </summary>
    [Fact]
    public async Task CommitTransactionAsync_WhenCommitThrows_ShouldKeepCurrentTransaction()
    {
        var manager = CreateManager(out var underlying);
        underlying.Setup(t => t.CommitAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("commit failed"));
        var transaction = await manager.BeginTransactionAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.CommitTransactionAsync());

        Assert.Same(transaction, manager.CurrentTransaction);

        transaction.Dispose();

        Assert.Null(manager.CurrentTransaction);
    }

    /// <summary>
    /// 回滚失败时应保留当前事务，释放后再清空
    /// </summary>
    [Fact]
    public async Task RollbackTransactionAsync_WhenRollbackThrows_ShouldKeepCurrentTransaction()
    {
        var manager = CreateManager(out var underlying);
        underlying.Setup(t => t.RollbackAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("rollback failed"));
        var transaction = await manager.BeginTransactionAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.RollbackTransactionAsync());

        Assert.Same(transaction, manager.CurrentTransaction);

        transaction.Dispose();

        Assert.Null(manager.CurrentTransaction);
    }

    #endregion

    #region Dispose

    /// <summary>
    /// 释放事务对象会清空管理器中的当前事务
    /// </summary>
    [Fact]
    public async Task DisposeTransaction_ShouldClearCurrentTransaction()
    {
        var manager = CreateManager(out _);
        var transaction = await manager.BeginTransactionAsync();
        Assert.NotNull(manager.CurrentTransaction);

        transaction.Dispose();

        Assert.Null(manager.CurrentTransaction);
    }

    #endregion

    private static Mock<IDbContextTransaction> CreateTransaction(Guid? transactionId = null)
    {
        var transaction = new Mock<IDbContextTransaction>();
        transaction.SetupGet(t => t.TransactionId).Returns(transactionId ?? Guid.NewGuid());
        return transaction;
    }

    private static TestUnitOfWorkTransactionManager CreateManager(out Mock<IDbContextTransaction> underlying)
    {
        var transaction = CreateTransaction();
        underlying = transaction;
        return new TestUnitOfWorkTransactionManager(new Mock<DbContext>().Object, () => transaction.Object);
    }

    /// <summary>
    /// 记录调用参数、返回可控底层事务的事务管理器替身
    /// </summary>
    private sealed class TestUnitOfWorkTransactionManager : UnitOfWorkTransactionManager
    {
        private readonly Func<IDbContextTransaction> _createTransaction;

        public TestUnitOfWorkTransactionManager(DbContext dbContext, Func<IDbContextTransaction> createTransaction)
            : base(dbContext)
        {
            _createTransaction = createTransaction;
        }

        public List<(IsolationLevel IsolationLevel, CancellationToken CancellationToken)> Calls { get; } = [];

        public Exception? CreateException { get; set; }

        protected override Task<IDbContextTransaction> CreateDbContextTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken = default)
        {
            Calls.Add((isolationLevel, cancellationToken));

            if (CreateException is not null)
                throw CreateException;

            return Task.FromResult(_createTransaction());
        }
    }
}
