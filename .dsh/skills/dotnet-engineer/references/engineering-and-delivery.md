# 工程化与交付

> 本文是 `dotnet-engineer` 的参考文件，先读 §1“定位与范围”，再按需跳转。

## 1. 定位与范围

本文档关注 .NET 项目的工程化、构建、发布、部署和运行维护。

主要覆盖：

- .NET SDK。
- dotnet CLI 与 SDK 命令行工具。
- NuGet。
- MSBuild。
- Solution 和 Project。
- 构建与发布。
- Docker。
- CI/CD。
- IIS、Linux 和容器部署。
- Windows Service。
- 环境和配置管理。
- 日志、指标、Tracing。
- OpenTelemetry。
- 健康检查。
- 发布策略和回滚。
- 依赖供应链安全。
- 发布后验证。

ASP.NET Core 的 IConfiguration、Options 和 Health Checks API 具体用法参考 `aspnetcore.md`。自定义 CLI 应用的命令设计、参数解析、交互和输入输出约定参考 `cli-development.md`；本文只负责 dotnet CLI、SDK 工具及其构建、发布和交付流程。

## 2. .NET SDK 与项目构建

### 2.1 SDK 与 Runtime

区分：

- .NET SDK：用于开发、构建和发布。
- .NET Runtime：用于运行应用。
- ASP.NET Core Runtime：用于运行 ASP.NET Core 应用。

不能仅根据机器安装的 SDK 推断应用的 Target Framework。

### 2.2 Target Framework

项目应明确目标框架，例如 `net10.0`、`net11.0`、`net48`。

截至本文核对时（2026-12）的官方支持状态：

| Target Framework | 发布类型 | 支持状态 |
|---|---|---|
| `net10.0` | LTS（3 年） | 受支持，推荐作为新项目基线 |
| `net11.0` | STS（2 年） | 受支持，当前版本 |
| `net9.0` | STS（18 个月） | 已于 2026-05 结束支持 |
| `net8.0` | LTS（3 年） | 已于 2026-11-10 结束支持 |
| `net48` | 随 Windows 生命周期 | 仅维护，不作为新项目首选 |

选择时考虑：

- 官方支持周期，以及目标框架是否已 EOL（EOL 后不再有安全修复）。
- 部署环境。
- 第三方依赖。
- 迁移成本。
- 平台能力。

不要因为存在更新版本就默认要求所有项目立即升级；但停留在已 EOL 的版本上，应作为明确风险提出，并给出“升级”或“书面接受风险”的决策依据。

### 2.3 SDK 版本管理

可以通过 `global.json` 管理 SDK 选择。

应考虑：

- 开发环境。
- CI 环境。
- SDK Roll Forward 策略。
- 多项目和多 SDK 场景。

确保团队和 CI 使用可预期的构建环境。

## 3. Solution、Project 与 MSBuild

### 3.1 项目组织

项目拆分应反映明确的职责或部署边界。

不要为了目录整齐创建大量没有实际价值的 Project。

### 3.2 Directory.Build.props 与 targets

可以使用：

- `Directory.Build.props`
- `Directory.Build.targets`

集中管理共享构建配置。

适合：

- Nullable。
- LangVersion。
- TreatWarningsAsErrors。
- Analyzer。
- 公共包版本。
- 构建属性。

共享配置应保持清晰，避免通过复杂条件判断产生不可预测的构建行为。

### 3.3 Central Package Management

可以使用 `Directory.Packages.props` 集中管理 NuGet 包版本。

适合多项目 Solution。

使用时注意：

- 包版本统一。
- 条件引用。
- 中央版本覆盖。
- 传递依赖。
- 依赖升级影响。

### 3.4 构建配置

常见配置：

- Debug。
- Release。

不要将 Debug 和 Release 的差异扩大到影响业务行为。

## 4. NuGet 依赖管理

### 4.1 依赖选择

引入 NuGet 包前检查：

- 是否必要。
- 是否有原生能力替代。
- 目标框架兼容性。
- 维护状态。
- 安全漏洞。
- 许可证。
- 传递依赖。
- 包体积。

### 4.2 依赖锁定

根据项目需要使用锁定文件，保证 CI 和本地还原的一致性。

注意包源、版本解析和依赖更新流程。

### 4.3 依赖升级

升级前检查：

- Breaking Changes。
- API 变化。
- 配置变化。
- 运行时行为。
- 兼容性。
- 安全修复。

不要一次性升级大量无关依赖。

## 5. 构建与发布

### 5.1 Build 与 Publish

区分：

- Build：编译项目。
- Publish：生成部署产物。

发布时应明确：

- Target Framework。
- Runtime Identifier。
- Self-contained。
- Framework-dependent。
- Single-file。
- Trimming。
- Native AOT。

不同发布选项可能影响部署环境和运行行为。

常用命令：

```bash
# 框架依赖 + ReadyToRun
dotnet publish -c Release -r linux-x64 --self-contained false -p:PublishReadyToRun=true -o out

# 依赖锁定：先还原（失败即失败），再构建发布，避免“还原时偷偷升级”
dotnet restore --locked-mode
dotnet build -c Release --no-restore
```

### 5.2 可重复构建

尽量保证：

- SDK 版本可控。
- NuGet 依赖可控。
- 构建参数明确。
- 构建环境一致。
- 产物可追溯。

### 5.3 发布产物

建议保留：

- 应用版本。
- Git Commit。
- 构建时间。
- Target Framework。
- 依赖信息。
- 必要的构建元数据。

## 6. Docker 与容器化

### 6.1 多阶段构建

`dotnet publish` 本身包含 restore 和 build，多阶段构建的意义是“构建镜像”与“运行时镜像”分离，而不是把 restore/build/publish 拆成三条命令。典型 Dockerfile：

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY *.sln ./
COPY src/ ./src/
RUN dotnet restore
COPY . .
RUN dotnet publish src/Api/Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Api.dll"]
```

- 先复制项目文件再 restore，利用层缓存；`--no-restore` 避免重复还原。需要更细的层缓存时，可以逐个项目 COPY 对应的 `.csproj`。
- 固定基础镜像版本或 digest，不要把 `latest` 放进生产镜像。
- `USER $APP_UID` 使用 .NET 8+ 镜像内置的非 root 用户。

### 6.2 镜像选择

根据需求选择：

- SDK Image。
- ASP.NET Runtime Image。
- .NET Runtime Image。
- Alpine 等特定基础镜像。

注意原生依赖、时区、证书和平台兼容性。

### 6.3 容器安全

- 尽可能使用非 Root 用户。
- 固定基础镜像版本。
- 定期更新镜像。
- 减少镜像中的不必要工具。
- 不在镜像中写入生产密钥。
- 限制 CPU 和内存。
- 扫描镜像漏洞。

### 6.4 容器生命周期

应用应正确处理：

- SIGTERM。
- Graceful Shutdown。
- 请求排空。
- 后台任务停止。
- 资源释放。

不要假设容器停止时应用一定有无限时间完成清理。

## 7. 部署环境

### 7.1 IIS

ASP.NET Core 部署到 IIS 时，关注：

- Hosting Bundle。
- ASP.NET Core Module。
- 应用池。
- 文件权限。
- 进程启动。
- 环境变量。
- 日志。
- HTTPS。

### 7.2 Linux

关注：

- Systemd。
- 文件权限。
- 用户和组。
- 环境变量。
- 证书。
- 时区。
- 日志。
- 进程管理。
- 防火墙。

### 7.3 Windows Service

适合需要在 Windows 后台运行的长期服务。

关注：

- 服务账户。
- 权限。
- 启动类型。
- 恢复策略。
- 日志。
- 停止和重启行为。

## 8. 配置与环境管理

### 8.1 环境隔离

常见环境：

- Development。
- Testing。
- Staging。
- Production。

不同环境应使用明确配置，避免将开发环境配置带入生产。

### 8.2 配置分层

常见配置来源：

- 默认配置。
- 环境专属配置。
- 环境变量。
- Secret 管理系统。
- 命令行参数。

应明确优先级和覆盖行为。

### 8.3 Secret 管理

生产密钥应由适当的密钥管理系统提供。

不要：

- 提交密钥到 Git。
- 将密钥写入镜像。
- 在日志中输出密钥。
- 将生产密钥复制到开发环境。

### 8.4 配置变更

对重要配置应：

- 进行验证。
- 记录变更。
- 控制权限。
- 评估重启需求。
- 支持回滚。

## 9. CI/CD

### 9.1 CI

典型流水线（GitHub Actions、Azure Pipelines 均可直接映射）：

```yaml
- run: dotnet restore --locked-mode
- run: dotnet build -c Release --no-restore
- run: dotnet test -c Release --no-build --logger "trx;LogFileName=results.trx" --results-directory artifacts
- run: dotnet format --verify-no-changes
- run: dotnet package list --vulnerable --include-transitive
```

- `--locked-mode` 需要仓库中提交 `packages.lock.json`（通过 `RestorePackagesWithLockFile` 生成）。
- 测试结果（trx）与覆盖率（`--collect:"XPlat Code Coverage"`）应作为产物上传，失败时可直接定位。
- 集成测试用 Testcontainers 或服务容器启动依赖；耗时用例单独分阶段，但不要因此永久跳过。
- 依赖审计在 .NET 10 使用名词式命令；.NET 9 及更早使用 `dotnet list package --vulnerable --include-transitive`。
- 切换到 Microsoft.Testing.Platform 等非 VSTest 运行器后，`--logger`、`--collect` 等参数不通用，需按所用运行器文档调整。

### 9.2 CD

持续交付可以包括：

- 构建发布产物。
- 镜像构建。
- 镜像扫描。
- 部署。
- 健康检查。
- 发布后验证。

### 9.3 Pipeline 设计

Pipeline 应：

- 可重复。
- 可追踪。
- 权限最小化。
- 失败时可诊断。
- 避免重复构建。
- 控制环境凭据。

不要将所有部署操作放在一个无法审查的巨大脚本中。

## 10. 数据库发布协调

数据库变更和应用发布需要协调。

关注：

- Schema 兼容性。
- 新旧应用并行运行。
- Migration 顺序。
- 数据迁移。
- 回滚。
- 长事务。
- 锁表风险。

对于破坏性变更，优先考虑 Expand and Contract。

不要默认应用回滚就意味着数据库也能直接回滚。

### 10.1 滚动发布期间的版本兼容

滚动发布、蓝绿发布和金丝雀发布期间，新旧版本应用可能同时接收请求或处理消息。因此，兼容性不能只检查新版本代码与最终 Schema 是否匹配，还应检查发布过渡期内各版本之间能否协同工作。

重点检查：

- **数据库 Schema**：优先采用 Expand and Contract。先增加新字段、表或索引并保证旧版本仍可运行，再部署读写新结构的应用；确认旧版本完全退出且数据迁移完成后，才删除旧字段或旧结构。
- **读写兼容**：新版本在过渡期内应能处理旧版本写入的数据；如果新旧版本会同时写入，应明确双写、回填和冲突处理策略，避免未经设计的双写。
- **消息契约**：消息生产者和消费者可能跨版本并存。新增字段应考虑消费者对未知字段的处理；修改字段含义、类型或必填约束时，应提供兼容迁移方案。不要假设消息队列中的历史消息会随应用部署自动升级。
- **HTTP/API 契约**：服务间调用可能出现新旧版本组合。优先采用向后兼容的增量变更；删除字段、改变语义或收紧验证规则前，应确认所有调用方已经迁移。
- **缓存与序列化数据**：缓存、Session、分布式状态和持久化序列化数据可能由不同版本读写。需要考虑格式版本、旧数据读取和缓存失效策略。
- **回滚能力**：回滚旧应用时，旧版本必须能够读取新版本已经写入的数据和消息，或有明确的数据兼容/恢复措施。仅回滚二进制文件并不保证系统恢复。

可以将发布拆分为兼容性扩展、应用切换、数据迁移和清理收缩等阶段。每个阶段都应明确进入条件、验证方式和回滚边界。

## 11. 可观测性

### 11.1 Logs

日志用于记录离散事件。

关注：

- 结构化日志。
- 日志级别。
- Correlation ID。
- TraceId。
- 敏感信息脱敏。
- 日志保留。

### 11.2 Metrics

指标用于观察系统运行状态。

常见指标：

- 请求数量。
- 请求延迟。
- 错误率。
- CPU。
- 内存。
- GC。
- 数据库连接。
- 队列长度。
- 消息处理延迟。

### 11.3 Distributed Tracing

Tracing 用于追踪跨服务调用链。

关注：

- Trace。
- Span。
- Parent Span。
- Context Propagation。
- Sampling。
- Baggage。

### 11.4 OpenTelemetry

OpenTelemetry 提供统一的可观测性标准和工具。

可以用于：

- Metrics。
- Logs。
- Traces。

设计时明确：

- 数据采集范围。
- Exporter。
- 采样策略。
- 数据保留。
- 敏感信息。
- 资源开销。

不要为了采集更多数据而忽略成本和隐私风险。

### 11.5 健康检查

区分：

- Liveness。
- Readiness。

健康检查应反映应用实际运行能力。

不要将所有非关键依赖都作为必须成功的健康条件。

## 12. 发布策略

常见策略：

- Rolling Deployment。
- Blue-Green Deployment。
- Canary Deployment。
- Feature Flags。

选择时考虑：

- 部署环境。
- 流量控制能力。
- 数据库兼容性。
- 状态迁移。
- 回滚能力。
- 发布成本。

不要仅为了使用某种发布策略而引入不必要的基础设施。

## 13. 回滚与恢复

发布前应明确：

- 应用回滚方式。
- 配置回滚方式。
- 数据库恢复方式。
- 镜像版本。
- 外部依赖兼容性。
- 数据修复方案。

数据库数据变更可能不可逆，应提前设计恢复策略。

## 14. 发布后验证

发布后检查：

- 应用是否正常启动。
- 健康检查是否通过。
- 关键 API 是否可用。
- 数据库连接是否正常。
- 消息消费是否正常。
- 错误率是否异常。
- 延迟是否变化。
- 资源使用是否异常。

必要时设置观察窗口和自动回滚条件。

## 15. SBOM 与供应链

可以生成 SBOM 记录软件依赖组成。

关注：

- 直接依赖。
- 传递依赖。
- 许可证。
- 已知漏洞。
- 构建来源。
- 镜像来源。

SBOM 应与发布产物建立可追溯关系。

可执行的起点：

- 依赖清单：`dotnet package list --include-transitive --format json`（.NET 10；更早版本用 `dotnet list package`）。
- 漏洞扫描：`dotnet package list --vulnerable --include-transitive`，并把高危项设为流水线失败条件。
- SBOM 生成：如目标 SDK 支持 SBOM 输出（.NET 9+ 提供 `GenerateSBOM` 相关构建能力，具体属性以官方文档核对），否则使用 CycloneDX 等工具在发布阶段生成并归档。
- 每条记录应能回答：这个包从哪来、由谁构建、对应哪个提交与镜像 digest。

## 16. 实践检查清单

- SDK 版本是否明确？
- 构建是否可重复？
- NuGet 依赖是否受控？
- 是否区分 Build 和 Publish？
- 发布方式是否明确？
- Docker 镜像是否安全？
- 是否正确处理容器停止？
- 环境配置是否隔离？
- Secret 是否安全管理？
- CI 是否执行必要测试？
- 数据库发布是否兼容？
- 滚动发布期间，新旧应用、API、消息和缓存数据格式是否兼容？
- 是否具备 Logs、Metrics 和 Traces？
- 是否有健康检查？
- 是否有回滚方案？
- 发布后是否执行验证？

## 17. 官方资料

- [.NET](https://learn.microsoft.com/dotnet/)
- [.NET SDK](https://learn.microsoft.com/dotnet/core/tools/)
- [NuGet](https://learn.microsoft.com/nuget/)
- [MSBuild](https://learn.microsoft.com/visualstudio/msbuild/)
- [.NET Docker](https://learn.microsoft.com/dotnet/core/docker/)
- [OpenTelemetry](https://opentelemetry.io/docs/)
- [GitHub Actions](https://docs.github.com/actions)

---

## 维护说明

- 本文只维护“定位与范围”中声明的主题，其他主题由对应参考文件负责。
- 版本相关结论（TFM、包版本、API 行为、默认值）更新时应重新核对官方文档，并同步更新“官方资料”。
- 修改后检查：交叉引用是否有效、检查清单是否与正文一致、是否与其他文件产生职责重叠。