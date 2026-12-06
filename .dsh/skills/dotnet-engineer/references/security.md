# 安全

> 本文是 `dotnet-engineer` 的参考文件，先读 §1“定位与范围”，再按需跳转。

## 1. 定位与范围

本文档关注 .NET 应用和系统的安全设计、身份认证、授权、数据保护及常见安全风险。

主要覆盖：

- Security by Design。
- Threat Modeling。
- Authentication 与 Authorization。
- OAuth 2.0、OpenID Connect。
- JWT、Reference Token。
- Access Token、Refresh Token。
- Identity。
- 密码安全。
- 加密和敏感数据保护。
- 密钥和证书管理。
- Web/API 安全。
- 文件安全。
- SSRF、路径遍历和反序列化风险。
- 依赖供应链安全。
- 安全审计。

ASP.NET Core 认证授权组件的具体实现参考 `aspnetcore.md`。

## 2. 安全设计原则

### 2.1 Security by Design

安全应从系统设计阶段考虑，而不是仅在开发结束后添加。

关注：

- 资产。
- 威胁。
- 信任边界。
- 攻击面。
- 权限边界。
- 数据流。
- 外部依赖。
- 故障影响。

### 2.2 最小权限

用户、服务和应用只应拥有完成工作所需的权限。

避免：

- 默认管理员权限。
- 过宽的 Scope。
- 长期有效的高权限 Token。
- 服务间共享万能凭据。

### 2.3 默认拒绝

未明确授权的访问应默认拒绝。

不要将未配置权限理解为允许访问。

### 2.4 深度防御

不要依赖单一安全措施。

例如：

- 身份认证。
- 权限检查。
- 输入验证。
- 数据库约束。
- 审计。
- 网络隔离。

不同层应形成合理的防护。

## 3. Threat Modeling

威胁建模用于系统性识别安全风险。

可以采用 STRIDE：

- Spoofing。
- Tampering。
- Repudiation。
- Information Disclosure。
- Denial of Service。
- Elevation of Privilege。

分析时识别：

- 系统资产。
- 数据流。
- 信任边界。
- 外部参与者。
- 攻击入口。
- 安全控制。

不需要为每个简单功能创建复杂的威胁模型，但高风险系统应有明确的安全分析。

## 4. Authentication 与 Authorization

### 4.1 Authentication

认证用于确定主体身份。

常见方式：

- 用户名和密码。
- Cookie。
- Bearer Token。
- OAuth 2.0。
- OpenID Connect。
- 客户端证书。

认证成功不代表用户有权访问所有资源。

### 4.2 Authorization

授权用于判断主体是否允许执行特定操作。

可以采用：

- RBAC。
- ABAC。
- Permission-Based Authorization。
- Resource-Based Authorization。

复杂系统可以组合使用。

### 4.3 资源级授权

仅检查角色通常不足以保护具体资源。

还应检查：

- 当前用户是否拥有资源。
- 是否属于正确租户。
- 是否满足资源状态约束。
- 是否允许执行当前操作。

防止水平越权和垂直越权。

### 4.4 ASP.NET Core

可以通过 Policy、Requirement 和 AuthorizationHandler 实现授权。

不要只依赖前端菜单和按钮隐藏。

## 5. OAuth 2.0 与 OpenID Connect

### 5.1 OAuth 2.0

OAuth 2.0 是授权框架。选择授权流程时，应先识别客户端类型、是否能够安全保存凭据，以及是否存在用户交互。

常见流程及适用场景：

| 流程 | 典型场景 | 关键注意事项 |
|---|---|---|
| Authorization Code | 有用户交互的 Web、SPA 和原生应用 | 使用授权码交换 Token；公共客户端必须使用 PKCE，机密客户端也推荐使用 PKCE |
| Client Credentials | 服务到服务、后台进程等无用户参与的应用身份认证 | 代表客户端自身，而不是某个用户；凭据应安全保存并限制权限 |
| Device Authorization | 输入能力受限或不便打开浏览器完成认证的设备 | 用户在另一台设备完成授权；应遵守设备码有效期、轮询间隔和用户提示要求 |

具体选择：

- **服务端 Web 应用**通常属于机密客户端，可以使用 Authorization Code，并在授权服务器支持时启用 PKCE；客户端凭据保存在服务端。
- **SPA 和原生应用**属于公共客户端，不能依赖静态 Client Secret 保密，应使用 Authorization Code + PKCE。
- **服务间调用**通常使用 Client Credentials，并为每个服务身份配置最小必要权限，避免多个服务共享万能凭据。
- **设备输入受限**时可以考虑 Device Authorization，不应仅为了省去用户交互而选择该流程。

安全要求：

- PKCE 应使用 `S256`，并为每次授权事务生成独立的 `code_verifier` 和 `code_challenge`。
- 公共客户端必须使用 PKCE；机密客户端也推荐使用 PKCE，以加强授权码保护。
- 新系统不应使用 Implicit Grant。授权服务器应避免在授权响应中直接返回 Access Token。
- Resource Owner Password Credentials Grant（密码凭据授权）不得用于新系统；RFC 9700 明确要求不得使用该流程。
- 不要将客户端类型、用户身份和授权流程混为一谈。Client Credentials 不代表用户登录。
- OAuth 2.0 本身解决授权问题；需要身份认证时，应使用 OpenID Connect，而不是仅凭 Access Token 推断用户身份。

以上流程应以 OAuth 2.0 Security Best Current Practice（RFC 9700）为主要安全依据，并结合所使用的授权服务器能力核实具体配置。

### 5.2 OpenID Connect

OIDC 在 OAuth 2.0 基础上提供身份认证能力。

区分：

- ID Token。
- Access Token。
- Refresh Token。

ID Token 用于向客户端表达认证结果，不应直接作为通用 API Access Token 使用。

### 5.3 Scope 与 Permission

Scope 通常用于表达客户端请求或获得的访问范围。

Permission 可以表达更细粒度的业务操作权限。

二者可以结合，但不应将所有业务权限都无条件塞入 Token。

## 6. Token 安全

### 6.1 JWT

JWT 是一种 Token 表示格式。

使用时应验证：

- 签名。
- Issuer。
- Audience。
- Expiration。
- Not Before。
- 允许的算法。
- 必要的 Claims。

不要仅解码 JWT 就认为它可信。

### 6.2 Reference Token

Reference Token 通常使用不透明标识，并通过授权服务器或验证机制获取 Token 信息。

适合需要集中控制 Token 生命周期和撤销能力的场景。

### 6.3 Access Token

应：

- 设置合理有效期。
- 限制 Scope。
- 保护传输。
- 避免写入日志。
- 避免存储在不安全位置。

### 6.4 Refresh Token

应考虑：

- 安全存储。
- Rotation。
- 重放检测。
- 撤销。
- 生命周期。
- 客户端绑定策略。

不要将 Refresh Token 当作普通长期登录标识而不加保护。

## 7. 密码安全

密码不应使用可逆加密存储。

应使用专门的密码哈希算法，例如：

- Argon2id。
- bcrypt。
- PBKDF2。

具体选择应考虑平台支持、安全要求和维护成本。

还应考虑：

- Salt。
- 工作因子。
- 密码策略。
- 登录限流。
- 暴力破解防护。
- 凭据泄露处理。

不要自行设计密码哈希算法。

## 8. 加密与敏感数据

### 8.1 传输加密

优先使用 TLS 保护网络通信。

避免传输敏感数据时使用明文 HTTP。

### 8.2 静态数据加密

根据数据风险决定：

- 数据库透明加密。
- 字段级加密。
- 文件加密。
- 应用层加密。

### 8.3 加密与哈希

加密用于在授权条件下恢复数据。

哈希通常用于不可逆摘要。

密码存储应使用密码哈希算法，而不是普通 SHA-256。

在 .NET 中的落地：

- ASP.NET Core Identity 的 `PasswordHasher<TUser>` 使用 PBKDF2（HMAC-SHA256，参数随版本调整），哈希串自带格式版本与迭代次数，可直接支持渐进重哈希。
- 需要 Argon2id 或 bcrypt 时必须引入第三方包，选型时确认维护状态、目标框架与参数下限。
- 登录成功时判断 `SuccessRehashNeeded`，按当前参数重新哈希并保存，实现算法与参数升级。

```csharp
var result = hasher.VerifyHashedPassword(user, user.PasswordHash, password);
if (result == PasswordVerificationResult.SuccessRehashNeeded)
{
    user.PasswordHash = hasher.HashPassword(user, password);
}
```

参数选择依据（迭代次数、内存成本）应写入设计文档并参考当前的安全基线，不要只依赖框架默认值。

### 8.4 密钥管理

密钥应与加密数据分离管理。

考虑：

- 安全存储。
- 权限控制。
- 轮换。
- 吊销。
- 备份。
- 审计。
- 灾难恢复。

不要将生产密钥硬编码到源代码或普通配置文件中。

#### 密钥轮换与历史数据

密钥轮换不仅是替换配置中的密钥，还必须考虑历史数据、在途请求和恢复能力。

设计时应明确：

- **密钥用途与版本**：区分数据加密密钥（DEK）和用于保护 DEK 的密钥加密密钥（KEK）等不同用途；为密钥设置唯一标识或版本，避免仅依赖当前配置推断历史数据使用的密钥。
- **新旧密钥共存**：轮换期间，新数据使用新密钥加密；解密路径在受控的过渡期内仍能识别并使用旧密钥解密历史数据。
- **密文元数据**：密文记录应能关联算法、密钥标识/版本、必要的随机数或认证标签等解密所需信息。不要把密钥本身与密文一起存储。
- **历史数据重加密**：根据风险、数据量和可用性决定是否执行批量重加密。重加密应支持分批处理、失败重试、进度追踪和结果校验，并避免在迁移期间丢失数据。
- **回滚与兼容**：部署回滚或多实例并行期间，旧版本实例可能仍需读取新旧密文。密钥发布顺序、应用版本和数据格式必须兼容。
- **撤销与销毁**：确认不再需要旧密钥解密任何在线数据、备份或归档后，才能按策略停用或销毁。过早销毁可能导致数据永久不可读。
- **备份与恢复**：密钥备份应受到独立访问控制，并定期验证恢复流程。只有备份密文而没有对应密钥及其恢复路径，并不能构成可恢复备份。
- **审计**：记录密钥创建、启用、轮换、停用、恢复和销毁等管理事件，但不得记录密钥明文。

可以采用信封加密等方式降低大规模数据重加密的成本，但具体方案应结合密钥管理服务、数据规模和合规要求决定。不要把密钥轮换简化为定期改一个环境变量。

## 9. 证书生命周期

证书管理应考虑：

- 颁发。
- 安装。
- 私钥保护。
- 有效期。
- 轮换。
- 吊销。
- 过期告警。
- 信任链验证。

不要只关注证书文件是否能够加载，还应确认其用途、权限和生命周期。

## 10. Web/API 常见风险

### 10.1 SQL Injection

使用参数化查询。

不要将不可信输入直接拼接进 SQL。

### 10.2 XSS

对输出进行适当编码。

不要将不可信输入直接作为 HTML 或脚本执行。

### 10.3 CSRF

当浏览器自动携带 Cookie 等凭据时，需要考虑 CSRF。

可以结合：

- Antiforgery Token。
- SameSite Cookie。
- Origin/Referer 校验。
- 合理的请求设计。

CORS 不是 CSRF 防护的替代品。

### 10.4 SSRF

SSRF 可能允许攻击者诱导服务端访问内部资源。

注意：

- 用户提供的 URL。
- DNS 解析。
- 重定向。
- 私有 IP。
- 云元数据地址。
- 协议限制。

不要只通过简单字符串前缀判断 URL 安全。

### 10.5 路径遍历

文件路径应由服务端控制。

不要信任客户端提供的路径。

应规范化路径并限制访问根目录。

### 10.6 不安全反序列化

不要反序列化不可信数据为任意类型。“使用明确的 DTO”不是缓解措施：当序列化器允许 payload 决定类型时，DTO 同样会被绕过。

禁止或严格限制：

- `BinaryFormatter`：.NET 8 起默认禁用，.NET 9 起调用会抛 `PlatformNotSupportedException`。
- Newtonsoft.Json 的 `TypeNameHandling` 设为非 `None`。
- `NetDataContractSerializer`、`SoapFormatter`、`JavaScriptSerializer` 等旧序列化器。
- 允许任意派生类型的多态反序列化；应使用白名单或封闭类型层次（如 `[JsonDerivedType]`）。

检查方法：在 CI 中搜索 `TypeNameHandling|BinaryFormatter|NetDataContractSerializer|SoapFormatter|JavaScriptSerializer`，并对每条命中说明数据来源是否可信。

### 10.7 开放重定向

验证重定向目标，避免将用户导向恶意网站。

## 11. 文件上传安全

应检查：

- 文件大小。
- 文件类型。
- 实际内容。
- 文件名。
- 路径。
- 病毒扫描。
- 存储权限。
- 访问授权。
- 文件下载响应头。

不要将上传文件直接放在可执行目录中。

## 12. 权限边界

特别注意：

- 水平越权。
- 垂直越权。
- 跨租户访问。
- 资源 ID 猜测。
- 批量接口权限遗漏。
- 后台任务权限传播。
- 服务间权限过宽。

资源访问必须在服务端进行授权验证。

不要将客户端提交的 UserId、TenantId 或 Role 当成可信身份依据。

## 13. 安全日志与审计

记录必要安全事件：

- 登录成功和失败。
- 权限拒绝。
- 关键配置变化。
- 密钥和证书变更。
- 高风险业务操作。
- 管理员操作。

避免记录：

- 明文密码。
- Access Token。
- Refresh Token。
- 完整密钥。
- 不必要的个人敏感数据。

安全审计记录应具有适当的完整性保护和访问控制。

## 14. 依赖供应链安全

检查：

- NuGet 包漏洞。
- 依赖维护状态。
- 许可证。
- 发布来源。
- 依赖树。
- 构建脚本。
- CI 凭据。
- 软件供应链风险。

可以使用 NuGet Audit、Dependabot 或其他依赖扫描工具。

升级依赖前仍需评估兼容性和行为变化。

## 15. 安全配置

- 错误页：仅开发环境使用 `UseDeveloperExceptionPage()`；生产使用 `UseExceptionHandler()` + `AddProblemDetails()`，默认不返回堆栈。
- Cookie：`SecurePolicy = CookieSecurePolicy.Always`、`HttpOnly = true`；`SameSite` 按场景选择（跨站回调需要 `None` 且必须配合 `Secure`）；高安全场景使用 `__Host-` 前缀。注意默认值是 `SameAsRequest`，HTTP 下发的 Cookie 不带 `Secure`。
- HTTPS：启用 `UseHttpsRedirection()` 与 HSTS（`UseHsts()`），证书到期前有监控和轮换流程。
- CORS：白名单 Origin；不要“反射 Origin”；`AllowAnyOrigin()` 与 `AllowCredentials()` 不能同时使用。
- 请求限制：配置请求体大小、请求超时、上传大小与文件类型白名单。
- 响应头：`X-Content-Type-Options: nosniff`、按需的 `Content-Security-Policy`、`Referrer-Policy`、`Permissions-Policy`。
- 依赖：NuGet 审计默认已开启（见 `testing-and-quality.md` §14），CI 中把高危漏洞设为失败条件。
- 设置适当的安全响应头。
- 管理密钥和证书。
- 避免公开管理端点。
- 限制内部服务访问。

不要直接复制一套配置到所有环境。

## 16. 实践检查清单

- 是否识别系统信任边界？
- 是否遵循最小权限？
- 是否区分认证和授权？
- OAuth 客户端是否选择了适合其类型的授权流程？公共客户端是否使用 PKCE？
- 是否避免 Implicit Grant 和 Resource Owner Password Credentials Grant？
- 是否验证资源级权限？
- Token 是否正确验证？
- Refresh Token 是否安全管理？
- 密码是否使用专用哈希算法？
- 敏感数据是否得到保护？
- 密钥是否有轮换机制？
- 轮换期间是否能识别并解密历史密文？是否验证备份恢复和旧密钥退役条件？
- 是否防护 SQL Injection、XSS、CSRF 和 SSRF？
- 是否防止路径遍历和不安全反序列化？
- 文件上传是否安全？
- 是否检查依赖漏洞？
- 日志是否泄露敏感信息？

## 17. 官方资料

- [ASP.NET Core Security](https://learn.microsoft.com/aspnet/core/security/)
- [OAuth 2.0 RFC 6749](https://www.rfc-editor.org/rfc/rfc6749)
- [OAuth Security BCP RFC 9700](https://www.rfc-editor.org/rfc/rfc9700)
- [OpenID Connect](https://openid.net/developers/how-connect-works/)
- [OWASP](https://owasp.org/)
- [OWASP Cheat Sheet Series](https://cheatsheetseries.owasp.org/)

---

## 维护说明

- 本文只维护“定位与范围”中声明的主题，其他主题由对应参考文件负责。
- 版本相关结论（TFM、包版本、API 行为、默认值）更新时应重新核对官方文档，并同步更新“官方资料”。
- 修改后检查：交叉引用是否有效、检查清单是否与正文一致、是否与其他文件产生职责重叠。