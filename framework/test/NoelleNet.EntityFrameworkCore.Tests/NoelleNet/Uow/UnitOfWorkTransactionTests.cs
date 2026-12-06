using Microsoft.EntityFrameworkCore.Storage;
using Moq;

namespace NoelleNet.Uow;

/// <summary>
/// <see cref="UnitOfWorkTransaction"/> 的单元测试：事务标识、转发、清理回调与释放语义
/// </summary>
public class UnitOfWorkTransactionTests
{
    #region Constructor

    /// <summary>
    /// 传入 null 的事务时应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public void Constructor_WithNullTransaction_ShouldThrowArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new UnitOfWorkTransaction(null!, null));
    }

    /// <summary>
    /// 清理回调允许为 null
    /// </summary>
    [Fact]
    public void Constructor_WithNullClearTransaction_ShouldNotThrow()
    {
        var transaction = CreateTransaction();

        var sut = new UnitOfWorkTransaction(transaction.Object, null);

        Assert.NotNull(sut);
    }

    /// <summary>
    /// 事务标识应取自底层事务并转为字符串
    /// </summary>
    [Fact]
    public void TransactionId_ShouldComeFromUnderlyingTransaction()
    {
        var transactionId = Guid.NewGuid();
        var transaction = CreateTransaction(transactionId);

        var sut = new UnitOfWorkTransaction(transaction.Object, null);

        Assert.Equal(transactionId.ToString(), sut.TransactionId);
    }

    #endregion

    #region Commit

    /// <summary>
    /// 提交应转发到底层事务，并在成功后触发一次清理回调
    /// </summary>
    [Fact]
    public async Task CommitAsync_ShouldForwardAndClearTransaction()
    {
        var transaction = CreateTransaction();
        var cleared = 0;
        var sut = new UnitOfWorkTransaction(transaction.Object, () => cleared++);

        await sut.CommitAsync();

        transaction.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(1, cleared);
    }

    /// <summary>
    /// 提交应把取消令牌透传给底层事务
    /// </summary>
    [Fact]
    public async Task CommitAsync_ShouldPassCancellationToken()
    {
        var transaction = CreateTransaction();
        var sut = new UnitOfWorkTransaction(transaction.Object, null);
        using var cts = new CancellationTokenSource();

        await sut.CommitAsync(cts.Token);

        transaction.Verify(t => t.CommitAsync(cts.Token), Times.Once);
    }

    /// <summary>
    /// 底层提交抛出异常时应原样传播，且不触发清理回调
    /// </summary>
    [Fact]
    public async Task CommitAsync_WhenUnderlyingThrows_ShouldPropagateAndNotClear()
    {
        var transaction = CreateTransaction();
        transaction.Setup(t => t.CommitAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("commit failed"));

        var cleared = 0;
        var sut = new UnitOfWorkTransaction(transaction.Object, () => cleared++);

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.CommitAsync());

        Assert.Equal(0, cleared);
    }

    /// <summary>
    /// 提交不应释放底层事务：释放责任在调用方
    /// </summary>
    [Fact]
    public async Task CommitAsync_ShouldNotDisposeUnderlyingTransaction()
    {
        var transaction = CreateTransaction();
        var sut = new UnitOfWorkTransaction(transaction.Object, null);

        await sut.CommitAsync();

        transaction.Verify(t => t.Dispose(), Times.Never);
        transaction.Verify(t => t.DisposeAsync(), Times.Never);
    }

    /// <summary>
    /// 不做幂等防护：重复提交会再次转发到底层事务
    /// </summary>
    [Fact]
    public async Task CommitAsync_CalledTwice_ShouldForwardToUnderlyingTwice()
    {
        var transaction = CreateTransaction();
        var sut = new UnitOfWorkTransaction(transaction.Object, null);

        await sut.CommitAsync();
        await sut.CommitAsync();

        transaction.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    #endregion

    #region Rollback

    /// <summary>
    /// 回滚应转发到底层事务，并在成功后触发一次清理回调
    /// </summary>
    [Fact]
    public async Task RollbackAsync_ShouldForwardAndClearTransaction()
    {
        var transaction = CreateTransaction();
        var cleared = 0;
        var sut = new UnitOfWorkTransaction(transaction.Object, () => cleared++);

        await sut.RollbackAsync();

        transaction.Verify(t => t.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(1, cleared);
    }

    /// <summary>
    /// 回滚应把取消令牌透传给底层事务
    /// </summary>
    [Fact]
    public async Task RollbackAsync_ShouldPassCancellationToken()
    {
        var transaction = CreateTransaction();
        var sut = new UnitOfWorkTransaction(transaction.Object, null);
        using var cts = new CancellationTokenSource();

        await sut.RollbackAsync(cts.Token);

        transaction.Verify(t => t.RollbackAsync(cts.Token), Times.Once);
    }

    /// <summary>
    /// 底层回滚抛出异常时应原样传播，且不触发清理回调
    /// </summary>
    [Fact]
    public async Task RollbackAsync_WhenUnderlyingThrows_ShouldPropagateAndNotClear()
    {
        var transaction = CreateTransaction();
        transaction.Setup(t => t.RollbackAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("rollback failed"));

        var cleared = 0;
        var sut = new UnitOfWorkTransaction(transaction.Object, () => cleared++);

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.RollbackAsync());

        Assert.Equal(0, cleared);
    }

    #endregion

    #region Dispose

    /// <summary>
    /// 释放应释放底层事务并触发一次清理回调
    /// </summary>
    [Fact]
    public void Dispose_ShouldDisposeUnderlyingAndClearTransaction()
    {
        var transaction = CreateTransaction();
        var cleared = 0;
        var sut = new UnitOfWorkTransaction(transaction.Object, () => cleared++);

        sut.Dispose();

        transaction.Verify(t => t.Dispose(), Times.Once);
        Assert.Equal(1, cleared);
    }

    /// <summary>
    /// 重复释放只应释放一次
    /// </summary>
    [Fact]
    public void Dispose_CalledTwice_ShouldDisposeUnderlyingOnce()
    {
        var transaction = CreateTransaction();
        var cleared = 0;
        var sut = new UnitOfWorkTransaction(transaction.Object, () => cleared++);

        sut.Dispose();
        sut.Dispose();

        transaction.Verify(t => t.Dispose(), Times.Once);
        Assert.Equal(1, cleared);
    }

    /// <summary>
    /// 异步释放应异步释放底层事务并触发一次清理回调
    /// </summary>
    [Fact]
    public async Task DisposeAsync_ShouldDisposeUnderlyingAndClearTransaction()
    {
        var transaction = CreateTransaction();
        var cleared = 0;
        var sut = new UnitOfWorkTransaction(transaction.Object, () => cleared++);

        await sut.DisposeAsync();

        transaction.Verify(t => t.DisposeAsync(), Times.Once);
        Assert.Equal(1, cleared);
    }

    /// <summary>
    /// 同步释放后异步释放不应再次释放底层事务（共享释放标记）
    /// </summary>
    [Fact]
    public async Task DisposeThenDisposeAsync_ShouldDisposeUnderlyingOnce()
    {
        var transaction = CreateTransaction();
        var sut = new UnitOfWorkTransaction(transaction.Object, null);

        sut.Dispose();
        await sut.DisposeAsync();

        transaction.Verify(t => t.Dispose(), Times.Once);
        transaction.Verify(t => t.DisposeAsync(), Times.Never);
    }

    /// <summary>
    /// 清理回调为 null 时释放不应抛异常
    /// </summary>
    [Fact]
    public void Dispose_WithNullClearTransaction_ShouldNotThrow()
    {
        var transaction = CreateTransaction();
        var sut = new UnitOfWorkTransaction(transaction.Object, null);

        var exception = Record.Exception(sut.Dispose);

        Assert.Null(exception);
    }

    #endregion

    private static Mock<IDbContextTransaction> CreateTransaction(Guid? transactionId = null)
    {
        var transaction = new Mock<IDbContextTransaction>();
        transaction.SetupGet(t => t.TransactionId).Returns(transactionId ?? Guid.NewGuid());
        return transaction;
    }
}
