using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NoelleNet.Logging;
using NoelleNet.Uow;
using NoelleNet.Validation;
using System.Data;

namespace NoelleNet.Extensions.MediatR;

/// <summary>
/// 事务控制管道
/// </summary>
/// <typeparam name="TRequest">请求类型</typeparam>
/// <typeparam name="TResponse">响应类型</typeparam>
public class NoelleTransactionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    private readonly ILogger<NoelleTransactionBehavior<TRequest, TResponse>> _logger;
    private readonly DbContext _dbContext;
    private readonly IUnitOfWork _uow;

    public NoelleTransactionBehavior(
        ILogger<NoelleTransactionBehavior<TRequest, TResponse>> logger,
        DbContext dbContext,
        IUnitOfWork uow)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _uow = uow ?? throw new ArgumentNullException(nameof(uow));
    }

    /// <inheritdoc />
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        string cmdName = request.GetGenericTypeName();

        if (_uow.TransactionManager.CurrentTransaction is not null)
        {
            _logger.LogInformation("命令 {CommandName} 复用外层事务 {TransactionId}", cmdName, _uow.TransactionManager.CurrentTransaction.TransactionId);

            return await next(cancellationToken).ConfigureAwait(false);
        }

        TResponse response = default!;
        var strategy = _dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            using var transaction = await _uow.TransactionManager.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("开启事务 {TransactionId} 命令 {CommandName}", transaction.TransactionId, cmdName);
            try
            {
                response = await next(cancellationToken).ConfigureAwait(false);

                await _uow.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

                _logger.LogInformation("提交事务 {TransactionId} 命令 {CommandName}", transaction.TransactionId, cmdName);
            }
            catch (Exception e)
            {
                _logger.Log(GetLogLevel(e), e, "事务异常 {TransactionId} 命令 {CommandName}", transaction.TransactionId, cmdName);

                await SafeRollbackAsync(transaction, cmdName).ConfigureAwait(false);

                throw;
            }
        }).ConfigureAwait(false);

        return response;
    }

    private async Task SafeRollbackAsync(IUnitOfWorkTransaction transaction, string cmdName)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);

            _logger.LogInformation("回滚事务 {TransactionId} 命令 {CommandName}", transaction.TransactionId, cmdName);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "事务回滚失败 {TransactionId} 命令 {CommandName}", transaction.TransactionId, cmdName);
        }
    }

    private static LogLevel GetLogLevel(Exception e) => e switch
    {
        IHasLogLevel hasLogLevel => hasLogLevel.LogLevel,
        IHasValidationResults => LogLevel.Information,
        System.ComponentModel.DataAnnotations.ValidationException => LogLevel.Information,
        IBusinessException => LogLevel.Information,
        IConcurrencyException => LogLevel.Warning,
        DBConcurrencyException => LogLevel.Warning,
        OperationCanceledException { InnerException: TimeoutException } => LogLevel.Warning,
        OperationCanceledException => LogLevel.Debug,
        _ => LogLevel.Error
    };
}
