using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Update;
using Moq;
using NoelleNet.EntityFrameworkCore;
using NoelleNet.ExceptionHandling;

namespace NoelleNet.Uow;

/// <summary>
/// <see cref="UnitOfWork"/> 的单元测试：SaveChangesAsync 转发、取消传播与并发冲突包装
/// </summary>
public class UnitOfWorkTests
{
    #region Constructor

    /// <summary>
    /// 传入 null 的 DbContext 时应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public void Constructor_WithNullDbContext_ShouldThrowArgumentNullException()
    {
        var manager = new Mock<IUnitOfWorkTransactionManager>();

        Assert.Throws<ArgumentNullException>(() => new UnitOfWork(null!, manager.Object));
    }

    /// <summary>
    /// 传入 null 的事务管理器时应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public void Constructor_WithNullTransactionManager_ShouldThrowArgumentNullException()
    {
        var dbContext = new Mock<DbContext>();

        Assert.Throws<ArgumentNullException>(() => new UnitOfWork(dbContext.Object, null!));
    }

    /// <summary>
    /// 事务管理器属性应返回构造时注入的实例
    /// </summary>
    [Fact]
    public void TransactionManager_ShouldReturnInjectedInstance()
    {
        var manager = new Mock<IUnitOfWorkTransactionManager>();
        var sut = new UnitOfWork(new Mock<DbContext>().Object, manager.Object);

        Assert.Same(manager.Object, sut.TransactionManager);
    }

    #endregion

    #region SaveChangesAsync

    /// <summary>
    /// 保存应转发到底层 DbContext 并返回受影响行数
    /// </summary>
    [Fact]
    public async Task SaveChangesAsync_ShouldForwardAndReturnCount()
    {
        var dbContext = new Mock<DbContext>();
        dbContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(5);
        var sut = CreateUnitOfWork(dbContext);

        var result = await sut.SaveChangesAsync();

        Assert.Equal(5, result);
        dbContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// 保存应把取消令牌透传给底层 DbContext
    /// </summary>
    [Fact]
    public async Task SaveChangesAsync_ShouldPassCancellationToken()
    {
        var dbContext = new Mock<DbContext>();
        var sut = CreateUnitOfWork(dbContext);
        using var cts = new CancellationTokenSource();

        await sut.SaveChangesAsync(cts.Token);

        dbContext.Verify(c => c.SaveChangesAsync(cts.Token), Times.Once);
    }

    /// <summary>
    /// 取消异常应原样传播
    /// </summary>
    [Fact]
    public async Task SaveChangesAsync_WhenCancelled_ShouldPropagateOperationCanceledException()
    {
        using var cts = new CancellationTokenSource();
        var dbContext = new Mock<DbContext>();
        dbContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException(cts.Token));
        var sut = CreateUnitOfWork(dbContext);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.SaveChangesAsync(cts.Token));
    }

    /// <summary>
    /// 非并发类的 DbUpdateException 应原样传播，不做包装
    /// </summary>
    [Fact]
    public async Task SaveChangesAsync_WhenDbUpdateException_ShouldPropagate()
    {
        var dbContext = new Mock<DbContext>();
        dbContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateException("save failed"));
        var sut = CreateUnitOfWork(dbContext);

        await Assert.ThrowsAsync<DbUpdateException>(() => sut.SaveChangesAsync());
    }

    /// <summary>
    /// 并发冲突应包装为 NoelleConcurrencyException，并保留原始异常与条目
    /// </summary>
    [Fact]
    public async Task SaveChangesAsync_WhenConcurrencyConflict_ShouldThrowNoelleConcurrencyException()
    {
        var inner = new DbUpdateConcurrencyException("conflict", Array.Empty<IUpdateEntry>());
        var dbContext = new Mock<DbContext>();
        dbContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(inner);
        var sut = CreateUnitOfWork(dbContext);

        var ex = await Assert.ThrowsAsync<NoelleConcurrencyException>(() => sut.SaveChangesAsync());

        Assert.IsAssignableFrom<IConcurrencyException>(ex);
        Assert.IsAssignableFrom<DbUpdateConcurrencyException>(ex);
        Assert.False(ex is IHasHttpStatusCode);
        Assert.Same(inner, ex.InnerException);
        Assert.Empty(ex.Entries);
    }

    #endregion

    private static UnitOfWork CreateUnitOfWork(Mock<DbContext> dbContext)
        => new(dbContext.Object, new Mock<IUnitOfWorkTransactionManager>().Object);
}
