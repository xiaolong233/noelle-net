using MediatR;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace NoelleNet.Extensions.MediatR;

/// <summary>
/// MediatR 行为管道的日志记录器
/// </summary>
/// <typeparam name="TRequest">请求类型</typeparam>
/// <typeparam name="TResponse">响应类型</typeparam>
public class NoelleLoggingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    private readonly ILogger<NoelleLoggingBehavior<TRequest, TResponse>> _logger;

    /// <summary>
    /// 创建一个新的 <see cref="NoelleLoggingBehavior{TRequest, TResponse}"/> 实例
    /// </summary>
    /// <param name="logger">日志记录器</param>
    public NoelleLoggingBehavior(ILogger<NoelleLoggingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var cmdName = request.GetGenericTypeName();
        var timestamp = Stopwatch.GetTimestamp();

        _logger.LogInformation("命令开始 {CommandName}", cmdName);

        var response = await next(cancellationToken);

        _logger.LogInformation("命令处理完成 {CommandName} 耗时 {ElapsedMs} ms", cmdName, (long)Math.Round(Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds));

        return response;
    }
}
