# QuickRecord

Windows 本地离线、绿色便携、极简易用的专业录屏工具。当前处于 **M0 技术验证**阶段。

## 项目状态

- 产品定义文档包 V2.2：见 `docs/产品文档/QuickRecord/`
- 源码骨架：已建立，尚未实现功能
- 开发分支：`master`（仓库初始化后）

## 当前阶段：M0 技术验证

依据 `docs/产品文档/QuickRecord/文档/09-研发计划与任务拆分.md`，M0 目标是先验证关键技术链路，再大规模开发 UI。

M0 清单：

| 项 | 内容 | 状态 |
|---|---|---|
| M0-1 | 检查现有仓库、语言、框架、构建方式 | 已完成 |
| M0-2 | 确认目标 Windows 版本 | 待验证 |
| M0-3 | 验证 WGC + D3D11 帧采集 | 待验证 |
| M0-4 | 验证区域 GPU 裁剪 | 待验证 |
| M0-5 | 验证 WASAPI 双路采集 | 待验证 |
| M0-6 | 验证 FFmpeg 编码器与 MP4/MKV 封装 | 待验证 |
| M0-7 | 验证异常终止恢复策略 | 待验证 |
| M0-8 | 输出技术验证报告 | 进行中 |

详细记录见 `docs/产品文档/QuickRecord/文档/M0-技术验证报告.md`。

## 工具链要求

- .NET 10 SDK（.NET 10 LTS）
- Visual Studio 18 或 `dotnet` CLI
- FFmpeg（随 Portable 包分发，M0 阶段需本地验证版本与构建配置）
- Git

## 目录结构

```text
hblwCap/
├── docs/产品文档/QuickRecord/   # 产品文档正式位置（文档/ + 图表/）
├── src/
│   ├── QuickRecord.App/         # WPF 界面
│   ├── QuickRecord.Core/        # 状态机、会话、事件
│   ├── QuickRecord.Capture/     # WGC + D3D11 采集
│   ├── QuickRecord.Audio/       # WASAPI 双路采集
│   ├── QuickRecord.Encoder/     # 编码、封装、恢复
│   ├── QuickRecord.Video/       # 预览与剪切
│   ├── QuickRecord.Infrastructure/ # SQLite、配置、日志
│   └── QuickRecord.Tests/       # xUnit 测试
├── third_party/                 # FFmpeg 等第三方依赖（不入库）
├── scripts/
├── resources/
├── releases/
└── PROJECT-REVIEW.md            # 文档包评审记录
```

## 重要说明

本仓库当前**没有可运行的录屏功能**。所有产品功能以文档定义为基线，必须经过 M0 技术验证和后续里程碑实现。不得以模拟数据或空按钮冒充完成。
