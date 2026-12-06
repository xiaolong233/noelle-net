# ASP.NET Core

> 本文是 `dotnet-engineer` 的参考文件，先读 §1“定位与范围”，再按需跳转。

## 1. 定位与范围

本文档说明 ASP.NET Core 及其相关框架能力的设计原则和实践方式。

重点关注框架 API 的正确使用、应用程序组织、请求处理流程、依赖注入、配置和常见 Web 应用能力。

主要覆盖：

- ASP.NET Core Web API、MVC、Minimal API。
- 依赖注入和服务生命周期。
- Middleware、Filters 和请求处理管道。
- 配置系统和 Options。
- 异常处理和日志。
- 身份认证与授权框架集成。
- SignalR、HostedService、后台任务。
- Blazor、gRPC。
- 本地化、健康检查、限流和缓存。
- CORS、Antiforgery、Session 和静态文件。

HTTP API 契约设计参考 `api-design.md`；安全原理和协议语义参考 `security.md`。

## 2. 应用程序组织

### 2.1 Host 与应用入口

ASP.NET Core 6+ 的默认入口是 minimal hosting：

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
var app = builder.Build();
app.MapControllers();
app.Run();
```

- `WebApplicationBuilder` 同时暴露 `Services`、`Configuration`、`Logging`、`Host`、`WebHost`，基础设施注册走 `builder.Services`。
- `Startup` + `Host.CreateDefaultBuilder` 是兼容路径，仍可使用，但新项目不应默认采用。
- Host 负责应用生命周期、依赖注入、配置、日志、Web Server 和后台服务。
- 保持 Host 配置清晰，避免将大量业务实现直接放在启动代码中。
- 可以通过扩展方法组织基础设施注册，但应保证注册过程可追踪、依赖关系明确，不要将所有配置隐藏在难以理解的自动化机制中。

### 2.2 Controller 与 Minimal API

Controller 和 Minimal API 都是 ASP.NET Core 支持的 HTTP 端点组织方式。

选择时考虑：

- 项目规模。
- API 复杂度。
- 团队习惯。
- 过滤器和模型绑定需求。
- API 文档和版本管理。
- 现有项目组织方式。

不要仅凭代码行数或所谓性能优势决定使用哪一种。

避免在同一个项目中无明确理由地混合多种端点组织方式。

### 2.3 应用层与 Web 层

HTTP 层负责：

- 接收请求。
- 参数绑定。
- 输入验证。
- 调用应用服务或处理器。
- 将结果映射为 HTTP 响应。

不要将大量业务规则放入 Controller 或 Endpoint Handler。

也不要为了形式上的分层而创建大量没有实际职责的包装类。

## 3. 依赖注入

### 3.1 内置 DI 容器

优先使用 Microsoft.Extensions.DependencyInjection。

常见注册方式：

- `AddSingleton`
- `AddScoped`
- `AddTransient`

生命周期选择应根据服务状态和依赖关系决定。

### 3.2 生命周期

**Singleton**

适合无请求状态、可安全并发访问的共享服务。

注意：

- 必须考虑线程安全。
- 不应直接依赖 Scoped 服务。
- 不应保存请求级状态。
- 不应长期持有需要及时释放的请求资源。

**Scoped**

通常适用于请求范围内的服务，例如：

- DbContext。
- 请求级应用服务。
- 请求上下文相关服务。

**Transient**

适用于轻量、无共享状态且不需要跨调用保持状态的服务。

### 3.3 Captive Dependency

避免长生命周期服务持有短生命周期服务。

例如 Singleton 直接依赖 Scoped 服务，可能导致请求级对象被错误地长期持有。

确实需要在后台或 Singleton 服务中使用 Scoped 服务时，应通过 `IServiceScopeFactory` 创建明确的作用域。

### 3.4 注入原则

- 优先构造函数注入。
- 依赖应显式声明。
- 避免 Service Locator。
- 避免无明确理由的属性注入。
- 避免通过静态全局容器获取服务。
- 不为每个类都创建接口。

自动注册和程序集扫描可以使用，但必须保证注册范围和行为可理解。

## 4. 配置与 Options

### 4.1 IConfiguration

ASP.NET Core 配置系统支持多种配置源，例如：

- JSON 文件。
- 环境变量。
- 命令行参数。
- Secret Store。
- 自定义配置提供程序。

配置提供程序之间存在覆盖关系，应明确配置优先级。

### 4.2 Options 模式

优先使用强类型 Options 表达具有明确结构的配置。

常见接口：

- `IOptions<T>`
- `IOptionsSnapshot<T>`
- `IOptionsMonitor<T>`

选择时考虑：

- 是否需要请求范围内读取。
- 是否需要监听配置变化。
- 配置是否会在运行期间动态更新。
- 服务生命周期。

### 4.3 配置验证

对关键配置进行验证，例如：

- 数据库连接字符串。
- 外部服务地址。
- 密钥和证书配置。
- 超时时间。
- 限制值。
- 必填参数。

可以使用 DataAnnotations 或自定义验证。

对于关键配置，考虑在启动时验证，避免应用运行后才暴露配置错误。

### 4.4 配置安全

- 不将密钥提交到源代码仓库。
- 不将敏感配置写入普通日志。
- 开发环境 Secret Store 不等同于生产环境密钥管理方案。
- 生产环境应使用适当的 Secret 管理机制。

环境配置策略参考 `engineering-and-delivery.md`。

## 5. Middleware 与请求管道

### 5.1 Middleware

Middleware 用于处理 HTTP 请求和响应，是 ASP.NET Core 请求管道的基础组成部分。

适合处理：

- 请求日志。
- Trace 和 Correlation。
- 异常处理。
- 身份认证。
- 授权。
- CORS。
- 限流。
- 响应处理。

### 5.2 执行顺序

`Use*` 中间件的注册顺序就是执行顺序：请求阶段按注册顺序正向执行，响应阶段按逆序回传。

```
异常处理 → HSTS → HTTPS 重定向 → 静态文件 → 路由 → CORS → 认证 → 授权 → 限流 → 端点
```

- 异常处理放在最外层，才能捕获后续管道抛出的异常。
- CORS 必须位于 `UseRouting` 之后、`UseAuthorization` 与端点之前；位置错误会让预检请求拿不到 CORS 头。
- 认证先于授权，授权先于业务端点。
- 端点级限流策略要求 `UseRateLimiter` 位于 `UseRouting` 之后。放在认证/授权之后可以按用户维度限流；放在之前则更早拒绝匿名流量，代价是未认证请求也会计入限额。
- 短路（不调用 `next`）会跳过后续中间件；响应阶段逆序，意味着外层中间件最后处理响应。

真正需要分析的不是“位置是否可信”，而是中间件是否短路、是否在响应阶段改写内容、是否重复读取请求 Body。

### 5.3 自定义 Middleware

设计自定义 Middleware 时：

- 只承担明确的横切职责。
- 避免直接承载复杂业务逻辑。
- 正确处理 RequestDelegate。
- 不重复读取不可重复读取的请求 Body。
- 正确处理 Response Body 替换。
- 注意异常传播。
- 避免不必要的缓冲和内存分配。

## 6. Filters 与 Endpoint Filters

Filters 用于在特定 MVC 或 Endpoint 执行阶段介入处理。

MVC 常见 Filter：

- Authorization Filter。
- Resource Filter。
- Action Filter。
- Exception Filter。
- Result Filter。

Minimal API 支持 Endpoint Filters。

选择时应区分：

- 全局请求处理：Middleware。
- MVC Action 执行过程：MVC Filter。
- Minimal API 端点执行：Endpoint Filter。

不要将 Filter 当成所有业务逻辑的统一承载层。

## 7. 异常处理

### 7.1 统一异常处理

优先考虑 ASP.NET Core 提供的异常处理能力，例如：

- `IExceptionHandler`
- `IProblemDetailsService`
- `UseExceptionHandler`

将异常转换为一致的 HTTP 错误响应。

### 7.2 异常分类

根据应用实际情况区分：

- 请求验证错误。
- 业务规则错误。
- 资源不存在。
- 资源冲突。
- 权限错误。
- 系统内部错误。
- 外部依赖错误。

具体 HTTP 状态码应依据 API 契约和实际语义决定，不应机械映射。

### 7.3 处理原则

- 不向客户端暴露内部堆栈。
- 保留服务端诊断信息。
- 避免重复记录异常。
- 不将所有异常统一转换为成功响应。
- 不通过异常替代正常业务分支。

ProblemDetails 的字段和 API 错误契约参考 `api-design.md`。

## 8. 日志与诊断

### 8.1 ILogger

使用 `ILogger<T>` 记录结构化日志。

优先使用模板参数，而不是提前字符串拼接。

日志应包含必要的上下文，例如：

- 业务标识。
- 请求标识。
- 操作名称。
- 关键状态。
- 异常信息。

避免记录密码、Token、证件号码等敏感数据。

### 8.2 日志级别

合理使用：

- Trace
- Debug
- Information
- Warning
- Error
- Critical

不要将所有业务异常都记录为 Error，也不要将真正的系统故障记录为 Information。

集中日志、Metrics、Tracing 和 OpenTelemetry 体系参考 `engineering-and-delivery.md`。

## 9. 身份认证与授权集成

ASP.NET Core 提供认证和授权基础设施。

常见组件：

- Authentication Scheme。
- Authentication Handler。
- ClaimsPrincipal。
- Authorization Policy。
- Authorization Handler。
- Authorization Requirement。
- ASP.NET Core Identity。

### 9.1 Authentication

认证负责确定请求主体及其身份信息。

应正确配置：

- 默认认证 Scheme。
- Challenge Scheme。
- Forbid 行为。
- Token 或 Cookie 验证方式。
- 认证事件和失败处理。

JWT Bearer 的最小配置：

```csharp
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;   // 保留原始 claim 名称，避免被映射改写
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "https://id.example.com",
            ValidateAudience = true,
            ValidAudience = "orders-api",
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidAlgorithms = ["RS256"],
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });
```

常见错误配置：关闭 `ValidateAudience`、不限制 `ValidAlgorithms`、保留默认 `ClockSkew`（5 分钟）、把 ID Token 当 Access Token 使用（应校验 `typ` / `token_use`）。

### 9.2 Authorization

授权负责判断当前主体是否可以执行操作。

优先使用 Policy-Based Authorization 表达权限规则。

复杂权限可以通过自定义 Requirement 和 Handler 实现。

不要仅依赖前端隐藏菜单或按钮控制权限。

OAuth2、OIDC、JWT、Token 生命周期等协议概念参考 `security.md`。

OpenIddict 的具体配置应以目标版本官方文档为准。

## 10. SignalR

SignalR 用于实现服务端与客户端之间的实时通信。

常见场景：

- 消息通知。
- 实时状态推送。
- 在线状态。
- 实时协作。

设计时关注：

- Hub 职责。
- 用户和连接映射。
- Group 管理。
- 认证和授权。
- 多实例部署。
- 消息持久化。
- 断线重连。
- 消息可靠性。

不要将 SignalR 连接本身当成可靠消息存储。

需要跨实例广播时，应评估适合的扩展方案。

## 11. HostedService 与后台任务

常见抽象：

- `IHostedService`
- `BackgroundService`

适合：

- 定时任务。
- 消息消费。
- 后台数据处理。
- 长期运行的系统任务。

### 11.1 生命周期

后台服务应：

- 正确响应 CancellationToken。
- 在停止时释放资源。
- 避免阻塞 Host 关闭。
- 正确管理依赖作用域。
- 对长期运行循环设置适当的异常处理。

### 11.2 任务可靠性

HostedService 不自动提供任务持久化和分布式调度能力。

需要可靠任务执行时，应考虑持久化任务队列或专用调度系统。

多实例部署时，注意避免任务重复执行。

## 12. 本地化

ASP.NET Core 本地化通常涉及：

- `RequestLocalizationMiddleware`
- `CultureInfo`
- `IStringLocalizer<T>`
- `IHtmlLocalizer<T>`

需要明确：

- 支持哪些文化标识。
- 默认文化。
- 文化选择优先级。
- 请求文化来源。
- 日期、数字和货币格式。
- 资源文件组织方式。

不要将用户界面语言与业务数据本身的语言混为一谈。

## 13. 健康检查与限流

### 13.1 Health Checks

健康检查可以区分：

- Liveness：进程是否仍然运行。
- Readiness：应用是否具备接收流量的条件。

数据库、消息队列等依赖检查应根据部署和路由策略合理配置。

避免将所有外部依赖故障都直接映射为进程不健康。

### 13.2 Rate Limiting

ASP.NET Core 提供限流中间件（.NET 7+），可选策略：Fixed Window、Sliding Window、Token Bucket、Concurrency Limiter。

最小配置：

```csharp
builder.Services.AddRateLimiter(options =>
{
    // 默认拒绝状态码是 503，API 契约通常要求 429
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("api", o =>
    {
        o.PermitLimit = 100;
        o.Window = TimeSpan.FromMinutes(1);
        o.QueueLimit = 0;
    });
});

app.UseRateLimiter();
app.MapGet("/api/orders", () => Results.Ok()).RequireRateLimiting("api");
```

- 默认 `RejectionStatusCode` 是 503；需要 429、`Retry-After` 或自定义响应体时显式设置 `RejectionStatusCode` 或 `OnRejected`。
- 计数器默认在进程内存中：多实例部署时实际阈值 = 单实例配置 × 实例数，应改用网关限流或共享存储。
- 限流维度（用户、IP、租户、路由）应写入设计文档，而不是只在代码里配一个固定窗口。

## 14. 缓存与响应优化

ASP.NET Core 提供多种缓存能力：

- IMemoryCache。
- Distributed Cache。
- Response Caching。
- Output Caching。

应区分数据缓存和 HTTP 响应缓存。

使用缓存时考虑：

- 缓存 Key。
- 过期策略。
- 数据一致性。
- 缓存失效。
- 多实例共享。
- 敏感数据。
- 用户隔离。

不要缓存未经授权隔离的用户响应。

## 15. CORS、CSRF 与其他 Web 安全能力

### 15.1 CORS

CORS 是浏览器跨域访问控制机制，不是身份认证或授权机制。

最小配置：

```csharp
builder.Services.AddCors(options =>
{
    options.AddPolicy("web", policy => policy
        .WithOrigins("https://app.example.com")
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});

app.UseCors("web");   // 必须在 UseRouting 之后、UseAuthorization 之前
```

- `AllowAnyOrigin()` 与 `AllowCredentials()` 不能同时使用：构建策略时会抛 `InvalidOperationException`，因为 `*` 与凭据在协议上不兼容。需要凭据时必须逐个列出 Origin。
- 预检请求本身不携带凭据，但浏览器会根据 `Access-Control-Allow-Credentials` 决定是否在真实请求中发送凭据。
- 把请求的 Origin 反射回响应（“echo origin”）等于放开所有站点，必须配合白名单校验。
- 允许的 Origin、Method、Header 应按实际前端站点收敛，不要直接复制开发环境配置到生产。

### 15.2 Antiforgery

使用 Cookie 身份认证且存在跨站请求风险时，应配置 Antiforgery：`AddAntiforgery()` + `UseAntiforgery()`（.NET 8 起对绑定 `[FromForm]`、`IFormFile` 的端点自动校验），前端需正确携带令牌。

具体威胁模型和 CSRF 原理参考 `security.md`。

### 15.3 Cookie 与 Session

- 身份 Cookie 的 `SecurePolicy` 默认是 `SecurePolicy.SameAsRequest`：通过 HTTP 访问时不会带 `Secure`。生产应显式设为 `CookieSecurePolicy.Always`，并配合 `UseHttpsRedirection()` 与 HSTS。
- 应逐项确认 `HttpOnly`、`SameSite`、`Domain`、过期时间；高安全场景使用 `__Host-` 前缀。
- Session 需要 `AddSession()` + `UseSession()`；多实例部署必须使用共享的 `IDistributedCache`（`AddDistributedMemoryCache` 只在单机有效）。
- 不要把 Session 当作通用业务数据库。

## 16. Blazor 与 gRPC

### 16.1 Blazor

Blazor 适合使用 .NET 技术构建交互式 Web UI。

选择具体托管和交互模式时，应考虑：

- 客户端运行环境。
- 服务端资源消耗。
- 网络延迟。
- 身份认证。
- 状态管理。
- 部署模式。
- SEO 和首屏加载需求。

不要默认 Blazor 适用于所有前端场景。

### 16.2 gRPC

gRPC 适合强类型、高效的服务间通信。

关注：

- Protobuf 契约。
- 服务版本兼容性。
- Deadline。
- Cancellation。
- Metadata。
- 错误状态。
- Streaming。
- 认证和授权。

不要将 gRPC 与普通 REST API 的设计约束混为一谈。

## 17. 其他常见能力

根据需求合理使用：

- WebSocket。
- 静态文件。
- Response Compression。
- Output Caching。
- 文件上传和下载。
- HTTP 请求体大小限制。
- 请求超时。
- 请求头和响应头控制。

对大文件上传和下载，应考虑流式处理，避免不必要的完整内存缓冲。

## 18. OpenAPI

OpenAPI 文档应由端点元数据生成，而不是手工维护。

.NET 9 起的基线：

```csharp
builder.Services.AddOpenApi();   // Microsoft.AspNetCore.OpenApi
// ...
app.MapOpenApi();                // 默认输出 /openapi/v1.json
```

- .NET 9 起 Web API 模板改用内置的 `Microsoft.AspNetCore.OpenApi`，Swashbuckle 不再是默认；需要 Swagger UI 时自行引入 UI 包，或由独立文档站点消费生成的文档。
- 构建期生成：`Microsoft.Extensions.ApiDescription.Server` 可在构建时输出文档文件，便于在 CI 中做契约审查；具体属性名和版本以官方文档为准。
- 文档只描述“声明出来的契约”。认证要求、错误响应（ProblemDetails）、弃用标记、示例值需要在端点元数据中显式声明，否则文档与实际行为不一致。
- 契约设计原则（资源、状态码、DTO）见 `api-design.md` §14；本节只讲框架侧的生成与暴露。

验收判据：

- 文档能随构建产物生成，并与实际路由一致。
- 认证方案、错误响应、分页参数在文档中可见。
- 文档未暴露内部字段或仅限内部使用的端点。

## 19. 实践检查清单

- 是否明确 Host 和应用层职责？
- DI 生命周期是否正确？
- 是否存在 Captive Dependency？
- Middleware 顺序是否正确？
- 异常处理是否统一？
- 配置是否经过验证？
- 是否正确处理 CancellationToken？
- 后台任务是否具备明确的生命周期管理？
- 认证与授权是否正确分离？
- 是否避免记录敏感信息？
- 缓存是否考虑用户隔离和一致性？
- 健康检查是否符合部署需求？
- 是否考虑多实例部署？
- 是否符合目标 ASP.NET Core 版本？

## 20. 官方资料

- [ASP.NET Core 文档](https://learn.microsoft.com/aspnet/core/)
- [.NET 依赖注入](https://learn.microsoft.com/dotnet/core/extensions/dependency-injection)
- [.NET 配置](https://learn.microsoft.com/dotnet/core/extensions/configuration)
- [.NET Options](https://learn.microsoft.com/dotnet/core/extensions/options)
- [ASP.NET Core 安全](https://learn.microsoft.com/aspnet/core/security/)
- [ASP.NET Core SignalR](https://learn.microsoft.com/aspnet/core/signalr/)
- [ASP.NET Core gRPC](https://learn.microsoft.com/aspnet/core/grpc/)

---

## 维护说明

- 本文只维护“定位与范围”中声明的主题，其他主题由对应参考文件负责。
- 版本相关结论（TFM、包版本、API 行为、默认值）更新时应重新核对官方文档，并同步更新“官方资料”。
- 修改后检查：交叉引用是否有效、检查清单是否与正文一致、是否与其他文件产生职责重叠。