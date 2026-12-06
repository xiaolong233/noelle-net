# 性能工程

> 本文是 `dotnet-engineer` 的参考文件，先读 §1“定位与范围”，再按需跳转。

## 1. 定位与范围

本文档关注 .NET 应用的性能测量、诊断和优化。

主要覆盖：

- 延迟和吞吐量。
- CPU 和内存。
- GC。
- 线程池。
- 异步性能。
- LINQ 和集合。
- EF Core 和 SQL。
- 缓存。
- 性能分析工具。
- 压力测试。
- Benchmark。
- Profiling。
- 容量规划。
- 连接池和资源竞争。
- Native AOT。

C# 和 .NET 底层机制参考 `csharp-and-dotnet.md`。

## 2. 性能工程原则

### 2.1 测量优先

性能优化必须建立在测量和证据之上。

不要仅凭代码风格判断性能问题。

### 2.2 先解决主要瓶颈

优化优先级通常取决于：

- 用户影响。
- 延迟。
- 吞吐量。
- 资源消耗。
- 发生频率。
- 修复成本。

避免花费大量时间优化几乎没有实际影响的代码。

### 2.3 性能与可维护性

性能优化应考虑：

- 实际收益。
- 代码复杂度。
- 维护成本。
- 正确性。
- 可测试性。

不要为了不明显的性能提升引入难以维护的实现。

## 3. 性能指标

### 3.1 延迟

关注：

- Average。
- Median。
- P90。
- P95。
- P99。
- 最大延迟。

平均值不能完整反映长尾延迟。

### 3.2 吞吐量

常见指标：

- Requests Per Second。
- Operations Per Second。
- Messages Per Second。

需要明确测量条件和负载模型。

### 3.3 资源指标

关注：

- CPU。
- Working Set。
- GC Heap。
- Allocation Rate。
- Thread Count。
- ThreadPool Queue。
- Database Connections。
- HTTP Connections。
- Disk IO。
- Network IO。

## 4. CPU 性能

CPU 问题常见原因：

- 算法复杂度。
- 不必要循环。
- 重复计算。
- 高成本序列化。
- 大量字符串处理。
- 锁竞争。
- 频繁对象分配。
- 不合理的 LINQ 操作。

通过 CPU Profiler 定位热点。

不要仅根据代码阅读猜测热点。

## 5. 内存与 GC

### 5.1 分配分析

关注：

- Allocation Rate。
- Gen 0/1/2 GC。
- LOH。
- 大对象分配。
- 临时对象。
- 字符串和数组复制。

### 5.2 内存泄漏

常见原因：

- 静态集合持有对象。
- 事件订阅未解除。
- 缓存无限增长。
- 长生命周期服务持有短生命周期对象。
- 定时器或回调未释放。
- 非托管资源未释放。

内存持续增长不一定代表泄漏，需要通过 Heap 分析确认对象引用链。

### 5.3 GC 优化

不要默认需要调整 GC 模式或 GC 参数。

先确认：

- 分配是否合理。
- 对象生命周期。
- 是否存在不必要的保留。
- 是否存在大对象分配。
- 是否有真实 GC 压力。

## 6. 线程池与异步

### 6.1 ThreadPool

线程池饥饿可能由以下情况引起：

- 同步阻塞异步调用。
- 长时间占用工作线程。
- 大量阻塞 I/O。
- 不合理的锁等待。

应结合线程池指标和调用堆栈诊断。

### 6.2 async/await

异步编程可以提高 I/O 并发能力，但不意味着所有代码都会更快。

注意：

- 避免 `.Result` 和 `.Wait()`。
- 避免无意义 Task.Run。
- 正确传递 CancellationToken。
- 避免不必要的异步状态机。
- 识别真正的 I/O 操作。
- 避免过度并发。

### 6.3 并发控制

应限制外部依赖和资源的并发访问。

例如：

- SemaphoreSlim。
- Channel。
- 并发限制器。
- 有界队列。

不要创建无限并发任务。

## 7. LINQ 与集合性能

重点检查：

- 不必要的多次枚举。
- 重复物化。
- 过多中间集合。
- 不合理的 GroupBy。
- 低效 Contains。
- 字符串比较方式。
- 集合容量和增长。
- 复杂查询表达式。

不要为了性能全面放弃 LINQ。

只有在测量证明有收益时，才采用更复杂的手工实现。

## 8. EF Core 与数据库性能

关注：

- N+1。
- 查询投影。
- Tracking。
- Include。
- 分页。
- 索引。
- SQL 执行计划。
- 连接池。
- 批量操作。
- 数据库锁等待。

常见优化：

- 只查询需要的字段。
- 使用合适的分页方式。
- 避免无意义的 Include。
- 使用合理索引。
- 识别重复查询。
- 必要时使用原生 SQL。

数据库性能优化必须结合真实执行计划和数据规模。

详细数据访问实践参考 `data-access.md`。

## 9. 缓存性能

缓存可以减少重复计算和外部访问。

评估：

- 命中率。
- 缓存读取延迟。
- 缓存更新成本。
- 数据一致性。
- 内存消耗。
- 热点 Key。
- 失效策略。

缓存不一定总能提高性能。

如果缓存带来额外网络访问、序列化和一致性成本，可能反而降低性能。

## 10. HTTP 与连接池

关注：

- HttpClient 生命周期。
- DNS 更新。
- 连接复用。
- HTTP/2。
- TLS 握手。
- 请求并发。
- 响应 Body 处理。
- 连接池耗尽。

优先使用 `IHttpClientFactory` 或合理的长生命周期 HttpClient 管理方式。

## 11. 性能诊断工具

根据问题选择工具。现代 .NET 提供多种诊断工具，应根据待回答的问题选择，而不是先选工具再寻找用途。

| 工具 | 主要用途 | 常见使用时机 |
|---|---|---|
| `dotnet-counters` | 实时观察运行时和应用指标 | 初步确认 CPU、内存、GC、线程池或异常数量是否异常 |
| `dotnet-trace` | 收集 EventPipe Trace | 分析 CPU 热点、线程活动、GC 和运行时事件 |
| `dotnet-dump` | 收集和分析进程 Dump | 排查崩溃、死锁、异常对象引用和内存问题 |
| `dotnet-gcdump` | 收集 GC Heap 信息 | 观察托管堆对象类型和内存占用情况 |
| `dotnet-monitor` | 在容器/Kubernetes 中持续采样并导出诊断数据 | 生产或预发布环境按需抓取 Trace、Dump、计数器 |
| Visual Studio Profiler | CPU、内存和性能事件分析 | Windows/Visual Studio 开发与诊断场景 |
| PerfView | ETW、CPU、GC 和内存分析 | Windows 深入诊断场景 |
| BenchmarkDotNet | 受控基准测试 | 比较算法、API 实现和分配开销 |
| Application Insights / OpenTelemetry | 运行时遥测、请求和分布式观测 | 生产或预发布环境持续观察与定位问题 |

常用命令（工具需 `dotnet tool install -g <tool>` 安装）：

```bash
dotnet-counters monitor -p <pid> System.Runtime Microsoft.AspNetCore.Hosting
dotnet-trace collect -p <pid> --profile cpu-sampling
dotnet-dump collect -p <pid>
dotnet-gcdump collect -p <pid>
```

- 先看 `cpu-usage`、`gc-heap-size`、`gen-0-gc-count`、`threadpool-queue-length`、`exception-count`，再决定收集哪类数据。
- 容器或 Kubernetes 场景优先用 `dotnet-monitor` 持续采样，而不是每次人工进入容器执行工具。

建议的诊断顺序：

1. 先用指标确认问题是否存在，以及问题发生的时间和范围。
2. 根据症状收集 Trace、Dump 或 Heap 数据。
3. 分析调用栈、对象引用、线程状态或运行时事件。
4. 实施针对性修复，并在相同负载条件下复测。

诊断数据可能包含请求内容、环境变量、内存中的凭据或个人数据。收集、传输和保存 Trace/Dump 时应遵循生产数据访问和脱敏要求，并限制文件访问权限。

不要为了使用工具而收集大量无关数据。先明确要回答的问题，再选择诊断工具。

## 12. Benchmark 与 Profiling

### Benchmark

用于在受控环境中比较代码执行性能。

适合：

- 算法比较。
- API 实现比较。
- 内存分配比较。
- 微基准测试。

BenchmarkDotNet 可以帮助控制预热、测量和统计过程。

### Profiling

用于在真实或接近真实的运行环境中定位热点。

适合：

- CPU 热点。
- 内存泄漏。
- GC 压力。
- 锁竞争。
- 线程池问题。

Benchmark 不能替代生产环境 Profiling。

## 13. 压力测试

压力测试应明确：

- 并发用户数。
- 请求模型。
- 请求比例。
- 数据规模。
- 预热时间。
- 持续时间。
- 负载增长方式。
- 测试环境。

关注：

- 延迟分布。
- 吞吐量。
- 错误率。
- CPU。
- 内存。
- 连接池。
- 队列积压。

避免只关注最高 RPS。

## 14. 容量规划

根据业务增长估算：

- 请求量。
- 并发量。
- 数据库容量。
- 缓存容量。
- 消息积压。
- 网络流量。
- 存储增长。

容量规划应考虑峰值和增长趋势，而不是只根据当前平均负载。

## 15. 资源竞争与连接池

需要关注：

- 数据库连接池。
- HTTP 连接池。
- ThreadPool。
- 文件句柄。
- Socket。
- 内存。
- 锁。

连接池耗尽可能表现为请求延迟突然增加。

不要只通过扩大连接池解决资源竞争问题。

## 16. Native AOT 与 Trimming

Native AOT 和 Trimming 可以改善特定场景的启动时间、部署体积或运行形态。

但可能受到以下技术影响：

- Reflection。
- 动态代码生成。
- 运行时类型发现。
- JSON 序列化。
- 第三方库兼容性。

是否采用应结合部署需求和实际收益。

不能将 AOT 当作通用性能优化开关。

## 17. 性能优化流程

建议：

1. 明确性能目标。
2. 建立基准。
3. 收集指标。
4. 定位瓶颈。
5. 提出优化方案。
6. 实施最小必要变更。
7. 重复测量。
8. 比较优化前后结果。
9. 检查正确性和回归风险。

## 18. 实践检查清单

- 是否有明确性能目标？
- 是否建立基准？
- 是否识别真正瓶颈？
- 是否分析长尾延迟？
- 是否检查内存分配和 GC？
- 是否检查线程池饥饿？
- 是否检查数据库执行计划？
- 是否检查连接池？
- 是否考虑缓存一致性？
- 是否测量优化前后效果？
- 是否避免不必要的复杂优化？

## 19. 官方资料

- [.NET Performance](https://learn.microsoft.com/dotnet/core/performance/)
- [.NET Diagnostics](https://learn.microsoft.com/dotnet/core/diagnostics/)
- [`dotnet-counters`](https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-counters)
- [`dotnet-trace`](https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-trace)
- [`dotnet-dump`](https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-dump)
- [BenchmarkDotNet](https://benchmarkdotnet.org/)
- [.NET Runtime](https://github.com/dotnet/runtime)

---

## 维护说明

- 本文只维护“定位与范围”中声明的主题，其他主题由对应参考文件负责。
- 版本相关结论（TFM、包版本、API 行为、默认值）更新时应重新核对官方文档，并同步更新“官方资料”。
- 修改后检查：交叉引用是否有效、检查清单是否与正文一致、是否与其他文件产生职责重叠。