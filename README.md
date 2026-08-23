<p align="center">
  <a href="https://github.com/JenTsao/XiaoPengPDF/actions/workflows/ci.yml"><img src="https://github.com/JenTsao/XiaoPengPDF/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <img src="https://img.shields.io/badge/Platform-Windows%20%7C%20Linux%20%7C%20macOS-0078D4?style=flat-square&logo=windows&logoColor=white" alt="Platform" />
  <img src="https://img.shields.io/badge/.NET-9.0-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET" />
  <img src="https://img.shields.io/badge/Avalonia-11.2.0-1B1B1B?style=flat-square" alt="Avalonia" />
  <img src="https://img.shields.io/badge/License-Apache%202.0-43A047?style=flat-square" alt="License" />
</p>

<h1 align="center">小鹏 PDF 阅读器</h1>

<p align="center">
  <b>一款基于 <a href="https://avaloniaui.net/">Avalonia UI</a> 开发的跨平台 PDF 阅读器</b><br/>
  支持 Windows、Linux 与 macOS，轻量、流畅、开源学习向
</p>

---

## 目录

- [功能特性](#功能特性)
- [技术栈](#技术栈)
- [项目结构](#项目结构)
- [快速开始](#快速开始)
- [快捷键](#快捷键)
- [许可证](#许可证)

## 功能特性

- **排版视图模式** — 支持单页视图、连续纵向滚动、双页并排（对开）与双页连续滚动
- **智能预加载与缓存** — 内置 LRU 页面位图缓存与前后页后台预渲染，翻页即刻响应
- **文件操作** — 打开、关闭 PDF 文件，并支持打印
- **视图控制** — 缩放（放大 / 缩小）、适应宽度、适应页面、全屏模式
- **页面导航** — 上一页 / 下一页，跳转指定页码
- **搜索功能** — 在文档中搜索文本并高亮结果
- **书签管理** — 添加、删除书签，一键跳转
- **大纲导航** — 展示 PDF 大纲结构，快速定位章节
- **缩略图预览** — 页面缩略图快速浏览
- **最近文件** — 记录并快速打开最近访问的文档
- **主题切换** — 支持浅色 / 深色主题

## 技术栈

| 类别 | 选型 |
|------|------|
| 框架 | Avalonia UI 11.2.0（跨平台 UI 框架） |
| 语言 | C# / .NET 9.0 |
| 架构 | MVVM（CommunityToolkit.Mvvm） |
| PDF 渲染 | Pdfium |
| 日志 | Serilog |

## 项目结构

```
XiaoPengPDF/
├── src/
│   ├── XiaoPengPDF/                  # 主应用程序
│   │   ├── Views/                    # 视图层
│   │   ├── ViewModels/               # 视图模型层
│   │   ├── Styles/                   # 样式资源
│   │   └── Utils/                    # 工具类（像素转 Bitmap 等）
│   ├── XiaoPengPDF.Core/             # 核心接口与模型
│   │   ├── Enums/                    # 枚举类型
│   │   ├── Interfaces/               # 服务接口
│   │   └── Models/                   # 数据模型
│   ├── XiaoPengPDF.Infrastructure/   # 基础设施层
│   │   ├── Configuration/            # 配置
│   │   └── Logging/                  # 日志服务
│   ├── XiaoPengPDF.Pdfium/           # Pdfium 渲染实现（P/Invoke 封装）
│   └── XiaoPengPDF.Services/         # 业务服务层
├── tests/
│   └── XiaoPengPDF.Tests/            # xUnit 单元测试
└── XiaoPengPDF.sln                    # 解决方案文件
```

## 快速开始

### 环境要求

- [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) 或更高版本
- 支持的操作系统：Windows / Linux / macOS

### 构建项目

```bash
cd src/XiaoPengPDF
dotnet build
```

### 运行项目

```bash
dotnet run
```

### 发布应用

```bash
# Windows 自包含发布
dotnet publish -c Release -r win-x64 --self-contained

# Linux 自包含发布
dotnet publish -c Release -r linux-x64 --self-contained

# macOS 自包含发布
dotnet publish -c Release -r osx-x64 --self-contained
```

### 运行测试

```bash
dotnet test
```

## CI / CD

| 工作流 | 触发条件 | 内容 |
|--------|----------|------|
| **CI** | push / PR 到 `main` | 三系统（Ubuntu / Windows / macOS）Release 构建矩阵 + 单元测试 |
| **Release** | 推送 `v*` 标签 | 四平台自包含发布（win-x64、linux-x64、osx-x64、osx-arm64）并自动创建 GitHub Release |

发布示例：

```bash
git tag v1.0.1
git push origin v1.0.1
```

依赖更新由 [Dependabot](https://docs.github.com/zh/code-security/dependabot) 每周自动提交 PR（NuGet 包与 GitHub Actions）。

## 快捷键

| 快捷键 | 功能 |
|--------|------|
| `Ctrl+O` | 打开文件 |
| `Ctrl+F` | 打开 / 关闭搜索 |
| `Enter`（搜索框） | 执行搜索 |
| `Esc` | 关闭搜索 / 退出全屏 |
| `PageUp` / `←` | 上一页（双页模式下步进 2 页） |
| `PageDown` / `→` | 下一页（双页模式下步进 2 页） |
| `Home` / `End` | 第一页 / 最后一页 |
| `+` / `-` | 放大 / 缩小 |
| `Ctrl` + 滚轮 | 缩放 |
| `Ctrl+1` | 适应宽度 |
| `Ctrl+0` | 适应页面 |
| `Ctrl+Alt+1` | 切换为单页视图 |
| `Ctrl+Alt+2` | 切换为连续滚动模式 |
| `Ctrl+Alt+3` | 切换为双页并排模式 |
| `Ctrl+Alt+4` | 切换为双页连续滚动模式 |
| `F11` | 全屏切换 |

## 许可证

本项目基于 [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0) 开源协议发布。

```
Copyright 2026 XiaoPengPDF

Licensed under the Apache License, Version 2.0 (the "License");
you may not use this file except in compliance with the License.
You may obtain a copy of the License at

    http://www.apache.org/licenses/LICENSE-2.0

Unless required by applicable law or agreed to in writing, software
distributed under the License is distributed on an "AS IS" BASIS,
WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
See the License for the specific language governing permissions and
limitations under the License.
```

> Made with ❤️ and Avalonia UI
