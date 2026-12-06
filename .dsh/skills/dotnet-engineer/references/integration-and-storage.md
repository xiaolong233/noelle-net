# 系统集成与存储

> 本文是 `dotnet-engineer` 的参考文件，先读 §1“定位与范围”，再按需跳转。

## 1. 定位与范围

本文档关注 .NET 应用与外部系统的集成，以及缓存、文件和对象存储的使用。

主要覆盖：

- HttpClient、IHttpClientFactory。
- 第三方 HTTP API。
- Redis。
- 缓存策略和一致性。
- 文件系统。
- MinIO、Amazon S3 和 S3 兼容存储。
- SMTP、邮件和短信服务。
- 第三方 SDK。
- Webhook。
- 对象元数据、标签和生命周期。

分布式调用的可靠性原则参考 `distributed-systems.md`。

## 2. 系统集成原则

### 2.1 明确集成边界

外部系统应被视为独立的技术边界。

集成设计应明确：

- 调用协议。
- 数据契约。
- 身份认证方式。
- 超时。
- 错误处理。
- 重试策略。
- 限流。
- 版本兼容。
- 监控和日志。

不要让外部系统的数据结构直接渗透到整个领域模型。

### 2.2 适配器模式

对于重要的外部依赖，可以通过 Adapter 隔离第三方 SDK 或协议细节。

例如：

- `IPaymentGateway`
- `IFileStorage`
- `IEmailSender`
- `ISmsSender`

抽象应表达业务所需能力，而不是简单复制第三方 SDK 的所有 API。

不需要为每一个简单外部调用都创建复杂的适配层。

## 3. HttpClient 与 IHttpClientFactory

### 3.1 推荐使用方式

通常优先使用 `IHttpClientFactory` 管理 HttpClient。

它可以帮助管理：

- Handler 生命周期。
- 连接池。
- DNS 更新相关问题。
- 命名客户端。
- 类型化客户端。
- DelegatingHandler。

避免在高频请求中反复创建和释放底层 HttpClient Handler。

### 3.2 Named Client

适合多个外部服务具有不同配置的情况。

例如：

- 不同 BaseAddress。
- 不同认证方式。
- 不同超时时间。
- 不同默认请求头。

### 3.3 Typed Client

适合将某个外部 API 封装成明确的服务类型。

例如：

```csharp
// 注册
builder.Services.AddHttpClient<PaymentApiClient>(client =>
{
    client.BaseAddress = new Uri("https://pay.example.com/api/v1/");   // 结尾斜杠不可省
    client.Timeout = TimeSpan.FromSeconds(10);
});

public sealed class PaymentApiClient(HttpClient httpClient)
{
    public async Task<PaymentResult> CreateAsync(
        CreatePaymentRequest request,
        CancellationToken cancellationToken)
    {
        // 相对路径：以 BaseAddress 的 /api/v1/ 为基准，不要写前导斜杠
        using var response = await httpClient.PostAsJsonAsync(
            "payments",
            request,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            // 按状态码区分：可重试的 5xx/429、不可重试的 4xx、以及业务错误体
            throw await PaymentApiException.CreateAsync(response, cancellationToken);
        }

        return await response.Content.ReadFromJsonAsync<PaymentResult>(
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException(
                "The payment API returned an empty response.");
    }
}
```

示例仅用于说明结构；错误分类、认证、重试与超时策略仍需按外部 API 契约实现（韧性策略见 `distributed-systems.md` §13）。`EnsureSuccessStatusCode()` 会把 4xx/5xx 统一转成 `HttpRequestException`，只适用于“失败即整体失败”的场景。

### 3.4 DelegatingHandler

适合实现：

- 统一请求头。
- Trace 信息传播。
- Token 注入。
- 请求日志。
- 特定协议处理。

不要在 Handler 中隐藏复杂业务逻辑。

### 3.5 生命周期与常见陷阱

`IHttpClientFactory` 创建短生命周期的 `HttpClient`，并按客户端名称池化、管理 `HttpMessageHandler`。Handler 生命周期与 `HttpClient` 实例生命周期不同，使用时应注意以下边界。

**Typed Client 不应被 Singleton 长期持有**

Typed Client 通常注册为 Transient，并持有创建时注入的 `HttpClient`。如果将 Typed Client 注入 Singleton 并长期保存，它可能超过 Handler 的预期生命周期，导致连接无法按预期轮换，影响 DNS 更新。

如果 Singleton 需要调用外部 HTTP 服务，可以考虑注入 `IHttpClientFactory`，在需要时通过 `CreateClient` 获取客户端；也可以在明确采用长生命周期客户端的方案时配置 `SocketsHttpHandler.PooledConnectionLifetime`。

**CookieContainer 可能被共享或丢失**

`IHttpClientFactory` 池化 Handler。同一命名客户端的多个 `HttpClient` 可能复用同一个 Handler，因此也可能共享其 `CookieContainer`。这可能导致不同调用方之间意外共享 Cookie。

当 Handler 被回收并替换时，原 Handler 中的 CookieContainer 也会随之丢弃，可能造成 Cookie 丢失。

如果业务依赖隔离的 Cookie 会话或要求精确控制 Cookie 生命周期，应评估是否适合使用 `IHttpClientFactory` 默认的 Handler 池化方式；不要在未评估隔离边界的情况下共享命名客户端。

**Handler DI Scope 不等于请求 Scope**

工厂为 Handler 创建的 DI Scope 与 ASP.NET Core 的请求 Scope 相互独立，Handler 及其依赖可能跨多个请求复用。因此：

- 不要在 Handler 中缓存 `HttpContext`、当前用户或其他请求级状态。
- 谨慎向 Handler 注入 Scoped 服务，避免把一个请求的数据带入另一个请求。
- 需要请求级信息时，应通过明确的请求消息数据或合适的 DelegatingHandler 设计传递，并保证不跨请求保存。

**不要把 Handler 生命周期当作连接生命周期的简单等价物**

长生命周期 `HttpClient` 也是可行方案，但应为底层 `SocketsHttpHandler` 配置合理的 `PooledConnectionLifetime`，以便连接定期重建并重新解析 DNS。选择工厂短生命周期客户端或长生命周期客户端，应根据 Cookie、代理、连接池、DNS 和依赖注入生命周期要求决定。

## 4. 外部 HTTP API

### 4.1 契约隔离

外部 API DTO 应与内部业务模型区分。

避免：

- 直接使用外部 SDK 模型作为领域实体。
- 将外部字段命名传播到所有内部模块。
- 让第三方 API 的版本变化影响整个应用。

### 4.2 超时

外部请求应具有明确超时。

考虑：

- 连接超时。
- 整体请求超时。
- 业务截止时间。
- CancellationToken。

不要为所有外部服务设置一个不加区分的超长超时。

### 4.3 错误处理

区分：

- 网络错误。
- 超时。
- HTTP 非成功状态。
- 外部业务错误。
- 响应格式错误。
- 认证失败。

不要将所有外部 API 错误都转换为同一种业务异常。

### 4.4 重试

具体重试策略应参考 `distributed-systems.md`。

在 HttpClient 中实现重试时，还应考虑：

- 请求是否幂等。
- Body 是否可以重新发送。
- 是否已经部分执行。
- Retry-After。
- 总调用时间预算。

不要无条件重试所有 POST 请求。

## 5. Redis

Redis 可用于：

- 缓存。
- 临时状态。
- 分布式计数。
- 限流。
- 会话数据。
- 排行榜。
- 简单队列。
- 分布式协调。

Redis 不应被默认当作关系型数据库的替代品。

### 5.1 数据结构选择

根据访问模式选择：

- String。
- Hash。
- List。
- Set。
- Sorted Set。
- Stream。
- Bitmap。
- HyperLogLog。

选择时考虑：

- 查询模式。
- 更新方式。
- 内存占用。
- 数据规模。
- 过期策略。
- 持久化要求。

不要仅因为 Redis 支持某种数据结构就强行使用。

### 5.2 Key 设计

建议统一命名规则，例如：

`{application}:{module}:{resource}:{identifier}`

Key 应体现：

- 应用或系统。
- 模块。
- 资源类型。
- 业务标识。

注意：

- Key 长度。
- 命名冲突。
- 多租户隔离。
- 版本演进。
- 过期策略。

不要将敏感信息直接放入 Key。

### 5.3 过期策略

为临时数据设置合理 TTL。

注意：

- 是否需要固定过期时间。
- 是否需要滑动过期。
- 是否存在大量 Key 同时过期。
- 是否需要主动清理。
- 是否允许永久存在。

不要将 TTL 作为唯一的数据正确性保障。

## 6. 缓存设计

### 6.1 Cache-Aside

常见流程：

1. 读取缓存。
2. 缓存不存在时读取数据源。
3. 写入缓存。
4. 返回结果。

更新时通常先更新数据源，再删除或更新缓存。

应结合业务一致性要求确定具体顺序。

### 6.2 缓存一致性

缓存与数据库通常不是同一个事务边界。

需要考虑：

- 数据更新后缓存何时失效。
- 并发读取和更新。
- 缓存重建。
- 更新失败。
- 多实例。
- 延迟删除。

不要宣称简单删除缓存就能在所有并发条件下保证强一致性。

### 6.3 缓存穿透、击穿和雪崩

**穿透**

大量请求访问不存在的数据。

可以考虑：

- 空值缓存。
- 布隆过滤器。
- 参数校验。
- 限流。

**击穿**

热点 Key 失效后大量请求同时访问数据源。

可以考虑：

- Single Flight。
- 互斥重建。
- 热点 Key 提前刷新。
- 逻辑过期。

**雪崩**

大量 Key 同时失效或缓存整体不可用。

可以考虑：

- TTL 随机化。
- 多级缓存。
- 限流。
- 降级。
- 缓存预热。

### 6.4 缓存失效

缓存失效通常比缓存写入更难。

应明确：

- 谁负责失效。
- 何时失效。
- 是否需要主动通知。
- 是否需要版本号。
- 是否存在延迟一致性窗口。

### 6.5 本地缓存与分布式缓存

本地缓存适合：

- 高频读取。
- 单实例局部数据。
- 可以接受实例间短暂不一致的数据。

分布式缓存适合：

- 多实例共享。
- 跨节点访问。
- 需要统一缓存状态的场景。

可以组合使用，但需要明确两级缓存的一致性策略。

## 7. 文件系统

### 7.1 文件存储与元数据

建议区分：

- 文件内容。
- 文件元数据。
- 文件业务归属。
- 文件访问权限。

文件元数据可以存储：

- 文件标识。
- 原始文件名。
- 存储 Key。
- Content-Type。
- 文件大小。
- Hash。
- 上传时间。
- 上传人。
- 业务关联信息。

不要将文件物理路径直接作为对外 API 标识。

### 7.2 文件名与路径安全

- 不信任客户端提供的路径。
- 防止路径遍历。
- 生成服务端存储名称。
- 校验文件类型。
- 限制文件大小。
- 避免覆盖其他用户文件。
- 控制目录权限。

### 7.3 大文件

大文件应考虑：

- 流式上传。
- 流式下载。
- 分片。
- 断点续传。
- 临时文件。
- 上传完成后的校验。

避免一次性将大文件完整加载到内存。

## 8. MinIO 与 S3 对象存储

### 8.1 对象存储模型

常见概念：

- Bucket。
- Object。
- Object Key。
- Metadata。
- Tag。
- Version。
- Lifecycle。
- Multipart Upload。
- Presigned URL。

对象 Key 不应被简单理解为传统文件系统路径。

### 8.2 Object Key

Key 应稳定且避免依赖用户可变信息。

可以包含：

- 业务模块。
- 资源类型。
- 随机标识。
- 文件扩展名。

避免直接使用未经处理的客户端文件名作为完整 Key。

### 8.3 元数据与标签

Metadata 适合描述对象属性。

Tag 适合表达可独立管理的分类或状态标签。

需要按标签检索对象时，应先确认目标对象存储产品是否支持相应查询能力。

不要假设所有 S3 兼容实现都具有完全相同的功能。

### 8.4 生命周期

可以根据业务要求配置：

- 自动过期。
- 版本清理。
- 非当前版本清理。
- 低频存储转换。
- 未完成 Multipart Upload 清理。

生命周期策略应与业务数据保留规则一致。

### 8.5 预签名 URL

预签名 URL 可以让客户端直接访问对象存储。

应考虑：

- 有效期。
- 访问权限。
- HTTP Method。
- 对象 Key。
- 内容类型。
- 上传大小限制。
- 是否需要上传后校验。

不要将长期有效的公开访问链接当作安全授权方案。

## 9. SMTP、邮件和短信

### 9.1 通知服务

可以抽象为：

- `IEmailSender`
- `ISmsSender`

但抽象应保持简单。

### 9.2 可靠性

通知通常不应直接成为核心数据库事务的一部分。

可以使用后台任务或消息系统异步发送。

应记录：

- 发送状态。
- 提供商响应。
- 失败原因。
- 重试次数。
- 发送时间。

### 9.3 安全与合规

- 不在日志中记录完整验证码。
- 限制发送频率。
- 防止短信轰炸。
- 管理第三方服务密钥。
- 考虑用户退订和隐私要求。

## 10. Webhook 集成

接收 Webhook 时：

- 验证签名。
- 验证时间戳。
- 防止重放。
- 识别重复事件。
- 限制请求大小。
- 快速响应并异步处理。
- 记录处理状态。

发送 Webhook 时：

- 处理超时。
- 实现有限重试。
- 支持签名。
- 支持订阅管理。
- 记录投递结果。
- 支持人工重试。

不要假设 Webhook 只会发送一次。

## 11. 第三方 SDK

引入 SDK 前检查：

- 官方维护状态。
- .NET 版本兼容。
- 认证方式。
- 线程安全说明。
- 生命周期要求。
- 依赖树。
- 许可证。
- 安全公告。

避免让 SDK 类型进入核心领域模型。

## 12. 实践检查清单

- 是否明确外部系统边界？
- HttpClient 是否正确管理？
- Typed Client 是否被 Singleton 长期持有？Handler 是否意外共享 Cookie 或请求级状态？
- 外部请求是否有超时？
- 重试是否考虑幂等？
- 缓存是否有明确失效策略？
- 是否考虑缓存穿透、击穿和雪崩？
- 多实例缓存是否一致？
- 文件名和路径是否安全？
- 大文件是否采用流式处理？
- 对象存储 Key 是否稳定？
- 是否正确使用 Metadata、Tag 和 Lifecycle？
- 预签名 URL 是否限制有效期？
- Webhook 是否验证签名和防重放？
- 第三方 SDK 是否经过评估？

## 13. 官方资料

- [HttpClient](https://learn.microsoft.com/dotnet/fundamentals/networking/http/httpclient-guidelines)
- [IHttpClientFactory](https://learn.microsoft.com/dotnet/core/extensions/httpclient-factory)
- [Redis](https://redis.io/docs/latest/)
- [MinIO](https://min.io/docs/)
- [Amazon S3](https://docs.aws.amazon.com/AmazonS3/latest/userguide/Welcome.html)

---

## 维护说明

- 本文只维护“定位与范围”中声明的主题，其他主题由对应参考文件负责。
- 版本相关结论（TFM、包版本、API 行为、默认值）更新时应重新核对官方文档，并同步更新“官方资料”。
- 修改后检查：交叉引用是否有效、检查清单是否与正文一致、是否与其他文件产生职责重叠。