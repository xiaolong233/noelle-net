using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using NoelleNet.Logging;
using NoelleNet.Uow;
using NoelleNet.Validation;
using System.ComponentModel.DataAnnotations;

namespace NoelleNet.Extensions.MediatR;

/// <summary>
/// <see cref="NoelleTransactionBehavior{TRequest, TResponse}"/> 的单元测试
/// </summary>
public class NoelleTransactionBehaviorTests : IDisposable
{
    private readonly DbContext _dbContext = CreateDbContext();

    /// <summary>
    /// 释放测试用 DbContext
    /// </summary>
    public void Dispose()
    {
        _dbContext.Dispose();
        GC.SuppressFinalize(this);
    }

    #region Constructor

    /// <summary>
    /// 传入 null 的 ILogger 时应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public void Constructor_WithNullLogger_ShouldThrowArgumentNullException()
    {
        using var dbContext = CreateDbContext();
        var uow = new Mock<IUnitOfWork>();

        Assert.Throws<ArgumentNullException>(
            () => new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(null!, dbContext, uow.Object));
    }

    /// <summary>
    /// 传入 null 的 DbContext 时应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public void Constructor_WithNullDbContext_ShouldThrowArgumentNullException()
    {
        var logger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        var uow = new Mock<IUnitOfWork>();

        Assert.Throws<ArgumentNullException>(
            () => new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(logger.Object, null!, uow.Object));
    }

    /// <summary>
    /// 传入 null 的 IUnitOfWork 时应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public void Constructor_WithNullUnitOfWork_ShouldThrowArgumentNullException()
    {
        var logger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();

        Assert.Throws<ArgumentNullException>(
            () => new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(logger.Object, dbContext, null!));
    }

    #endregion

    #region Interface

    /// <summary>
    /// 应实现 IPipelineBehavior&lt;,&gt;
    /// </summary>
    [Fact]
    public void ShouldImplementIPipelineBehavior()
    {
        var behavior = CreateBehavior(new Mock<IUnitOfWork>().Object, out _);

        Assert.IsAssignableFrom<IPipelineBehavior<TestTransactionRequest, TestTransactionResponse>>(behavior);
    }

    /// <summary>
    /// 值类型响应时应实现精确闭合的 IPipelineBehavior&lt;,&gt;，
    /// 保证 MediatR 按精确泛型解析时行为不会被静默跳过
    /// </summary>
    [Fact]
    public void ShouldImplementIPipelineBehaviorForValueTypeResponse()
    {
        var logger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, int>>>();
        using var dbContext = CreateDbContext();

        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, int>(logger.Object, dbContext, new Mock<IUnitOfWork>().Object);

        Assert.IsAssignableFrom<IPipelineBehavior<TestTransactionRequest, int>>(behavior);
    }

    #endregion

    #region Handle - 复用外层事务

    /// <summary>
    /// 已存在当前事务时应直接复用，不再开启、保存或提交
    /// </summary>
    [Fact]
    public async Task Handle_WhenCurrentTransactionExists_ShouldReuseAndSkipTransactionFlow()
    {
        var transactionId = Guid.NewGuid().ToString();
        var current = CreateTransaction(transactionId);
        var manager = CreateTransactionManager(current, current.Object);
        var uow = CreateUnitOfWork(manager);
        var behavior = CreateBehavior(uow.Object, out var logger);

        var expected = new TestTransactionResponse { Success = true };
        var nextCalled = false;

        var response = await behavior.Handle(
            new TestTransactionRequest { Id = 1 },
            _ =>
            {
                nextCalled = true;
                return Task.FromResult(expected);
            },
            CancellationToken.None);

        Assert.True(nextCalled);
        Assert.Same(expected, response);
        manager.Verify(m => m.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        current.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
        current.Verify(t => t.RollbackAsync(It.IsAny<CancellationToken>()), Times.Never);
        VerifyLog(logger, LogLevel.Information, "复用外层事务", Times.Once);
        VerifyLog(logger, LogLevel.Information, transactionId, Times.Once);
    }

    #endregion

    #region Handle - 正常流程

    /// <summary>
    /// 正常流程应依次执行：开启事务 → next → 保存变更 → 提交 → 释放事务
    /// </summary>
    [Fact]
    public async Task Handle_ShouldBeginSaveChangesAndCommitInOrder()
    {
        var transaction = CreateTransaction(Guid.NewGuid().ToString());
        var manager = CreateTransactionManager(transaction);
        var uow = CreateUnitOfWork(manager);
        var behavior = CreateBehavior(uow.Object, out _);

        var order = new List<string>();
        manager.Setup(m => m.BeginTransactionAsync(It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("begin"))
            .ReturnsAsync(transaction.Object);
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("save"))
            .ReturnsAsync(1);
        transaction.Setup(t => t.CommitAsync(It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("commit"))
            .Returns(Task.CompletedTask);
        transaction.Setup(t => t.Dispose()).Callback(() => order.Add("dispose"));

        var expected = new TestTransactionResponse { Success = true };
        var response = await behavior.Handle(
            new TestTransactionRequest { Id = 42 },
            _ =>
            {
                order.Add("next");
                return Task.FromResult(expected);
            },
            CancellationToken.None);

        Assert.Same(expected, response);
        Assert.Equal(new[] { "begin", "next", "save", "commit", "dispose" }, order);
        transaction.Verify(t => t.RollbackAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// 值类型响应时应正常执行事务流程并返回响应值
    /// </summary>
    [Fact]
    public async Task Handle_WithValueTypeResponse_ShouldExecuteTransactionAndReturnValue()
    {
        var transaction = CreateTransaction(Guid.NewGuid().ToString());
        var manager = CreateTransactionManager(transaction);
        var uow = CreateUnitOfWork(manager);
        var logger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, int>>>();
        using var dbContext = CreateDbContext();
        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, int>(logger.Object, dbContext, uow.Object);

        var response = await behavior.Handle(
            new TestTransactionRequest { Id = 1 },
            _ => Task.FromResult(42),
            CancellationToken.None);

        Assert.Equal(42, response);
        manager.Verify(m => m.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        transaction.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// 事务对象应通过 using 同步释放一次，且不调用异步释放
    /// </summary>
    [Fact]
    public async Task Handle_ShouldDisposeTransactionExactlyOnce()
    {
        var transaction = CreateTransaction(Guid.NewGuid().ToString());
        var manager = CreateTransactionManager(transaction);
        var uow = CreateUnitOfWork(manager);
        var behavior = CreateBehavior(uow.Object, out _);

        await behavior.Handle(
            new TestTransactionRequest { Id = 1 },
            _ => Task.FromResult(new TestTransactionResponse { Success = true }),
            CancellationToken.None);

        transaction.Verify(t => t.Dispose(), Times.Once);
        transaction.Verify(t => t.DisposeAsync(), Times.Never);
    }

    /// <summary>
    /// next 返回 null 响应时应正常提交
    /// </summary>
    [Fact]
    public async Task Handle_WhenNextReturnsNull_ShouldStillCommit()
    {
        var transaction = CreateTransaction(Guid.NewGuid().ToString());
        var manager = CreateTransactionManager(transaction);
        var uow = CreateUnitOfWork(manager);
        var behavior = CreateBehavior(uow.Object, out _);

        var response = await behavior.Handle(
            new TestTransactionRequest { Id = 7 },
            _ => Task.FromResult<TestTransactionResponse>(null!),
            CancellationToken.None);

        Assert.Null(response);
        transaction.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Handle - 异常

    /// <summary>
    /// next 抛出异常时应回滚并原样重抛，且不保存、不提交
    /// </summary>
    [Fact]
    public async Task Handle_WhenNextThrows_ShouldRollbackAndRethrow()
    {
        var transaction = CreateTransaction(Guid.NewGuid().ToString());
        var manager = CreateTransactionManager(transaction);
        var uow = CreateUnitOfWork(manager);
        var behavior = CreateBehavior(uow.Object, out _);
        transaction.Setup(t => t.RollbackAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => behavior.Handle(
                new TestTransactionRequest { Id = 500 },
                _ => throw new InvalidOperationException("handler failed"),
                CancellationToken.None));

        Assert.Equal("handler failed", exception.Message);
        transaction.Verify(t => t.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
        transaction.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        transaction.Verify(t => t.Dispose(), Times.Once);
    }

    /// <summary>
    /// 保存变更抛出异常时应回滚并原样重抛，且不提交
    /// </summary>
    [Fact]
    public async Task Handle_WhenSaveChangesThrows_ShouldRollbackAndRethrow()
    {
        var transaction = CreateTransaction(Guid.NewGuid().ToString());
        var manager = CreateTransactionManager(transaction);
        var uow = CreateUnitOfWork(manager);
        var behavior = CreateBehavior(uow.Object, out _);
        transaction.Setup(t => t.RollbackAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("save failed"));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => behavior.Handle(
                new TestTransactionRequest { Id = 1 },
                _ => Task.FromResult(new TestTransactionResponse { Success = true }),
                CancellationToken.None));

        Assert.Equal("save failed", exception.Message);
        transaction.Verify(t => t.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
        transaction.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// 提交抛出异常时应尝试回滚并原样重抛
    /// </summary>
    [Fact]
    public async Task Handle_WhenCommitThrows_ShouldAttemptRollbackAndRethrow()
    {
        var transaction = CreateTransaction(Guid.NewGuid().ToString());
        var manager = CreateTransactionManager(transaction);
        var uow = CreateUnitOfWork(manager);
        var behavior = CreateBehavior(uow.Object, out _);
        transaction.Setup(t => t.CommitAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("commit failed"));
        transaction.Setup(t => t.RollbackAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => behavior.Handle(
                new TestTransactionRequest { Id = 1 },
                _ => Task.FromResult(new TestTransactionResponse { Success = true }),
                CancellationToken.None));

        Assert.Equal("commit failed", exception.Message);
        transaction.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
        transaction.Verify(t => t.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// 回滚本身失败时应吞掉回滚异常、保留原异常，并记录错误日志
    /// </summary>
    [Fact]
    public async Task Handle_WhenRollbackThrows_ShouldRethrowOriginalAndLogError()
    {
        var transaction = CreateTransaction(Guid.NewGuid().ToString());
        var manager = CreateTransactionManager(transaction);
        var uow = CreateUnitOfWork(manager);
        var behavior = CreateBehavior(uow.Object, out var logger);
        transaction.Setup(t => t.RollbackAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("rollback failed"));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => behavior.Handle(
                new TestTransactionRequest { Id = 1 },
                _ => throw new InvalidOperationException("handler failed"),
                CancellationToken.None));

        Assert.Equal("handler failed", exception.Message);
        transaction.Verify(t => t.Dispose(), Times.Once);
        VerifyLog(logger, LogLevel.Error, "事务回滚失败", Times.Once);
    }

    #endregion

    #region Handle - 取消令牌

    /// <summary>
    /// 取消令牌应依次透传给开启事务、next、保存变更与提交
    /// </summary>
    [Fact]
    public async Task Handle_ShouldForwardCancellationTokenToAllSteps()
    {
        var transaction = CreateTransaction(Guid.NewGuid().ToString());
        var manager = CreateTransactionManager(transaction);
        var uow = CreateUnitOfWork(manager);
        var behavior = CreateBehavior(uow.Object, out _);
        using var cts = new CancellationTokenSource();

        CancellationToken nextToken = default;
        await behavior.Handle(
            new TestTransactionRequest { Id = 1 },
            token =>
            {
                nextToken = token;
                return Task.FromResult(new TestTransactionResponse { Success = true });
            },
            cts.Token);

        Assert.Equal(cts.Token, nextToken);
        manager.Verify(m => m.BeginTransactionAsync(cts.Token), Times.Once);
        uow.Verify(u => u.SaveChangesAsync(cts.Token), Times.Once);
        transaction.Verify(t => t.CommitAsync(cts.Token), Times.Once);
    }

    /// <summary>
    /// 失败回滚时应使用 CancellationToken.None，避免已取消的令牌阻断回滚
    /// </summary>
    [Fact]
    public async Task Handle_WhenFailing_ShouldRollbackWithNoneToken()
    {
        var transaction = CreateTransaction(Guid.NewGuid().ToString());
        var manager = CreateTransactionManager(transaction);
        var uow = CreateUnitOfWork(manager);
        var behavior = CreateBehavior(uow.Object, out _);
        using var cts = new CancellationTokenSource();
        transaction.Setup(t => t.RollbackAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => behavior.Handle(
                new TestTransactionRequest { Id = 1 },
                _ => throw new OperationCanceledException(cts.Token),
                cts.Token));

        transaction.Verify(t => t.RollbackAsync(CancellationToken.None), Times.Once);
    }

    #endregion

    #region Handle - 失败日志级别

    /// <summary>
    /// 业务异常实现了 IHasLogLevel（默认 Warning），应按其声明的级别记录
    /// </summary>
    [Fact]
    public async Task Handle_WhenBusinessExceptionThrows_ShouldLogWarning()
    {
        var logger = await HandleFailingAsync<TestTransactionResponse>(new BusinessException("E1", "业务失败"));

        VerifyFailureLog(logger, LogLevel.Warning);
    }

    /// <summary>
    /// 异常自带的 LogLevel 应优先于接口约定
    /// </summary>
    [Fact]
    public async Task Handle_WhenExceptionHasLogLevel_ShouldUseItsOwnLevel()
    {
        var logger = await HandleFailingAsync<TestTransactionResponse>(
            new BusinessException("E2", "业务失败", logLevel: LogLevel.Critical));

        VerifyFailureLog(logger, LogLevel.Critical);
    }

    /// <summary>
    /// 模型验证结果异常（IHasValidationResults）属于可预期情况，应按 Information 记录
    /// </summary>
    [Fact]
    public async Task Handle_WhenValidationResultsExceptionThrows_ShouldLogInformation()
    {
        var logger = await HandleFailingAsync<TestTransactionResponse>(new TestValidationResultsException());

        VerifyFailureLog(logger, LogLevel.Information);
    }

    /// <summary>
    /// DataAnnotations 验证异常应按 Information 记录
    /// </summary>
    [Fact]
    public async Task Handle_WhenValidationExceptionThrows_ShouldLogInformation()
    {
        var logger = await HandleFailingAsync<TestTransactionResponse>(new ValidationException("invalid"));

        VerifyFailureLog(logger, LogLevel.Information);
    }

    /// <summary>
    /// 客户端取消属于可预期情况，应记录 Debug
    /// </summary>
    [Fact]
    public async Task Handle_WhenOperationCanceled_ShouldLogDebug()
    {
        var logger = await HandleFailingAsync<TestTransactionResponse>(new OperationCanceledException());

        VerifyFailureLog(logger, LogLevel.Debug);
    }

    /// <summary>
    /// 超时导致的取消应记录 Warning
    /// </summary>
    [Fact]
    public async Task Handle_WhenOperationCanceledByTimeout_ShouldLogWarning()
    {
        var logger = await HandleFailingAsync<TestTransactionResponse>(
            new OperationCanceledException("timeout", new TimeoutException()));

        VerifyFailureLog(logger, LogLevel.Warning);
    }

    /// <summary>
    /// 并发冲突应记录 Warning
    /// </summary>
    [Fact]
    public async Task Handle_WhenConcurrencyExceptionThrows_ShouldLogWarning()
    {
        var logger = await HandleFailingAsync<TestTransactionResponse>(new TestConcurrencyException());

        VerifyFailureLog(logger, LogLevel.Warning);
    }

    /// <summary>
    /// 未分类异常应记录 Error
    /// </summary>
    [Fact]
    public async Task Handle_WhenUnexpectedExceptionThrows_ShouldLogError()
    {
        var logger = await HandleFailingAsync<TestTransactionResponse>(new InvalidOperationException("boom"));

        VerifyFailureLog(logger, LogLevel.Error);
    }

    #endregion

    #region Helpers

    private NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse> CreateBehavior(
        IUnitOfWork unitOfWork,
        out Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>> logger)
    {
        logger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        return new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(logger.Object, _dbContext, unitOfWork);
    }

    /// <summary>
    /// 走一次带异常的事务流程，并返回按预期配置好的日志记录器替身
    /// </summary>
    private static async Task<Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TResponse>>>> HandleFailingAsync<TResponse>(
        Exception exception)
    {
        var transaction = CreateTransaction(Guid.NewGuid().ToString());
        transaction.Setup(t => t.RollbackAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var manager = CreateTransactionManager(transaction);
        var uow = CreateUnitOfWork(manager);
        var logger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TResponse>>>();
        using var dbContext = CreateDbContext();
        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, TResponse>(logger.Object, dbContext, uow.Object);

        await Assert.ThrowsAnyAsync<Exception>(
            () => behavior.Handle(new TestTransactionRequest(), _ => throw exception, CancellationToken.None));

        transaction.Verify(t => t.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
        return logger;
    }

    private static void VerifyFailureLog<TResponse>(
        Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TResponse>>> logger,
        LogLevel expectedLevel)
        => VerifyLog(logger, expectedLevel, "事务异常", Times.Once);

    private static void VerifyLog<TResponse>(
        Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TResponse>>> logger,
        LogLevel level,
        string expectedText,
        Func<Times> times)
    {
        logger.Verify(
            x => x.Log(
                level,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) => (state.ToString() ?? string.Empty).Contains(expectedText)),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            times);
    }

    private static Mock<IUnitOfWorkTransaction> CreateTransaction(string transactionId)
    {
        var transaction = new Mock<IUnitOfWorkTransaction>();
        transaction.SetupGet(t => t.TransactionId).Returns(transactionId);
        transaction.Setup(t => t.CommitAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        return transaction;
    }

    private static Mock<IUnitOfWorkTransactionManager> CreateTransactionManager(
        Mock<IUnitOfWorkTransaction> transaction,
        IUnitOfWorkTransaction? currentTransaction = null)
    {
        var manager = new Mock<IUnitOfWorkTransactionManager>();
        manager.SetupGet(m => m.CurrentTransaction).Returns(currentTransaction);
        manager.Setup(m => m.BeginTransactionAsync(It.IsAny<CancellationToken>())).ReturnsAsync(transaction.Object);
        return manager;
    }

    private static Mock<IUnitOfWork> CreateUnitOfWork(Mock<IUnitOfWorkTransactionManager> manager)
    {
        var uow = new Mock<IUnitOfWork>();
        uow.SetupGet(u => u.TransactionManager).Returns(manager.Object);
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        return uow;
    }

    private static DbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new DbContext(options);
    }

    #endregion
}

#region Test types

/// <summary>
/// 测试用事务请求
/// </summary>
public class TestTransactionRequest
{
    public int Id { get; set; }
}

/// <summary>
/// 测试用事务响应
/// </summary>
public class TestTransactionResponse
{
    public bool Success { get; set; }
}

/// <summary>
/// 测试用并发冲突异常
/// </summary>
internal sealed class TestConcurrencyException : Exception, IConcurrencyException
{
    public TestConcurrencyException() : base("并发冲突")
    {
    }
}

/// <summary>
/// 测试用模型验证结果异常
/// </summary>
internal sealed class TestValidationResultsException : Exception, IHasValidationResults
{
    public TestValidationResultsException() : base("验证失败")
    {
    }

    public IEnumerable<ValidationResult> ValidationResults { get; } = [new ValidationResult("invalid")];
}

#endregion
