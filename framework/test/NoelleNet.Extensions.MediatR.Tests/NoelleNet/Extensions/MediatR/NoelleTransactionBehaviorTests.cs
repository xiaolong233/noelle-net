using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Moq;
using NoelleNet.Uow;

namespace NoelleNet.Extensions.MediatR;

/// <summary>
/// <see cref="NoelleTransactionBehavior{TRequest, TResponse}"/> 的单元测试
/// </summary>
public class NoelleTransactionBehaviorTests
{
    #region Constructor

    /// <summary>
    /// 传入 null 的 ILogger 时应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public void Constructor_WithNullLogger_ShouldThrowArgumentNullException()
    {
        // Arrange
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(
            () => new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
                null!, dbContext, mockUow.Object, mockTm.Object));
    }

    /// <summary>
    /// 传入 null 的 DbContext 时应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public void Constructor_WithNullDbContext_ShouldThrowArgumentNullException()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(
            () => new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
                mockLogger.Object, null!, mockUow.Object, mockTm.Object));
    }

    /// <summary>
    /// 传入 null 的 IUnitOfWork 时应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public void Constructor_WithNullUnitOfWork_ShouldThrowArgumentNullException()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockTm = new Mock<ITransactionManager>();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(
            () => new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
                mockLogger.Object, dbContext, null!, mockTm.Object));
    }

    /// <summary>
    /// 传入 null 的 ITransactionManager 时应抛出 ArgumentNullException
    /// </summary>
    [Fact]
    public void Constructor_WithNullTransactionManager_ShouldThrowArgumentNullException()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();

        // Act & Assert
        Assert.Throws<ArgumentNullException>(
            () => new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
                mockLogger.Object, dbContext, mockUow.Object, null!));
    }

    /// <summary>
    /// 传入所有有效参数时应成功创建实例
    /// </summary>
    [Fact]
    public void Constructor_WithValidParameters_ShouldCreateInstance()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        // Act
        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        // Assert
        Assert.NotNull(behavior);
    }

    #endregion

    #region Interface Implementation

    /// <summary>
    /// NoelleTransactionBehavior 应实现 IPipelineBehavior&lt;,&gt; 接口
    /// </summary>
    [Fact]
    public void ShouldImplementIPipelineBehavior()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        // Act
        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        // Assert
        Assert.IsAssignableFrom<IPipelineBehavior<TestTransactionRequest, TestTransactionResponse>>(behavior);
    }

    /// <summary>
    /// NoelleTransactionBehavior 在值类型响应下应实现非可空 IPipelineBehavior&lt;,&gt; 接口，
    /// 保证 MediatR 按精确闭合泛型解析时行为不会被静默跳过
    /// </summary>
    [Fact]
    public void ShouldImplementIPipelineBehaviorForValueTypeResponse()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, int>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        // Act
        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, int>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        // Assert：若行为实现的是 IPipelineBehavior<TRequest, int?>，此断言将失败
        Assert.IsAssignableFrom<IPipelineBehavior<TestTransactionRequest, int>>(behavior);
    }

    /// <summary>
    /// 值类型响应（如 int）时应正常执行事务流程并返回响应值
    /// </summary>
    [Fact]
    public async Task Handle_WithValueTypeResponse_ShouldExecuteTransactionAndReturnValue()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, int>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        mockTm.Setup(tm => tm.HasActiveTransaction).Returns(false);
        mockTm.Setup(tm => tm.BeginAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        mockTm.Setup(tm => tm.CommitAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        mockUow.Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, int>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        // Act
        var response = await behavior.Handle(
            new TestTransactionRequest { Id = 1 },
            _ => Task.FromResult(42),
            CancellationToken.None);

        // Assert
        Assert.Equal(42, response);
        mockTm.Verify(tm => tm.BeginAsync(It.IsAny<CancellationToken>()), Times.Once);
        mockTm.Verify(tm => tm.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Handle - Active Transaction

    /// <summary>
    /// 当存在活跃事务时，应跳过事务控制直接调用 next 委托
    /// </summary>
    [Fact]
    public async Task Handle_WhenActiveTransactionExists_ShouldSkipTransactionAndCallNext()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();
        mockTm.Setup(tm => tm.HasActiveTransaction).Returns(true);

        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        var request = new TestTransactionRequest { Id = 1 };
        var expectedResponse = new TestTransactionResponse { Success = true };
        var nextCalled = false;

        // Act
        var response = await behavior.Handle(request, _ =>
        {
            nextCalled = true;
            return Task.FromResult(expectedResponse);
        }, CancellationToken.None);

        // Assert
        Assert.True(nextCalled);
        Assert.NotNull(response);
        Assert.True(response.Success);

        // 验证未执行事务开始/提交/保存变更
        mockTm.Verify(tm => tm.BeginAsync(It.IsAny<CancellationToken>()), Times.Never);
        mockUow.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        mockTm.Verify(tm => tm.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region Handle - Normal Flow

    /// <summary>
    /// 正常流程应依次执行：开始事务、调用 next、保存变更、提交事务
    /// </summary>
    [Fact]
    public async Task Handle_ShouldBeginTransactionSaveChangesAndCommit()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        var transactionId = Guid.NewGuid();
        mockTm.Setup(tm => tm.HasActiveTransaction).Returns(false);
        mockTm.Setup(tm => tm.TransactionId).Returns(transactionId);
        mockTm.Setup(tm => tm.BeginAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        mockTm.Setup(tm => tm.CommitAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        mockUow.Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        var request = new TestTransactionRequest { Id = 42 };
        var expectedResponse = new TestTransactionResponse { Success = true };
        var nextCalled = false;

        // Act
        var response = await behavior.Handle(request, _ =>
        {
            nextCalled = true;
            return Task.FromResult(expectedResponse);
        }, CancellationToken.None);

        // Assert
        Assert.True(nextCalled);
        Assert.NotNull(response);
        Assert.True(response.Success);

        // 验证执行顺序：Begin -> SaveChanges -> Commit
        mockTm.Verify(tm => tm.BeginAsync(It.IsAny<CancellationToken>()), Times.Once);
        mockUow.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        mockTm.Verify(tm => tm.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// 在事务执行期间应记录日志
    /// </summary>
    [Fact]
    public async Task Handle_ShouldLogTransactionInfo()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        var transactionId = Guid.NewGuid();
        mockTm.Setup(tm => tm.HasActiveTransaction).Returns(false);
        mockTm.Setup(tm => tm.TransactionId).Returns(transactionId);
        mockTm.Setup(tm => tm.BeginAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        mockTm.Setup(tm => tm.CommitAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        mockUow.Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        var request = new TestTransactionRequest { Id = 100 };

        // Act
        await behavior.Handle(request, _ => Task.FromResult(new TestTransactionResponse { Success = true }), CancellationToken.None);

        // Assert
        mockLogger.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, t) => state.ToString()!.Contains("事务已开始")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeastOnce);

        mockLogger.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, t) => state.ToString()!.Contains("事务已提交")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeastOnce);
    }

    /// <summary>
    /// 事务已提交日志应带出开始事务时捕获的事务标识：
    /// 提交后 ITransactionManager.TransactionId 会被置空，不能在提交之后再读取
    /// </summary>
    [Fact]
    public async Task Handle_ShouldLogTransactionIdOnCompleted()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        var transactionId = Guid.NewGuid();
        var hasActiveTransaction = false;
        mockTm.Setup(tm => tm.HasActiveTransaction).Returns(() => hasActiveTransaction);
        mockTm.Setup(tm => tm.TransactionId).Returns(() => hasActiveTransaction ? transactionId : (Guid?)null);
        mockTm.Setup(tm => tm.BeginAsync(It.IsAny<CancellationToken>()))
            .Callback(() => hasActiveTransaction = true)
            .Returns(Task.CompletedTask);
        mockTm.Setup(tm => tm.CommitAsync(It.IsAny<CancellationToken>()))
            .Callback(() => hasActiveTransaction = false)
            .Returns(Task.CompletedTask);
        mockUow.Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        // Act
        await behavior.Handle(
            new TestTransactionRequest { Id = 12 },
            _ => Task.FromResult(new TestTransactionResponse { Success = true }),
            CancellationToken.None);

        // Assert — 完成日志必须包含真实事务号
        mockLogger.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, t) => state.ToString()!.Contains("事务已提交") && state.ToString()!.Contains(transactionId.ToString())),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    #endregion

    #region Handle - Exception

    /// <summary>
    /// 当 next 委托抛出异常时，应回滚事务并重新抛出异常
    /// </summary>
    [Fact]
    public async Task Handle_WhenNextThrows_ShouldRollbackAndRethrow()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        var transactionId = Guid.NewGuid();
        var hasActiveTransaction = false;
        mockTm.Setup(tm => tm.HasActiveTransaction).Returns(() => hasActiveTransaction);
        mockTm.Setup(tm => tm.TransactionId).Returns(transactionId);
        mockTm.Setup(tm => tm.BeginAsync(It.IsAny<CancellationToken>()))
            .Callback(() => hasActiveTransaction = true)
            .Returns(Task.CompletedTask);
        mockTm.Setup(tm => tm.RollbackAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        var request = new TestTransactionRequest { Id = 500 };
        var expectedException = new InvalidOperationException("Transaction failure");

        // Act & Assert
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => behavior.Handle(request, _ => throw expectedException, CancellationToken.None));

        Assert.Equal("Transaction failure", exception.Message);

        // 验证执行了回滚
        mockTm.Verify(tm => tm.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);

        // 验证没有执行提交
        mockTm.Verify(tm => tm.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
        mockUow.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// 当抛出普通异常时，应按 Error 级别记录失败日志
    /// </summary>
    [Fact]
    public async Task Handle_WhenExceptionOccurs_ShouldLogError()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        mockTm.Setup(tm => tm.HasActiveTransaction).Returns(false);
        mockTm.Setup(tm => tm.BeginAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        mockTm.Setup(tm => tm.RollbackAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        var request = new TestTransactionRequest { Id = 999 };

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => behavior.Handle(request, _ => throw new InvalidOperationException("Error"), CancellationToken.None));

        // Assert — 验证记录了错误日志
        mockLogger.Verify(
            x => x.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, t) => state.ToString()!.Contains("事务失败")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeastOnce);
    }

    /// <summary>
    /// 当 next 返回 null 响应时应正常处理
    /// </summary>
    [Fact]
    public async Task Handle_WhenNextReturnsNull_ShouldCompleteSuccessfully()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        mockTm.Setup(tm => tm.HasActiveTransaction).Returns(false);
        mockTm.Setup(tm => tm.BeginAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        mockTm.Setup(tm => tm.CommitAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        mockUow.Setup(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        var request = new TestTransactionRequest { Id = 7 };

        // Act
        var response = await behavior.Handle(request, _ => Task.FromResult<TestTransactionResponse>(null!), CancellationToken.None);

        // Assert
        Assert.Null(response);
        mockTm.Verify(tm => tm.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Handle - 失败日志级别

    /// <summary>
    /// 业务异常实现了 IHasLogLevel（默认 Warning），应按其声明的级别记录，而不是 Error
    /// </summary>
    [Fact]
    public async Task Handle_WhenBusinessExceptionThrows_ShouldLogWarning()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        mockTm.Setup(tm => tm.HasActiveTransaction).Returns(false);
        mockTm.Setup(tm => tm.BeginAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        mockTm.Setup(tm => tm.RollbackAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        // Act
        await Assert.ThrowsAsync<BusinessException>(
            () => behavior.Handle(new TestTransactionRequest(), _ => throw new BusinessException("E1", "业务失败"), CancellationToken.None));

        // Assert
        VerifyFailureLog(mockLogger, LogLevel.Warning);
    }

    /// <summary>
    /// 异常自带的 LogLevel 应优先于接口约定
    /// </summary>
    [Fact]
    public async Task Handle_WhenExceptionHasLogLevel_ShouldUseItsOwnLevel()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        mockTm.Setup(tm => tm.HasActiveTransaction).Returns(false);
        mockTm.Setup(tm => tm.BeginAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        mockTm.Setup(tm => tm.RollbackAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        // Act
        await Assert.ThrowsAsync<BusinessException>(
            () => behavior.Handle(new TestTransactionRequest(), _ => throw new BusinessException("E2", "业务失败", logLevel: LogLevel.Critical), CancellationToken.None));

        // Assert
        VerifyFailureLog(mockLogger, LogLevel.Critical);
    }

    /// <summary>
    /// 客户端取消属于可预期情况，应记录 Debug 而不是 Error
    /// </summary>
    [Fact]
    public async Task Handle_WhenOperationCanceled_ShouldLogDebug()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        mockTm.Setup(tm => tm.HasActiveTransaction).Returns(false);
        mockTm.Setup(tm => tm.BeginAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        mockTm.Setup(tm => tm.RollbackAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        // Act
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => behavior.Handle(new TestTransactionRequest(), _ => throw new OperationCanceledException(), CancellationToken.None));

        // Assert
        VerifyFailureLog(mockLogger, LogLevel.Debug);
    }

    /// <summary>
    /// 并发冲突应记录 Warning
    /// </summary>
    [Fact]
    public async Task Handle_WhenConcurrencyExceptionThrows_ShouldLogWarning()
    {
        // Arrange
        var mockLogger = new Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>>();
        using var dbContext = CreateDbContext();
        var mockUow = new Mock<IUnitOfWork>();
        var mockTm = new Mock<ITransactionManager>();

        mockTm.Setup(tm => tm.HasActiveTransaction).Returns(false);
        mockTm.Setup(tm => tm.BeginAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        mockTm.Setup(tm => tm.RollbackAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var behavior = new NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>(
            mockLogger.Object, dbContext, mockUow.Object, mockTm.Object);

        // Act
        await Assert.ThrowsAsync<TestConcurrencyException>(
            () => behavior.Handle(new TestTransactionRequest(), _ => throw new TestConcurrencyException("并发冲突"), CancellationToken.None));

        // Assert
        VerifyFailureLog(mockLogger, LogLevel.Warning);
    }

    /// <summary>
    /// 验证失败日志按预期级别记录
    /// </summary>
    private static void VerifyFailureLog(Mock<ILogger<NoelleTransactionBehavior<TestTransactionRequest, TestTransactionResponse>>> mockLogger, LogLevel expectedLevel)
        => mockLogger.Verify(
            x => x.Log(
                expectedLevel,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, t) => state.ToString()!.Contains("事务失败")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);

    /// <summary>
    /// 测试用并发冲突异常
    /// </summary>
    private sealed class TestConcurrencyException : Exception, IConcurrencyException
    {
        public TestConcurrencyException(string message) : base(message)
        {
        }
    }

    #endregion

    #region Helpers

    /// <summary>
    /// 创建使用 InMemory 数据库的 DbContext
    /// </summary>
    private static TestDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new TestDbContext(options);
    }

    #endregion
}

#region Test Types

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
/// 测试用 DbContext
/// </summary>
public class TestDbContext : DbContext
{
    public TestDbContext(DbContextOptions<TestDbContext> options) : base(options)
    {
    }

    public DbSet<TestEntity> TestEntities => Set<TestEntity>();
}

/// <summary>
/// 测试用实体
/// </summary>
public class TestEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

#endregion
