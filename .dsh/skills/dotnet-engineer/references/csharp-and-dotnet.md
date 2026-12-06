# C# 与 .NET 基础技术

> 本文是 `dotnet-engineer` 的参考文件，先读 §1“定位与范围”，再按需跳转。适用于现代 .NET、.NET Core、.NET Framework 及其支持的 C# 项目；以设计原则和工程实践为主，不替代语言教程、API 手册或性能诊断指南。

## 1. 定位与范围

本文负责 C# 语言、.NET Runtime、基础类库和跨应用类型的基础机制，重点回答：

- 某项语言或运行时能力解决什么问题？
- 它的语义、生命周期和限制是什么？
- 在什么场景下适合使用？
- 如何写出正确、清晰且可维护的代码？
- 有哪些常见误用、兼容性问题和替代方案？

### 1.1 主要覆盖范围

- C# 类型系统、语言特性和编码实践。
- 集合、LINQ、委托、表达式树和反射。
- 异步编程、并发与线程安全的基础机制。
- CLR、JIT、GC、内存和资源生命周期。
- .NET BCL、JSON、全球化、日期时间。
- Diagnostics、Activity 和 Generic Host 基础。
- Roslyn Analyzer、Source Generator、Trimming 和 Native AOT。

### 1.2 明确不负责的内容

| 主题 | 主要参考文件 |
|---|---|
| ASP.NET Core、DI 容器、Middleware、Web 框架集成 | `aspnetcore.md` |
| HTTP、REST、API DTO 和状态码契约 | `api-design.md` |
| EF Core、ADO.NET、Dapper、SQL 和数据库事务 | `data-access.md` |
| DDD、CQRS、模块边界和架构模式 | `architecture-and-domain.md` |
| 分布式调用可靠性、消息队列、Outbox、Saga | `distributed-systems.md` |
| Redis 缓存、HttpClient 集成、文件和对象存储 | `integration-and-storage.md` |
| 测试策略和测试工具 | `testing-and-quality.md` |
| 安全设计和漏洞防护 | `security.md` |
| 性能测量、Profiling、压测和容量规划 | `performance.md` |
| SDK、dotnet CLI、MSBuild、CI/CD、部署和生产可观测性体系 | `engineering-and-delivery.md` |
| CLI 应用的命令设计、参数解析、交互和输入输出 | `cli-development.md` |
| .NET Framework、Web Forms、WinForms、WPF、Windows API | `legacy-and-desktop.md` |

本文可以解释其他主题所依赖的语言或运行时机制，但不重复维护这些领域的完整实践指南。

## 2. 版本与兼容性判断

### 2.1 先确认项目实际使用的版本

处理具体项目时，优先调查以下信息：

- Target Framework（例如 `net8.0`、`net10.0`、`net11.0`、`net48`）。
- .NET SDK 版本及 `global.json`。
- 实际 C# 语言版本和编译器版本。
- 运行时、操作系统、CPU 架构及部署方式。
- 相关 NuGet 包的版本和兼容范围。
- 是否启用了 Nullable、Trimming、AOT 等构建选项。

不要仅凭开发机安装了最新 SDK，就假定项目可以使用最新语言特性或运行时 API。

### 2.2 C# 语言版本

C# 编译器默认语言版本通常由目标框架决定。应优先使用 Target Framework 对应的默认语言版本，避免无充分理由地设置 `LangVersion` 为 `latest`、`preview` 或高于目标框架默认支持的版本。

截至本文核对时（2026-12-06）的默认对应关系：

| Target Framework | 默认 C# 版本 | 说明 |
|---|---|---|
| .NET 11 | C# 15 | 当前版本 |
| .NET 10 | C# 14 | LTS |
| .NET 9 | C# 13 | 已结束支持（2026-05） |
| .NET 8 | C# 12 | 已结束支持（2026-11-10） |
| .NET Framework 4.8 | C# 7.3 | 语言特性与运行时类型均受限，见下 |
| .NET Standard 2.0 / 2.1 | C# 7.3 / 8.0 | 由实际编译目标决定，应显式确认 |

在 .NET Framework 或较低语言版本上，语法可用不等于能编译或能运行：例如 `init`、`record` 依赖 `IsExternalInit` 等运行时类型，集合表达式、主构造函数等特性也有最低版本要求。具体支持关系会随 SDK 和工具链更新，应以当前官方语言版本文档为准。

对多目标框架项目，必须考虑每个 Target Framework 的编译器和 API 可用性；语言语法可用不代表对应运行时 API 一定可用。

### 2.3 版本策略

- 不为了使用新语法而强制升级目标框架。
- 不把预览特性作为生产项目的默认选择。
- 使用新 API 前检查其最低目标框架、平台限制和兼容性。
- 对多目标框架或 .NET Framework 项目，优先选择各目标均支持的实现，必要时通过条件编译或独立实现处理差异。
- 升级 SDK、语言版本或 Target Framework 属于项目级技术决策，应先评估兼容性、收益和迁移成本。

## 3. C# 类型系统与语言实践

### 3.1 类型选择

- 优先使用能够准确表达业务含义的类型，避免所有数据都使用 `string` 或宽泛的 `object`。
- 在值语义和引用语义之间，根据可变性、复制成本、生命周期和 API 表达能力选择 `struct`、`record struct`、`class` 或 `record class`。
- `struct` 应谨慎设计，避免大型可变值类型造成复制和理解成本。
- `record` 适合表达以数据为中心、具有值相等语义的类型；不要仅因为类型包含属性就机械地使用 `record`。
- `enum` 适用于有限且稳定的选项集合。需要兼容未知值、外部扩展或持久化协议时，应明确处理策略。
- 使用 `decimal` 表达需要十进制精度语义的金额等数值；不要默认使用 `double` 表示货币。

### 3.2 Nullable Reference Types

- 新代码通常应启用 Nullable Reference Types，并把可空性视为 API 契约的一部分。
- `T` 与 `T?` 应准确表达成员、参数和返回值是否允许为 `null`。
- 集合返回值通常优先返回非 null 的空集合，而不是用 `null` 表示“没有元素”；字典和列表也遵循同样原则。
- 不要通过大量 `!` null-forgiving 运算符压制警告。应先明确数据来源、校验边界和真实不变量。
- 对来自旧程序集、反序列化、数据库或外部 API 的数据，不应假设 Nullable 注解能在运行时自动验证输入。
- 修改公开 API 的可空性可能影响调用方，应视为契约变更。

### 3.3 泛型、接口与抽象

- 使用泛型表达类型关系和编译期约束，避免无必要的装箱、强制转换和运行时类型判断。
- 泛型约束应表达真实要求，不要为了形式完整而堆叠约束。
- 面向接口编程应服务于替换、隔离变化或测试需求，不意味着每个类都必须配套一个接口。
- 优先选择最小且语义清晰的抽象；不要仅为消除少量重复代码而创建复杂泛型框架。
- 对公开库 API，考虑二进制兼容、源代码兼容、泛型约束和接口演进成本。

### 3.4 属性、不可变性与对象初始化

- 对创建后不应变化的数据，优先考虑构造函数、`init`、只读成员或不可变类型。
- 对象初始化器适合简单属性赋值；涉及多个字段之间不变量时，应由构造函数或工厂方法集中校验。
- `required` 主要提供编译期初始化约束，不等于运行时输入验证。
- 不可变性可以降低共享状态的复杂度，但不应为了不可变而引入不必要的复制或过度包装。

### 3.5 异常与控制流

- 异常用于表示异常或无法通过当前正常返回值表达的失败，不应用作常规业务分支的替代品。
- 捕获异常时应能够处理、转换、补充上下文或在边界处记录；无法处理时通常让异常向上传播。
- 不要吞掉异常，也不要捕获过宽的异常类型后返回伪成功结果。
- 重新抛出当前异常时使用 `throw;`，避免 `throw ex;` 重置堆栈信息。
- 异常消息应提供有用上下文，但不要包含密码、令牌或其他敏感数据。
- `TryParse`、`TryGetValue` 等 Try Pattern 适合预期失败且不需要异常堆栈的常规判断。

## 4. 集合、LINQ 与表达式树

### 4.1 集合类型选择

根据调用方需要的操作和语义选择集合：

- `IEnumerable<T>`：只需要顺序枚举时使用；不承诺可重复枚举、索引或集合大小。
- `IReadOnlyCollection<T>`：需要只读集合语义和 `Count`。
- `IReadOnlyList<T>`：需要只读列表语义和索引访问。
- `IReadOnlyDictionary<TKey, TValue>`：需要只读键值查找语义。
- `List<T>`、`Dictionary<TKey, TValue>`：实现内部需要可变操作时使用。
- `IAsyncEnumerable<T>`：结果需要异步、逐项产生或流式消费时考虑使用。

“只读接口”不一定意味着底层对象不可变。如果需要真正防止外部修改，应控制底层集合的所有权，必要时返回防御性副本或不可变集合。

### 4.2 LINQ

- LINQ 查询应保持可读，复杂查询可拆分为命名步骤。
- 区分立即执行和延迟执行；`ToList`、`ToArray`、`ToDictionary` 等通常会立即枚举。
- 延迟执行序列可能在多次枚举时重复执行底层操作，甚至产生不同结果。
- 对可能只能枚举一次、具有副作用或成本较高的序列，避免无意重复枚举。
- `Any()` 通常比 `Count() > 0` 更直接表达“是否存在元素”。
- `First`、`Single`、对应的 `OrDefault` 变体具有不同语义，应根据零个、一个或多个结果的业务约束选择。
- 不要在 LINQ 迭代器中隐藏副作用；优先让查询保持声明式。

### 4.3 表达式树与委托

- `Func<T, bool>` 是可执行委托；`Expression<Func<T, bool>>` 是可检查和转换的表达式树，两者不能视为等价。
- 需要让 LINQ Provider（例如 ORM）翻译查询时，应确认表达式是否能被 Provider 转换。
- 不要假定任意 C# 方法调用都能被表达式树下游翻译。
- 表达式树适用于动态查询构建、规则分析和代码生成等有明确需求的场景；简单逻辑优先使用普通委托或方法。

## 5. 异步编程与并发基础

### 5.1 async/await 与 Task

- I/O 操作优先使用真正的异步 API，避免通过 `Task.Run` 把同步 I/O 包装成异步。
- `async` 方法应在异步调用链中自然传播 `Task` 或 `Task<T>`，避免同步阻塞等待。
- 在应用代码中避免 `.Result`、`.Wait()` 等同步阻塞异步任务的写法，以免造成线程阻塞、死锁或吞吐量下降。
- `async void` 通常只用于必须返回 `void` 的事件处理程序；其他异步方法返回 `Task` 或 `Task<T>`。
- 不要无理由地把所有方法都声明为 `async`；当方法只是直接返回已有 Task 且无需额外逻辑时，可以直接返回该 Task。
- `ValueTask<T>` 适用于经测量或 API 设计确认有必要减少分配的场景。它有消费约束和使用复杂度，不应作为 `Task<T>` 的默认替代品。
- `Task` 表示异步操作，不等同于专用线程。I/O 异步通常不需要为等待操作占用一个工作线程。

### 5.2 CancellationToken

- 可取消的异步操作应在合理的 API 边界接收并向下游传递 `CancellationToken`。
- 调用方取消、超时和业务失败是不同语义，不要将取消一律转换为成功或普通错误。
- 在 CPU 密集型循环中，可按合理粒度检查取消请求。
- 不应随意吞掉 `OperationCanceledException`；需要捕获时应确认令牌和取消来源。
- 传递令牌不代表底层依赖一定支持及时取消，仍需了解具体 API 行为。

### 5.3 并行与并发

- 并发是多个操作在时间上重叠；并行是多个操作同时执行。不要混用两个概念。
- I/O 并发优先使用异步 I/O 和有界并发；CPU 密集型工作才考虑并行计算。
- `Task.WhenAll` 适合等待多个独立任务；任务数量不受控时，应使用有界并发策略，避免一次性创建大量工作。
- `Parallel.ForEach`、PLINQ 等并行 API 需要评估任务粒度、共享状态、取消和异常语义。
- 共享可变状态需要同步或重新设计所有权；优先考虑不可变数据、消息传递或线程隔离。
- `lock` 适合短时间、同步的临界区；不要在 `lock` 内执行 `await`。
- `SemaphoreSlim` 可用于异步互斥或并发限制，但必须正确释放，并明确其作用范围只是当前进程。
- `Interlocked` 适合简单原子操作；复杂多字段不变量通常需要锁或其他同步设计。
- `volatile` 只提供有限的内存可见性语义，不等同于锁，也不保证复合操作原子性。

### 5.4 线程安全与上下文

- 线程安全是类型或操作的具体属性，不要因某个集合或服务“通常被并发使用”就推断它是线程安全的。
- 明确对象由谁创建、谁拥有、谁可以修改，以及是否可能被多个线程共享。
- `AsyncLocal<T>`、ExecutionContext 等上下文传播机制适合逻辑调用上下文，不应被误认为线程局部存储或通用全局状态容器。
- `ConfigureAwait(false)` 的使用应结合应用类型和目标框架判断；现代 ASP.NET Core 通常没有传统 ASP.NET UI 同步上下文问题，但通用库仍应理解上下文捕获语义和调用方环境。
- 不要使用 `Task.Run` 作为解决线程安全、死锁或吞吐量问题的通用办法。

## 6. .NET Runtime、CLR 与内存管理

### 6.1 基本执行模型

- C# 通常编译为 IL 和元数据，由 .NET Runtime 加载和执行。
- JIT 会在运行时将 IL 编译为本机代码；不同部署模式可能使用 ReadyToRun 或 Native AOT 等方式改变编译和执行过程。
- 不要依赖未公开的运行时实现细节，例如对象精确布局、GC 段大小或内部调度策略。
- 运行时实现会随版本、架构和配置变化；只有官方契约保证的行为才能作为稳定设计依据。

### 6.2 垃圾回收

- GC 回收的是不可达的托管对象；对象仍被静态字段、事件订阅、闭包、缓存或其他对象引用时，不会因为业务上“不再需要”而自动回收。
- GC 通常按代管理对象，包含 Gen 0、Gen 1、Gen 2；大型对象通常进入 Large Object Heap（LOH）。
- LOH 的阈值和内部实现细节可能随运行时变化，不应在业务逻辑中依赖固定值。
- GC 负责托管内存回收，不等于自动释放文件句柄、Socket、数据库连接等外部资源。
- 一般不应在业务代码中主动调用 `GC.Collect()`。手动触发 GC 通常无法解决根因，且可能带来暂停和吞吐量成本。
- 区分“托管堆占用”“进程工作集”“本机内存”和“外部资源占用”，它们不是同一个指标。

### 6.3 内存与对象生命周期

- 对象生命周期由可达性决定；事件订阅、静态缓存、长生命周期服务持有短生命周期对象，可能意外延长对象生命周期。
- 闭包会捕获外部变量，可能延长变量及其引用对象的生命周期。
- `Span<T>`、`ReadOnlySpan<T>`、`Memory<T>` 等类型适合特定的内存切片和低分配场景，但需要理解其生命周期限制；`Span<T>` 是 `ref struct`，不能像普通对象一样跨越任意异步边界或存入堆对象。
- `ArrayPool<T>`、`MemoryPool<T>` 可复用缓冲区，但租用和归还必须配对，且归还后不得继续使用该缓冲区。
- `stackalloc` 适合小而有界的临时栈内存，不应使用不受控大小或造成栈溢出的分配。
- 不要仅凭“减少分配”就引入池化、对象复用或复杂内存管理；应先证明其必要性。

## 7. 资源释放与 IDisposable

### 7.1 托管内存与外部资源

GC 管理托管对象内存，但不能保证外部资源在业务所需时间点释放。文件、流、Socket、原生句柄等资源应遵循其所有权和释放约定。

- 使用对象后应按 API 契约及时调用 `Dispose` 或 `DisposeAsync`。
- 对局部拥有的资源优先使用 `using` 或 `await using`。
- 如果一个类型创建并拥有另一个可释放对象，通常应负责级联释放；如果只是借用外部对象，不应擅自释放它。
- 资源所有权转移时，应明确原所有者是否还需要释放。
- 不要把终结器当作常规资源释放方案。

### 7.2 IDisposable 与 IAsyncDisposable

```csharp
using var stream = File.OpenRead(path);
// 使用 stream
```

异步释放资源时：

```csharp
await using var resource = await OpenResourceAsync(cancellationToken);
// 使用 resource
```

- `IDisposable` 用于确定性同步释放；`IAsyncDisposable` 用于释放过程本身需要异步操作的资源。
- `Dispose` 通常应可重复调用而不产生不合理副作用。
- 只有直接拥有非托管资源时才需要认真考虑终结器；通常优先使用 `SafeHandle` 封装原生句柄。
- 对可继承的非 sealed 类型实现释放模式时，遵循当前 Microsoft 官方 Dispose Pattern 指南；不要机械复制旧式模板到所有类型。
- DI 容器、Host 或其他生命周期管理器可能负责释放注册对象，但必须确认对象由谁创建和拥有，不能重复释放或释放借用对象。

## 8. 反射、动态能力与程序集加载

### 8.1 反射

- 反射适合框架基础设施、插件发现、序列化、诊断和确实需要运行时类型检查的场景。
- 普通业务流程优先使用静态类型、接口、泛型和显式注册，避免把反射作为默认调用机制。
- 反射会增加运行时耦合，并可能影响可裁剪性、AOT 兼容性、启动行为和可分析性。
- 使用反射时应明确访问范围、错误处理、缓存策略和安全边界。
- 不要对不可信输入直接执行任意类型加载、构造或方法调用。

### 8.2 动态代码与表达式编译

- `dynamic` 会把部分成员绑定推迟到运行时，适合与动态对象模型或互操作 API 集成的有限场景。
- 不要用 `dynamic` 代替合理的领域类型或泛型设计。
- `Expression.Compile()`、`Reflection.Emit` 等动态代码生成能力可能受 Native AOT 或受限运行环境影响。
- 需要 AOT 或裁剪支持时，优先评估源代码生成、静态注册或显式映射。

### 8.3 AssemblyLoadContext

- 程序集加载、隔离和卸载涉及加载上下文、依赖解析和类型身份。
- 插件架构应明确共享契约程序集、插件依赖版本、隔离边界和卸载条件。
- 同名类型如果来自不同加载上下文，不一定具有相同类型身份。
- `AssemblyLoadContext` 不是安全沙箱；不可信插件需要进程或操作系统级隔离。
- 不要为了普通模块化需求引入复杂的动态程序集加载体系。

## 9. BCL 与常用基础设施

使用 BCL 时优先选择语义清晰、官方支持且与目标框架兼容的 API。

常见主题包括：

- 字符串与文本：`string`、`StringBuilder`、`Rune`、编码和 Unicode。
- 文件与流：`File`、`Directory`、`Path`、`Stream`、异步流操作。
- 时间：`DateTime`、`DateTimeOffset`、`DateOnly`、`TimeOnly`、`TimeSpan`、`TimeZoneInfo`。
- 数值和数学：`decimal`、`BigInteger`、数值解析格式。
- 随机数与标识符：`Random`、密码学随机数 API、Guid。
- 诊断与错误：异常类型、`System.Diagnostics`、诊断事件。
- 并发集合：`ConcurrentDictionary`、`Channel<T>` 等，按具体并发模型选择。

不要仅因某 API 存在就使用它。应检查目标框架、线程安全承诺、资源所有权、输入限制和异常语义。

## 10. JSON 序列化与反序列化

### 10.1 选择序列化库

- 新项目通常优先评估 `System.Text.Json`，它是现代 .NET 的内置 JSON 方案。
- 只有在功能、兼容性、生态或迁移成本确有需要时，才选择或保留 Newtonsoft.Json。
- 不要假定两个库在命名策略、默认值处理、字段支持、引用处理、多态、日期格式和自定义 Converter 上行为完全一致。
- 更换序列化库或选项可能改变外部 JSON 契约，应通过兼容性测试验证。

### 10.2 契约与模型

- 明确 JSON 属性名称、大小写、枚举表示、日期时间格式、数字处理、null 和缺省字段语义。
- 不要直接把内部领域对象暴露为长期稳定的外部 JSON 契约，除非已经评估耦合和兼容性。
- 多态反序列化应采用明确的派生类型注册和判别信息，不应根据不可信输入任意实例化 CLR 类型。
- 对未知字段、未知枚举值和版本差异，按协议需求制定兼容策略。
- 自定义 Converter 应覆盖 null、非法输入、边界值和往返序列化行为。

### 10.3 System.Text.Json Source Generation

- Source Generation 可在编译期生成 JSON 类型元数据，减少运行时反射元数据收集，并帮助 Trimming 和 Native AOT。
- Metadata-based 模式可支持序列化和反序列化；Serialization optimization（fast path）主要优化序列化路径，不应误认为所有场景都能走 fast path。
- 对固定 DTO、AOT、启动敏感或反射受限场景，优先评估源生成上下文。
- 对动态类型集合或开放式对象模型，需评估源生成覆盖范围和运行时回退策略。

示例：

```csharp
using System.Text.Json.Serialization;

[JsonSerializable(typeof(WeatherForecast))]
[JsonSerializable(typeof(List<WeatherForecast>))]
internal partial class AppJsonContext : JsonSerializerContext;
```

```csharp
string json = JsonSerializer.Serialize(
    forecast,
    AppJsonContext.Default.WeatherForecast);
```

具体可用选项和支持范围应以目标框架对应的 System.Text.Json 文档为准。

## 11. 全球化、区域性与日期时间

### 11.1 CultureInfo 与文本格式

- 区分文化相关格式（例如日期、数字、小数点和货币格式）与协议要求的固定格式。
- 面向机器的持久化格式、协议和配置解析，应使用明确且稳定的格式约定，通常避免依赖当前用户区域性。
- 面向用户展示时，可根据用户或应用设置使用合适的 CultureInfo。
- 不要使用当前区域性解析机器生成的数据，除非协议明确规定如此。
- 字符串比较应明确采用序号比较还是文化相关比较；标识符、协议字段和内部键通常适合 Ordinal 语义。
- 需要处理 Unicode 时，不要假设一个 `char` 就是一个完整用户可见字符；必要时考虑 Rune 和文本元素。

### 11.2 日期和时间类型

根据语义选择类型：

| 类型 | 适用语义 |
|---|---|
| `DateTimeOffset` | 表示一个明确时间点，并保留 UTC 偏移量；记录事件时间时通常是优先候选 |
| `DateTime` | 需要表达 UTC、机器本地时间或不带时区的抽象日期时间；必须明确 `Kind` 语义 |
| `DateOnly` | 只有日期，没有时间 |
| `TimeOnly` | 一天中的时间，不包含日期 |
| `TimeSpan` | 时间间隔或持续时间 |
| `TimeZoneInfo` | 时区规则及本地时间与 UTC 之间的转换 |

- `DateTimeOffset` 包含偏移量，但不包含完整时区规则；不能仅凭偏移量推断时区身份或未来夏令时规则。
- 需要按某个地区的时区规则安排未来日程时，应同时保存明确的时区标识，并考虑夏令时和时区规则变化。
- `DateTimeKind.Unspecified` 需要明确解释，不能随意当作 UTC 或本地时间。
- 跨系统传输时间点时，使用明确的 UTC/偏移量语义和标准格式。
- 不要将“日期”“当地营业时间”“时间点”“持续时间”混为同一概念。

## 12. Diagnostics 与 Activity 基础

### 12.1 诊断 API

- `System.Diagnostics` 提供计时、诊断监听、Trace、Activity 等基础能力。
- `DiagnosticSource`/`DiagnosticListener` 可用于发布和订阅诊断事件；事件名称、载荷和兼容性应作为可维护契约设计。
- `ActivitySource` 和 `Activity` 用于表示操作及其上下文，是 .NET 分布式追踪模型的重要组成部分。
- 类库可以在适当位置提供 Activity instrumentation，但不应强制指定最终遥测供应商。
- Activity 的创建、父子关系、标签和状态应反映真实操作语义，避免把敏感数据写入 Tag 或 Baggage。

### 12.2 与可观测性体系的边界

本文只说明基础 API 及类库如何产生诊断信息。OpenTelemetry Collector、Exporter、采样、日志聚合、Metrics/Tracing 后端、告警和生产监控体系归 `engineering-and-delivery.md`。

性能问题定位、采样分析和 Profiling 归 `performance.md`。

## 13. Generic Host 基础

### 13.1 Host 的职责

.NET Generic Host 为应用提供统一的启动、依赖注入、配置、日志、托管服务和生命周期管理能力。它不仅适用于 ASP.NET Core，也适用于 Worker Service 和 Console 等应用。本文只介绍 Host 的基础运行机制；CLI 应用的命令组织、参数解析、交互和输入输出设计参考 `cli-development.md`。

- 新项目优先评估现代 `HostApplicationBuilder` / `IHostApplicationBuilder` 模式。
- 维护既有项目时，`IHostBuilder` 仍然是有效选择，不应为了 API 风格统一而无必要重写。
- 使用 Host 时明确应用启动、后台服务启动、停止和取消的生命周期。
- `IHostedService`、`BackgroundService` 的框架集成和 ASP.NET Core 托管行为详见 `aspnetcore.md`。
- 配置来源、环境隔离、Secret 管理和部署配置策略详见 `engineering-and-delivery.md`。

### 13.2 何时使用

- Console 应用需要统一配置、日志和 DI。
- 后台进程需要托管服务和优雅停止。
- 多种应用形态希望共享 Host 级基础设施。

不要为了一个非常简单、没有生命周期管理需求的短脚本强制引入完整 Host。

## 14. Roslyn Analyzer 与 Source Generator

### 14.1 Analyzer

- Analyzer 用于在编译期间分析代码并报告诊断，适合编码规则、潜在错误和 API 使用约束。
- 优先采用现有官方 Analyzer 或成熟规则集；自定义 Analyzer 应针对重复出现且值得自动检查的问题。
- 诊断规则应尽量准确、可理解，并提供合理的 Code Fix（如果适用）。
- 不要把团队个人偏好全部转化为强制编译错误。

### 14.2 Source Generator

- Source Generator 在编译期间基于语法、符号和附加文件生成源代码，适合消除重复样板代码或构建静态元数据。
- 生成代码应保持可诊断、可预测，并避免依赖不稳定的编译器内部实现。
- 优先使用增量生成器（Incremental Generator）模型，减少不必要的重复计算。
- 生成器应正确处理命名空间、可访问性、泛型、嵌套类型和多目标框架等情况。
- 不应为了少量重复代码引入自定义生成器及其维护成本。

## 15. Trimming 与 Native AOT

### 15.1 Trimming

- Trimming 会根据静态分析结果移除被认为不可达的代码和元数据，以减小发布产物。
- 反射、动态程序集加载、序列化和依赖运行时发现的代码可能无法被静态分析完整识别。
- 关注 ILLink 分析器警告，不要通过全局抑制警告来掩盖兼容性问题。
- 必要时使用官方提供的注解表达反射需求，例如 `DynamicallyAccessedMembers`、`DynamicDependency`，但应尽量保持需求范围精确。
- 先验证依赖库的 trimming 兼容性，再决定是否启用裁剪。

### 15.2 Native AOT

- Native AOT 在发布时将应用编译为目标平台的本机代码，运行时不使用 JIT。
- 可能带来启动时间、内存占用和部署形态方面的收益，但收益取决于应用类型和工作负载。
- Native AOT 有平台、架构、动态代码、反射和依赖库方面的限制。
- 需要特别检查 JSON 序列化、反射、动态代理、运行时代码生成、插件加载和第三方依赖。
- 使用 AOT 分析器和实际发布测试验证兼容性；不能只凭普通 Debug/Release 构建成功就认定 AOT 可用。
- Native AOT 是部署和架构选择，不是所有 .NET 项目的默认优化开关。

### 15.3 决策原则

在选择 Trimming 或 Native AOT 前，先明确目标：减小产物、缩短启动时间、降低内存、满足受限运行环境，还是减少运行时依赖。随后验证应用和依赖的兼容性，并通过实际发布产物进行功能测试和测量。

Native AOT 的性能收益评估可参考 `performance.md`；发布和部署配置可参考 `engineering-and-delivery.md`。

## 16. 实践检查清单

- 是否确认最新 C# 语法在目标 Target Framework 上可用？
- 是否避免把 `IEnumerable<T>` 当作一定可重复枚举或一定已物化的集合？
- 是否避免把 `IReadOnlyList<T>` 等只读接口误认为底层集合不可变？
- 是否避免用 `Task.Run` 包装同步 I/O 来伪造异步？
- 是否避免通过 `.Result` / `.Wait()` 阻塞异步调用链？
- 是否正确传递并处理 `CancellationToken`？
- 是否避免把 `volatile` 当作复合操作的线程安全保证？
- 是否避免依赖 GC 在特定时间释放外部资源？
- 是否避免在业务代码中无理由调用 `GC.Collect()`？
- 是否正确区分资源所有权、借用关系和 Dispose 责任？
- 是否避免把反射或动态代码作为普通业务逻辑的默认实现？
- JSON 契约是否明确处理 null、枚举、日期、多态和未知字段？
- 日期时间类型与时区语义是否匹配实际业务含义？
- 诊断事件和 Activity 是否不包含敏感数据？
- 启用 Trimming/AOT 前是否检查警告、依赖兼容性并测试发布产物？

## 17. 官方资料

以下链接优先指向 Microsoft 官方文档。具体 API 行为应进一步查阅对应目标框架版本的 API Reference。

### C# 与版本

- [C# language reference](https://learn.microsoft.com/dotnet/csharp/language-reference/)
- [C# language versioning](https://learn.microsoft.com/dotnet/csharp/language-reference/language-versioning)
- [What's new in C#](https://learn.microsoft.com/dotnet/csharp/whats-new/)

### .NET Runtime、GC 与资源管理

- [.NET Runtime](https://learn.microsoft.com/dotnet/core/runtime/)
- [Fundamentals of garbage collection](https://learn.microsoft.com/dotnet/standard/garbage-collection/fundamentals)
- [Implement a Dispose method](https://learn.microsoft.com/dotnet/standard/garbage-collection/implementing-dispose)
- [The managed thread pool](https://learn.microsoft.com/dotnet/standard/threading/the-managed-thread-pool)
- [Asynchronous programming scenarios](https://learn.microsoft.com/dotnet/csharp/asynchronous-programming/async-scenarios)

### JSON

- [System.Text.Json overview](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/overview)
- [How to use source generation in System.Text.Json](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/source-generation)
- [How to serialize properties of derived classes with System.Text.Json](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/polymorphism)
- [Choose reflection or source generation in System.Text.Json](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/reflection-vs-source-generation)

### 日期时间与全球化

- [Choose between DateTime, DateOnly, DateTimeOffset, TimeSpan, TimeOnly, and TimeZoneInfo](https://learn.microsoft.com/dotnet/standard/datetime/choosing-between-datetime)
- [Globalization and localization](https://learn.microsoft.com/dotnet/core/extensions/globalization)

### Diagnostics、Host 与代码生成

- [.NET distributed tracing](https://learn.microsoft.com/dotnet/core/diagnostics/distributed-tracing)
- [.NET Generic Host](https://learn.microsoft.com/dotnet/core/extensions/generic-host)
- [Roslyn source generators overview](https://learn.microsoft.com/dotnet/csharp/roslyn-sdk/source-generators-overview)

### Trimming 与 Native AOT

- [Prepare .NET libraries for trimming](https://learn.microsoft.com/dotnet/core/deploying/trimming/prepare-libraries-for-trimming)
- [Native AOT deployment](https://learn.microsoft.com/dotnet/core/deploying/native-aot/)
- [.NET releases and support](https://learn.microsoft.com/dotnet/core/releases-and-support)

---

## 维护说明

- 本文件维护语言和运行时基础机制，不维护其他参考文件的完整专题指南。
- 版本相关结论应在更新时重新核对官方文档，尤其是 C# 语言版本、目标框架支持、JSON 行为、Trimming 和 Native AOT 限制。
- 当官方文档、目标框架行为或项目实际约束发生变化时，应更新相关章节和链接，并检查是否影响其他参考文件的职责边界。
