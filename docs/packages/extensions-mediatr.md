# NoelleNet.Extensions.MediatR

MediatR 管道行为：命令日志、事务自动管理 ✧

```bash
dotnet add package NoelleNet.Extensions.MediatR
```

命名空间：`NoelleNet.Extensions.MediatR`。本包依赖 [MediatR](https://github.com/jbogard/MediatR)、[NoelleNet.Uow](uow.md) 与 EF Core（事务行为要拿 `DbContext`）。

⚠️ 包内**没有** DI 注册扩展方法，行为需要你自己 `AddOpenBehavior` 注册：

```csharp
services.AddLocalEventBus(cfg =>
{
    cfg.RegisterServicesFromAssemblies(assemblies);
    cfg.UseMediatR(x =>
    {
        x.RegisterServicesFromAssemblies(assemblies);
        x.AddOpenBehavior(typeof(NoelleLoggingBehavior<,>));
        x.AddOpenBehavior(typeof(NoelleTransactionBehavior<,>));
    });
});
```

---

## NoelleTransactionBehavior

`IPipelineBehavior<TRequest, TResponse>`，让每个 MediatR 命令自带事务：

```csharp
public class NoelleTransactionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
```

构造依赖 `ILogger<...>`、`DbContext`、`IUnitOfWork`、`ITransactionManager`。执行流程：

1. 已有活动事务（`HasActiveTransaction`）→ 记一条"复用外层事务"日志后直接 `next()`。**嵌套命令复用外层事务**，不会重复开启；
2. 用 `DbContext.Database.CreateExecutionStrategy()` 包住整段（兼容 EF Core 的瞬时故障重试策略）；
3. `BeginAsync` → `next()` 处理命令 → `SaveChangesAsync` → `CommitAsync`；
4. 任一步骤抛异常 → 先按异常类型决定级别记失败日志 → 仍有活动事务则 `RollbackAsync`（固定使用 `CancellationToken.None`，回滚失败只记录、不覆盖原始异常）→ 原样抛出。

因为第 3 步已经统一保存，**命令处理器里不需要自己调 `SaveChangesAsync`**：

```csharp
public class CreateTodoItemCommandHandler : IRequestHandler<CreateTodoItemCommand, Guid>
{
    public async Task<Guid> Handle(CreateTodoItemCommand request, CancellationToken cancellationToken)
    {
        var item = new TodoItem(request.Title);
        await repository.AddAsync(item, cancellationToken);
        return item.Id;      // 不用 SaveChanges，管道会保存并提交
    }
}
```

⚠️ 泛型参数是**非可空**的 `TResponse`（不是 `TResponse?`），这是刻意的：MediatR 按请求的实际响应类型精确闭合泛型，写成 `TResponse?` 会让值类型响应（如 `int`）解析不到本行为，导致事务被**静默跳过**。自定义行为时注意同样的坑。

`ITransactionManager` 是 Scoped，同一请求内共用同一事务实例——第 1 步与 `HasActiveTransaction` 正是为此服务。

### 日志

只记录事务生命周期，**不记录请求与响应对象**，避免敏感数据进入日志。事件固定为 6 条，均以中文事件名开头、字段之间用空格分隔，既方便人读，也方便正则或字段检索：

| 事件 | 级别 | 模板 |
|---|---|---|
| 事务已开始 | `Information` | `事务已开始 {TransactionId} 命令 {CommandName}` |
| 事务已提交 | `Information` | `事务已提交 {TransactionId} 命令 {CommandName}` |
| 事务已回滚 | `Information` | `事务已回滚 {TransactionId} 命令 {CommandName}` |
| 事务失败 | 动态 | `事务失败 {TransactionId} 命令 {CommandName}` |
| 事务回滚失败 | `Error` | `事务回滚失败 {TransactionId} 命令 {CommandName}` |
| 复用外层事务 | `Information` | `命令 {CommandName} 复用外层事务 {TransactionId}` |

失败日志的级别沿用框架统一的异常日志约定（与 `NoelleNet.AspNetCore` 的全局异常处理一致）：实现 `IHasLogLevel` 的异常用其自带的 `LogLevel`；`IHasValidationResults`、`IBusinessException` 记 `Information`；`IConcurrencyException` 记 `Warning`；`OperationCanceledException` 记 `Debug`；其余记 `Error`。

`TransactionId` 在提交或回滚之后会被 `ITransactionManager` 置空，因此行为内部在 `BeginAsync` 之后立即捕获它，保证后续日志打出的是真实事务标识而不是空值。

---

## NoelleLoggingBehavior

`IPipelineBehavior<TRequest, TResponse>`，在命令前后各记一条 `Information` 日志，只带命令名与耗时，**不含请求 / 响应对象**：

```csharp
_logger.LogInformation("命令开始 {CommandName}", cmdName);

var response = await next(cancellationToken);

_logger.LogInformation("命令处理完成 {CommandName} 耗时 {ElapsedMs} ms", cmdName, (long)elapsed.TotalMilliseconds);
```

命令名由 [NoelleNet.Core](core.md) 的 `GetGenericTypeName()` 生成。这两条日志与 [NoelleTransactionBehavior](#noelletransactionbehavior) 的事务日志可以对照着看，但都不包含任何业务字段——需要记录命令参数时，请在处理器内部按业务敏感性自行决定并脱敏。

---

## NoelleNoMediator

`IMediator` 的空白实现：所有 `Send` / `Publish` 直接返回 `Task.CompletedTask` 或 `default`，`CreateStream` 返回 `default!`。

它用于**不需要 MediatR 运行时的场景**（例如只想满足构造依赖、或测试里替掉真实中介者），注册后所有请求都不会被处理，且不会有任何提示——生产环境误用会表现为「命令发出去了但什么都没发生」。

---

## 相关包

- [NoelleNet.Uow](uow.md) — `IUnitOfWork` / `ITransactionManager` 契约
- [NoelleNet.EntityFrameworkCore](entity-framework-core.md) — 事务管理器的默认实现
- [NoelleNet.EventBus.Local.MediatR](event-bus-local-mediatr.md) — 行为的注册入口 `UseMediatR`
- [NoelleNet.Extensions.CAP.SqlServer](extensions-cap-sqlserver.md) — 换成事务发件箱
