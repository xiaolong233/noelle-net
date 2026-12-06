# 数据访问

> 本文是 `dotnet-engineer` 的参考文件，先读 §1“定位与范围”，再按需跳转。

## 1. 定位与范围

本文档关注数据库设计、数据访问技术、持久化实现和数据生命周期管理。

主要覆盖：

- 关系型数据库设计。
- SQL。
- EF Core。
- ADO.NET。
- Dapper。
- DbContext 和事务。
- Repository、Unit of Work 的具体数据访问实现。
- 数据迁移。
- 并发控制。
- 多租户数据隔离。
- 软删除、审计和归档。

Repository 和 Unit of Work 的架构意图参考 `architecture-and-domain.md`。

## 2. 数据访问原则

### 2.1 数据库是系统的重要边界

数据访问设计需要同时考虑：

- 正确性。
- 一致性。
- 性能。
- 可维护性。
- 并发。
- 安全。
- 数据生命周期。

不要只关注 ORM 映射是否成功。

### 2.2 选择合适的数据访问技术

常见选择：

| 技术 | 适用情况 |
|---|---|
| EF Core | 复杂对象关系、LINQ、Change Tracking |
| Dapper | 直接 SQL、轻量映射和查询控制 |
| ADO.NET | 需要直接控制底层数据库访问 |
| 原生 SQL | 复杂查询、特殊数据库能力或性能敏感场景 |

可以在同一个系统中组合使用不同技术，但应控制事务、连接和映射边界。

### 2.3 不要过度抽象

- 不为所有 DbSet 强制创建 Repository。
- 不为了包装 EF Core 而重复实现 ORM 能力。
- 不无条件暴露 IQueryable。
- 不为了统一接口而牺牲 SQL 控制能力。
- 不将所有数据库访问都抽象成通用 CRUD。

## 3. 关系型数据库设计

### 3.1 实体关系

明确：

- 一对一。
- 一对多。
- 多对多。
- 聚合关系。
- 外键约束。
- 删除行为。

数据库关系应反映实际数据约束，而不是仅为了方便 ORM 导航。

### 3.2 主键与业务标识

区分：

- 数据库主键。
- 业务标识。
- 对外资源标识。

主键选择时考虑：

- 唯一性。
- 索引大小。
- 插入性能。
- 分布式生成。
- 可读性。
- 是否对外暴露。

Guid、整数和业务编码都可能合理，不能一概而论。

### 3.3 字段类型

选择字段类型时关注：

- 数据精度。
- 最大长度。
- 可空性。
- 字符集。
- 时区。
- 数值范围。
- 数据库索引能力。

金额应使用适当的精确数值类型，不应使用浮点类型表达需要精确计算的货币值。

### 3.4 唯一性和约束

尽量将重要的数据不变量落实到数据库约束。

例如：

- Unique Constraint。
- Foreign Key。
- Check Constraint。
- Not Null。

应用层验证不能替代数据库层的并发安全约束。

## 4. 索引与 SQL

### 4.1 索引设计

索引应根据实际查询模式设计。

关注：

- WHERE 条件。
- JOIN 条件。
- ORDER BY。
- GROUP BY。
- 复合索引字段顺序。
- 覆盖索引。
- 选择性。
- 写入成本。

索引并非越多越好，会增加写入和维护成本。

### 4.2 SQL 编写

优先保证：

- 参数化查询。
- 条件明确。
- 查询范围受控。
- 不返回无用字段。
- 避免不必要的子查询和重复计算。
- 合理使用 JOIN。
- 关注执行计划。

避免拼接不可信输入构造 SQL。

### 4.3 性能分析

使用数据库执行计划和实际指标分析：

- 全表扫描。
- 索引使用。
- JOIN 策略。
- 排序和聚合。
- 锁等待。
- IO。
- 查询耗时。

不要仅凭 SQL 语句长度判断性能。

## 5. EF Core

### 5.1 DbContext

DbContext 是工作单元和身份映射机制的重要组成部分。

- 不跨请求长期持有；不支持并行执行多个操作，也不能在多个线程之间共享。
- 生命周期应与使用场景匹配：

| 场景 | 注册方式 |
|---|---|
| 普通 Web 请求（Scoped） | `AddDbContext<T>()` |
| 高吞吐、短生命周期请求 | `AddDbContextPool<T>()`：要求单一构造函数（仅接收 `DbContextOptions<T>`），不适用于需要注入额外状态的上下文 |
| 后台任务、并行查询、长生命周期宿主（如 Blazor Server） | `AddDbContextFactory<T>()` / 注入 `IDbContextFactory<T>`，按需 `CreateDbContext()` |

- DbContext 池化与 ADO.NET 连接池是两层独立的池，不要混为一谈。
- 由工厂创建的实例应及时释放（`await using`），且不能在多个并行操作间共享同一个实例。

### 5.2 Tracking

默认 Tracking 适合需要修改实体的场景。

只读查询可以考虑：

- `AsNoTracking()`
- `AsNoTrackingWithIdentityResolution()`

不要无条件为所有查询添加或删除 Tracking，应结合查询行为决定。

### 5.3 查询优化

注意：

- N+1 查询。
- 不必要的 Include。
- 过度加载。
- 客户端求值。
- 不合理的分页。
- 查询结果物化时机。
- 复杂 LINQ 翻译行为。

只需要部分字段时，可以使用投影，而不是加载完整实体图。

### 5.4 更新

EF Core 支持多种更新方式：

- Tracking 后修改实体，再 `SaveChanges`。
- Attach 后设置状态。
- `ExecuteUpdate` / `ExecuteDelete`（EF Core 7+）。
- 原生 SQL。

`ExecuteUpdate` / `ExecuteDelete` 与 `SaveChanges` 的差异是事故高发点：

| 行为 | `SaveChanges` | `ExecuteUpdate` / `ExecuteDelete` |
|---|---|---|
| 执行时机 | 调用时批量提交 | 调用即执行 SQL |
| 事务 | 自动包在事务中 | 自动提交，除非外层显式开启事务 |
| 并发控制 | 施加并发令牌检查 | 不施加，需把令牌写进 `Where` 并检查影响行数 |
| 拦截器 | 触发 SaveChanges 拦截器 | 不触发 |
| 变更跟踪器 | 同步实体状态 | 完全不交互 |
| 领域事件 | 可在保存前后派发 | 不触发 |

需要审计字段或自动戳的场景不能依赖 SaveChanges 拦截器，应在 `SetProperty` 中显式处理，或改用 Tracking 路径。

最小写法（显式事务 + 并发令牌 + 影响行数检查）：

```csharp
await using var tx = await db.Database.BeginTransactionAsync(ct);
var affected = await db.Orders
    .Where(o => o.Id == id && o.Version == expectedVersion)
    .ExecuteUpdateAsync(s => s
        .SetProperty(o => o.Status, OrderStatus.Paid)
        .SetProperty(o => o.Version, o => o.Version + 1)
        .SetProperty(o => o.UpdatedAt, DateTimeOffset.UtcNow), ct);
if (affected == 0)
{
    await tx.RollbackAsync(ct);   // 并发冲突或目标不存在：回滚后按业务语义返回 409
    return Conflict();
}
await tx.CommitAsync(ct);
```

### 5.5 Interceptor

EF Core Interceptor 可以用于：

- 审计。
- 自动字段处理。
- SQL 诊断。
- SaveChanges 前后处理。

使用时应注意：

- 执行时机。
- 生命周期。
- 是否影响事务。
- 是否会重复执行。
- 是否适用于所有数据操作路径。

不要将大量业务逻辑隐藏在 Interceptor 中。

## 6. 事务

### 6.1 事务边界

事务应围绕明确的业务一致性要求设计。

不要将整个 HTTP 请求或整个应用操作无条件包装为一个大事务。

### 6.2 SaveChanges

EF Core 默认会将单次 SaveChanges 中的修改包装在事务中，前提是数据库提供相应事务支持。

多次 SaveChanges 是否需要显式事务，应根据业务要求决定。

### 6.3 Execution Strategy

启用重试（例如 SQL Server 的 `EnableRetryOnFailure()`）后，自行调用 `BeginTransaction()` 会抛出 `InvalidOperationException`：执行策略要求把整个事务作为一个可重试单元。

正确写法：

```csharp
var strategy = db.Database.CreateExecutionStrategy();
await strategy.ExecuteAsync(async () =>
{
    await using var tx = await db.Database.BeginTransactionAsync(ct);
    // ... 多次 SaveChanges / ExecuteUpdate ...
    await tx.CommitAsync(ct);
});
```

注意：

- 重试边界 = 事务边界：整个 lambda 可能被执行多次，内部不能有不可重复的副作用（发邮件、发消息、调用外部收费接口）。
- 重试期间 `SaveChanges` 会被重新执行，拦截器与事件派发中的副作用也会重放。
- 已提交的外部副作用应移到事务之外，由 Outbox 承担投递责任。

### 6.4 跨数据库和外部系统

数据库事务不能自动保证外部 HTTP 调用或消息系统的一致性。

需要跨系统一致性时，应评估：

- Outbox。
- Saga。
- 最终一致性。
- 补偿操作。

参考 `distributed-systems.md`。

## 7. 并发控制

### 7.1 乐观并发

可以使用：

- RowVersion。
- Concurrency Token。
- 版本号。
- Guid Concurrency Stamp。

发生并发冲突时，应根据业务规则决定：

- 拒绝更新。
- 重新读取。
- 合并修改。
- 重试。

### 7.2 悲观并发

通过数据库锁控制并发。

应关注：

- 锁范围。
- 锁等待。
- 死锁。
- 事务时长。
- 并发吞吐量。

不要为了简单而对大量数据使用过宽的锁。

### 7.3 并发与业务不变量

应用层先查询再写入并不能独立保证唯一性。

对关键约束，应使用数据库约束或适当的并发控制。

## 8. Repository 与持久化模型

Repository 的设计意图是隔离领域模型与持久化机制，并围绕聚合提供持久化访问。

是否需要 Repository，应根据架构和测试需求判断。

### 8.1 DDD 场景

在 DDD 中：

- Repository 通常围绕聚合根设计。
- 不应直接暴露任意 IQueryable。
- 不应将数据库查询细节泄露到领域层。
- 应明确聚合加载和持久化边界。

### 8.2 非 DDD 场景

对于简单业务或 CRUD 系统，可以直接使用 DbContext 和 DbSet。

必要时可以通过 DbSet 扩展方法或查询服务封装重复查询。

不要为了每个实体都创建一个 Repository 接口和实现。

### 8.3 领域模型与 Persistence Model

可以选择：

- 领域实体直接映射 EF Core。
- 领域模型与持久化模型分离。

直接映射通常更简单，但需要关注 EF Core 对领域模型的影响。

分离模型可以增强边界，但会增加映射、同步和维护成本。

根据领域复杂度和持久化需求决定，不应一概而论。

## 9. Migration 与数据演进

### 9.1 Migration

Migration 应可审查、可重复验证。

关注：

- Schema 变化。
- 数据迁移。
- 默认值。
- 索引变更。
- 锁表风险。
- 大表变更。
- 回滚策略。

### 9.2 Expand and Contract

对在线系统进行破坏性 Schema 变更时，可以采用：

1. 扩展 Schema。
2. 新旧版本兼容。
3. 迁移数据。
4. 切换应用。
5. 删除旧结构。

不要默认数据库变更和应用发布可以在同一时刻完成。

### 9.3 数据兼容

需要考虑：

- 新旧应用版本同时运行。
- 后台任务。
- 消息消费者。
- 历史数据。
- 外部系统。
- 回滚需求。

## 10. 多租户与数据隔离

常见方案：

- 共享数据库、共享 Schema、TenantId。
- 共享数据库、独立 Schema。
- 独立数据库。

选择时考虑：

- 隔离要求。
- 数据规模。
- 成本。
- 运维复杂度。
- 数据迁移。
- 备份恢复。
- 查询性能。

共享表模式下，应保证租户过滤不会被意外绕过。

全局 Query Filter 不能替代完整的安全边界。

## 11. 软删除、审计与数据版本

### 11.1 软删除

需要明确：

- 删除标记。
- 默认查询行为。
- 是否允许恢复。
- 唯一性约束。
- 关联数据处理。
- 数据保留期限。

软删除会影响查询和索引设计。

### 11.2 审计字段

常见字段：

- CreatedAt。
- CreatedBy。
- UpdatedAt。
- UpdatedBy。

明确由应用、数据库还是拦截器负责设置。

不要在多个层重复维护相同字段。

### 11.3 历史记录

需要保留状态变化或业务历史时，应考虑独立历史表、事件记录或审计记录。

不要把当前状态字段当作完整历史。

## 12. 敏感数据与归档

敏感数据存储需要考虑：

- 加密。
- 密钥管理。
- 脱敏。
- 查询需求。
- 唯一性校验。
- 访问审计。
- 数据保留和删除。

归档设计需要考虑：

- 归档条件。
- 数据完整性。
- 查询需求。
- 恢复方式。
- 生命周期。
- 法律和业务要求。

## 13. 大数据量处理

重点考虑：

- Keyset Pagination。
- 批量更新。
- 批量插入。
- 分批读取。
- 流式处理。
- 数据库分区。
- 后台任务。
- 连接池和事务时长。

避免一次性加载超大集合到内存。

## 14. 实践检查清单

- 数据模型是否表达正确约束？
- 是否有合理索引？
- SQL 是否参数化？
- DbContext 生命周期是否正确？
- 是否避免 N+1？
- Tracking 是否合理？
- 事务边界是否明确？
- 是否正确处理并发？
- 是否考虑 Migration 的部署风险？
- 是否考虑历史数据兼容？
- 多租户隔离是否可靠？
- 软删除和审计语义是否清晰？
- 敏感数据是否得到保护？

## 15. 官方资料

- [EF Core](https://learn.microsoft.com/ef/core/)
- [EF Core Performance](https://learn.microsoft.com/ef/core/performance/)
- [EF Core Transactions](https://learn.microsoft.com/ef/core/saving/transactions)
- [EF Core Concurrency](https://learn.microsoft.com/ef/core/saving/concurrency)
- [ADO.NET](https://learn.microsoft.com/dotnet/framework/data/adonet/)
- [Dapper](https://github.com/DapperLib/Dapper)

---

## 维护说明

- 本文只维护“定位与范围”中声明的主题，其他主题由对应参考文件负责。
- 版本相关结论（TFM、包版本、API 行为、默认值）更新时应重新核对官方文档，并同步更新“官方资料”。
- 修改后检查：交叉引用是否有效、检查清单是否与正文一致、是否与其他文件产生职责重叠。