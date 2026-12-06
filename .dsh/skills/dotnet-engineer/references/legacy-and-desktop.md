# 传统 .NET 与桌面开发

> 本文是 `dotnet-engineer` 的参考文件，先读 §1“定位与范围”，再按需跳转。

## 1. 定位与范围

本文档关注传统 .NET 技术、历史项目维护、桌面应用和旧系统迁移。

主要覆盖：

- .NET Framework。
- ASP.NET Web Forms。
- ASP.NET MVC 旧版本。
- WCF。
- ASMX Web Services。
- WinForms。
- WPF。
- Windows 集成。
- COM Interop。
- P/Invoke。
- Windows API。
- .NET Standard。
- 传统项目构建和依赖管理。
- ClickOnce。
- MSIX。
- 旧版 ASP.NET/IIS。
- 现代 .NET 迁移。

本文件强调尊重项目运行环境和历史约束，不默认要求所有项目升级到最新 .NET。

## 2. 传统 .NET 项目维护原则

### 2.1 先确认项目类型

开始维护前，应确认：

- Target Framework。
- SDK 风格或传统项目格式。
- Visual Studio 版本要求。
- NuGet 管理方式。
- 依赖组件。
- Windows 版本。
- IIS 或桌面运行环境。
- 第三方控件和 COM 组件。

不要根据项目名称或目录结构推断实际技术版本。

### 2.2 不盲目升级

传统项目可能依赖：

- 仅支持 .NET Framework 的第三方库。
- Windows 特定 API。
- COM 组件。
- 历史数据库驱动。
- 特定 IIS 模块。
- 老版本报表或文档组件。

升级前必须评估这些依赖。

### 2.3 最小化风险

维护传统系统时：

- 优先解决明确问题。
- 尽量减少无关重构。
- 保持原有接口兼容。
- 补充必要测试。
- 保留可恢复的构建和部署方式。

## 3. .NET Framework

.NET Framework 与现代 .NET 是不同的平台演进阶段。

不能将现代 .NET 的 API、部署方式和运行时行为直接套用到 .NET Framework。

关注：

- CLR 版本。
- Framework Target。
- GAC。
- AppDomain。
- Assembly Binding。
- Binding Redirect。
- Configuration。
- IIS 集成。
- Windows 特定能力。

### 3.1 App.config 与 Web.config

传统项目可能使用：

- App.config。
- Web.config。
- ConfigurationManager。

不要在没有兼容性评估的情况下直接替换配置体系。

### 3.2 Assembly Binding

传统项目可能受到程序集版本绑定影响。

遇到程序集加载错误时，检查：

- Assembly Version。
- File Version。
- PublicKeyToken。
- Binding Redirect。
- GAC。
- 实际部署文件。

不要仅通过随意复制 DLL 解决程序集加载问题。

## 4. ASP.NET Web Forms

Web Forms 具有页面生命周期和服务器控件模型。

维护时重点理解：

- Page Lifecycle。
- ViewState。
- PostBack。
- Server Controls。
- Master Page。
- User Control。
- UpdatePanel。
- Session。

### 4.1 页面生命周期

事件执行顺序会影响：

- 控件状态。
- 数据绑定。
- ViewState。
- PostBack 数据。
- 页面事件。

排查问题时应先确认生命周期阶段。

### 4.2 ViewState

ViewState 可能增加页面响应体积。

需要关注：

- 是否存储不必要的数据。
- 是否影响页面性能。
- 是否存在状态丢失。
- 是否正确处理 ViewState MAC。

不要将 ViewState 当作安全的数据存储。

### 4.3 Web Forms 安全

注意：

- ViewState MAC。
- Event Validation。
- CSRF。
- XSS。
- Session 固定。
- 文件上传。

不要因框架自动处理部分安全功能就忽略整体威胁模型。

## 5. 传统 ASP.NET MVC

传统 ASP.NET MVC 与 ASP.NET Core MVC 不是同一套框架实现。

维护时应明确：

- System.Web。
- RouteConfig。
- Filter。
- Model Binder。
- Controller 生命周期。
- DependencyResolver。
- Web.config。
- IIS Pipeline。

不要直接使用 ASP.NET Core 的扩展方式解决传统 MVC 问题。

## 6. WCF 与 ASMX Web Services

WCF 和 ASMX 常见于传统 .NET Framework 企业系统，维护时应区分服务端托管、客户端调用和协议契约，不要将它们视为同一种技术。

### 6.1 WCF

WCF（Windows Communication Foundation）用于构建面向服务的通信系统。传统项目可能使用：

- Service Contract、Operation Contract、Data Contract。
- Binding、Endpoint、Behavior。
- SOAP、HTTP、TCP、Named Pipes 或 MSMQ 等传输/协议组合。
- IIS/WAS 或 Windows Service 等托管方式。
- `system.serviceModel` 配置。

维护时重点检查：

- 客户端和服务端的 Binding、编码、传输安全及消息安全配置是否一致。
- Contract、Namespace、Action、序列化行为和兼容性。
- 超时、可靠会话、事务流和消息大小限制。
- 服务实例模式、并发模式和线程安全。
- 证书、Windows Authentication、授权和服务端点暴露范围。
- IIS/WAS、Windows Service 和防火墙等部署依赖。

不要仅根据接口方法签名判断两个 WCF 端点兼容；Binding、安全模式、消息版本和序列化契约都可能影响互操作。

### 6.2 ASMX Web Services

ASMX 是传统 ASP.NET XML Web Services 技术，通常通过 SOAP/WSDL 暴露服务，并依赖 .NET Framework 的 `System.Web.Services`。

维护时关注：

- `[WebService]`、`[WebMethod]` 和 XML 序列化行为。
- WSDL、SOAP Action、XML Namespace 和生成的客户端代理。
- IIS Handler、Web.config、身份验证和访问控制。
- 代理代码与服务端契约变化之间的同步。
- SOAP Fault、异常映射和兼容性。

不要将 ASMX 与 ASP.NET Core Web API 混为一谈；现代 .NET 不提供原有 ASMX 服务端运行模型。

### 6.3 迁移与互操作

迁移前先盘点实际使用的功能和外部调用方，不应仅因技术较旧就直接替换协议。

- **WCF 客户端**：现代 .NET 可以通过相应的 `System.ServiceModel.*` 客户端 NuGet 包调用部分 WCF 服务，但支持范围取决于 Binding、协议和功能；应针对实际端点验证，不能假设完整支持所有旧版 WCF 能力。
- **WCF 服务端**：原始 .NET Framework WCF 服务端模型不能直接视为现代 .NET 内置能力。需要保留 WCF 服务模型时，可评估 CoreWCF（.NET Foundation 社区项目，不在微软产品支持范围内）；也可以根据客户端兼容要求重新设计为 HTTP API、gRPC 或其他协议。
- **ASMX 服务端**：通常需要继续在受支持的 .NET Framework/IIS 环境中维护，或通过新服务逐步替换。迁移时应保留 SOAP/WSDL 契约兼容，必要时采用适配层隔离新旧系统。
- **渐进迁移**：允许新旧服务并行，通过代理或适配器逐步迁移调用方；明确认证、错误语义、超时、重试和数据契约差异。
- **互操作测试**：使用真实客户端或契约测试验证 SOAP Action、Namespace、编码、序列化、Fault 和安全配置，不要仅凭本地单元测试判断互操作成功。

迁移方向应由实际协议需求、客户端数量、第三方互操作要求和运维成本决定。不要为了追求技术统一而强迫所有 SOAP 服务一次性改为 REST 或 gRPC。

## 7. WinForms

WinForms 适合 Windows 桌面业务应用。

关注：

- Form 生命周期。
- 控件事件。
- UI Thread。
- 数据绑定。
- Designer。
- 资源文件。
- 高 DPI。
- 本地化。
- 部署方式。

### 7.1 UI 线程

WinForms 控件通常只能由创建它的 UI 线程访问。

后台任务完成后，应通过合适的线程切换机制更新 UI。

### 7.2 事件管理

注意：

- 事件订阅和解除。
- 窗体关闭时释放资源。
- 后台任务取消。
- 控件生命周期。
- 重复事件绑定。

避免长生命周期对象通过事件订阅持有已关闭的窗体。

### 7.3 高 DPI

需要考虑：

- DPI Awareness。
- 控件缩放。
- 字体。
- 多显示器。
- Windows 版本差异。

## 8. WPF

WPF 基于 XAML 和数据绑定模型。

重点关注：

- XAML。
- Dependency Property。
- Routed Event。
- Binding。
- DataContext。
- Resource。
- Style。
- Template。
- Command。
- Dispatcher。
- MVVM。

### 8.1 MVVM

MVVM 可以分离：

- View。
- ViewModel。
- Model。

但不需要为每个控件创建复杂的 ViewModel 层级。

### 8.2 Data Binding

关注：

- Binding Mode。
- UpdateSourceTrigger。
- INotifyPropertyChanged。
- ObservableCollection。
- Validation。
- DataContext 继承。

### 8.3 Dispatcher

UI 更新必须回到 UI Dispatcher。

后台任务不应直接访问 UI 对象。

### 8.4 资源管理

注意：

- Resource Dictionary。
- StaticResource。
- DynamicResource。
- 资源加载时机。
- 大量视觉树对象。
- 事件和绑定引用。

## 9. Windows 集成

传统 .NET 应用可能依赖：

- Windows Registry。
- Windows Service。
- Event Log。
- Windows Authentication。
- 文件 ACL。
- COM。
- Windows API。

这些能力可能具有平台限制。

在迁移到现代 .NET 或跨平台运行时，应单独评估。

## 10. COM Interop 与 P/Invoke

### 10.1 COM Interop

使用 COM 时关注：

- COM 对象生命周期。
- 引用计数。
- RCW。
- STA/MTA。
- 线程模型。
- 注册。
- 位数兼容。

不要随意在多线程环境中共享 COM 对象。

### 10.2 P/Invoke

P/Invoke 用于调用原生 API。

注意：

- DllImport 或 LibraryImport。
- Calling Convention。
- Struct Layout。
- 字符串编码。
- 参数类型。
- 内存所有权。
- 错误码。
- 句柄释放。

错误的类型映射可能导致内存破坏或运行时崩溃。

### 10.3 资源释放

原生资源应明确由谁负责释放。

避免：

- 重复释放。
- 句柄泄漏。
- 不正确的 SafeHandle 使用。
- 不匹配的分配和释放方式。

## 11. .NET Standard

.NET Standard 是一套 API 规范，不是运行时。

主要用于不同 .NET 实现之间共享库的兼容性。

选择时考虑：

- 消费方框架。
- API 可用性。
- 依赖包兼容性。
- 是否需要支持旧框架。

新项目不应仅因历史习惯就默认创建 .NET Standard 类库。

对于只服务现代 .NET 的库，通常可以直接选择适当的现代 Target Framework。

## 12. 传统项目构建与依赖

传统项目可能使用：

- packages.config。
- PackageReference。
- packages 目录。
- GAC。
- 手工引用 DLL。
- 自定义 MSBuild targets。

维护时应明确实际依赖来源。

避免在不了解构建流程的情况下随意替换 NuGet 管理方式。

## 13. 现代 .NET 迁移

### 13.1 迁移目标

迁移不应只是将 Target Framework 改成新的值。

需要评估：

- 运行时兼容。
- API 可用性。
- 第三方依赖。
- Windows 特定能力。
- 配置系统。
- DI。
- 日志。
- 部署。
- 测试。
- 性能。
- 安全支持。

### 13.2 迁移策略

常见策略：

- 原地迁移。
- 多目标框架。
- 模块逐步迁移。
- 新旧系统并行。
- 渐进式替换。

选择时考虑系统规模、风险和测试能力。

### 13.3 迁移步骤

可以按以下过程执行：

1. 盘点项目和依赖。
2. 确认目标框架。
3. 检查 API 兼容性。
4. 评估第三方组件。
5. 迁移基础库。
6. 迁移应用入口。
7. 调整配置和依赖注入。
8. 处理平台特定代码。
9. 补充测试。
10. 验证部署和运行。
11. 观察性能和稳定性。

### 13.4 迁移与重构分离

尽量将平台迁移和业务架构重构分开。

否则出现问题时，很难确定是运行时变化还是业务逻辑变化导致。

### 13.5 兼容性风险

重点检查：

- API 删除和行为变化。
- 序列化差异。
- 日期时间处理。
- 线程和同步行为。
- 文件路径。
- 编码。
- 证书。
- 网络协议。
- 原生依赖。

## 14. ClickOnce 与 MSIX

### 14.1 ClickOnce

适合部分传统 Windows 桌面应用的发布和更新需求。

关注：

- 发布位置。
- 更新策略。
- 版本。
- 权限。
- 签名。
- 网络访问。

### 14.2 MSIX

MSIX 是 Windows 应用打包和部署技术。

关注：

- Package Identity。
- 签名证书。
- 安装权限。
- 更新。
- 应用隔离。
- 文件和注册表访问。
- 系统兼容性。

选择时应结合应用类型和部署要求。

## 15. 传统 ASP.NET 与 IIS 集成

关注：

- IIS 应用程序池。
- .NET Framework 版本。
- 32 位与 64 位。
- 身份模拟。
- Windows Authentication。
- 文件权限。
- Web.config。
- Handler 和 Module。
- Application Initialization。
- 应用池回收。

遇到部署问题时，应区分：

- 应用代码。
- IIS 配置。
- Windows 权限。
- 运行时安装。
- 网络和证书。

## 16. 实践检查清单

- 是否确认实际 Target Framework？
- 是否了解项目构建方式？
- 是否识别第三方依赖和平台限制？
- 是否理解传统 ASP.NET 生命周期？
- 是否正确处理 UI 线程？
- 是否正确管理 COM 和原生资源？
- 是否考虑 32/64 位兼容？
- 是否明确迁移目标和收益？
- 是否将迁移与重构分开？
- 是否覆盖部署和运行验证？
- 是否保留回滚和恢复方案？

## 17. 官方资料

微软官方文档：

- [.NET Framework](https://learn.microsoft.com/dotnet/framework/)
- [.NET Migration](https://learn.microsoft.com/dotnet/core/porting/)
- [WinForms](https://learn.microsoft.com/dotnet/desktop/winforms/)
- [WPF](https://learn.microsoft.com/dotnet/desktop/wpf/)
- [P/Invoke](https://learn.microsoft.com/dotnet/standard/native-interop/pinvoke)
- [COM Interop](https://learn.microsoft.com/dotnet/standard/native-interop/cominterop)
- [WCF](https://learn.microsoft.com/dotnet/framework/wcf/)
- [WCF 与现代 .NET](https://learn.microsoft.com/dotnet/core/whats-new/dotnet-5#windows-communication-foundation)
- [ASMX 与 WCF 互操作](https://learn.microsoft.com/dotnet/framework/wcf/samples/interoperating-with-asmx-web-services)
- [MSIX](https://learn.microsoft.com/windows/msix/)

社区 / .NET Foundation 项目（自行评估维护状态、许可与支持边界）：

- [CoreWCF](https://github.com/CoreWCF/CoreWCF)
- [SoapCore（在 ASP.NET Core 上提供 SOAP 服务端）](https://github.com/DigDes/SoapCore)

---

## 维护说明

- 本文只维护“定位与范围”中声明的主题，其他主题由对应参考文件负责。
- 版本相关结论（TFM、包版本、API 行为、默认值）更新时应重新核对官方文档，并同步更新“官方资料”。
- 修改后检查：交叉引用是否有效、检查清单是否与正文一致、是否与其他文件产生职责重叠。