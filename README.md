# Frameless Window

基于 **.NET 10 文件级 C#（`dotnet run main.cs`）+ `Microsoft.Windows.CsWin32`** 实现的零 UI 框架纯裸 Win32 原生无边框窗口底壳，完整修复了 Windows 10 与 Windows 11 下无边框窗口的**原生 DWM 阴影、1px 边框颜色、非激活态顶边发白与高 DPI 缩放**问题。

## 特性

- **零 UI 框架依赖**：不依赖 WPF / WinUI 3，直接使用 `CsWin32` 源生成器调用原生 Win32 & DWM API。
- **Win10 / Win11 原生阴影与边框修复**：
  - 不改系统注册表、不手绘假边框，保留原生 DWM 阴影与 Win11 原生圆角。
  - 通过 `DWMWA_USE_IMMERSIVE_DARK_MODE`（属性 `20`，兼容旧版 Win10 回退 `19`）切换深色原生 1px 边框。
  - **Win10 顶边修复**：非最大化时仅扩展 `cyTopHeight = 1`；激活态顶行填 `BLACK_BRUSH` 防止 GDI `Alpha=0` 污染 DWM 原生暗色边框；失活态通过 32-bit `CreateDIBSection` 写入预乘半透明灰（`0x702B2B2B`），与左右下原生未激活边框保持一致。
- **完整窗口交互**：
  - 8 方向边缘/角区无边框缩放（`WM_NCHITTEST`）。
  - **Win11 Snap Layouts**：最大化/还原按钮返回 `HTMAXBUTTON`，并接管 `WM_NCMOUSEMOVE` / `WM_NCLBUTTONDOWN` / `WM_NCLBUTTONUP` 防止系统绘制老式按钮鬼影。
  - **Per-Monitor V2 高 DPI 适配**：响应 `WM_DPICHANGED` 自动重定位与缩放标题栏/按钮尺寸。
  - **原生系统菜单**：标题栏右键（`WM_NCRBUTTONUP`）弹出系统菜单。

---

## Release 下载与运行环境要求

在 GitHub **Releases** 页面提供两个已编译的单文件可执行程序，均适用于 **Windows 10 (1809 及以上) / Windows 11（64 位 `x64`）**：

| Release 文件建议命名 | 对应构建产物 | 文件大小 | 运行环境要求 | 适用场景 |
| :--- | :--- | :--- | :--- | :--- |
| **`FramelessWindow-win-x64-self-contained.exe`** | `dist/self-contained/main.exe` | ~10.5 MB | **无需安装任何运行时**（仅需 Win10/11 64 位系统） | 开箱即用，发给任意 Windows 电脑直接双击运行（首次启动会将内置原生库解压到 `%TEMP%\.net`） |
| **`FramelessWindow-win-x64-framework-dependent.exe`** | `dist/framework-dependent/main.exe` | ~224 KB | **需预先安装 [.NET 10 Runtime (`win-x64`)](https://dotnet.microsoft.com/download/dotnet/10.0)**（.NET 10 Runtime 或 .NET 10 Desktop Runtime 均可） | 本机已装 .NET 10，追求极小体积 |

> 如果目标机器未安装 .NET 10 运行时却运行了依赖框架版本，系统会提示下载引导；不确定对方环境时请直接下载 **Self-Contained（自包含版）**。

---

## 从源码运行与打包

### 开发环境要求

- **操作系统**：Windows 10 (1809+) / Windows 11（`x64`）
- **SDK**：[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- **无需安装 Visual Studio 或 C++ Build Tools**

### 直接运行

```powershell
dotnet run main.cs
```

### 打包单文件 `.exe`（无需 C++）

> .NET 10 单文件程序默认启用 NativeAOT（`PublishAot=true`，需要 C++ 链接器）。显式指定 `-p:PublishAot=false` 即可在**不安装 C++** 的情况下打包单文件 `.exe`。

**1. 自包含 + 裁剪 + 压缩单文件（~10.5 MB，零运行环境依赖）：**

```powershell
dotnet publish main.cs `
  -c Release -r win-x64 `
  --self-contained true `
  -p:PublishAot=false `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:PublishTrimmed=true `
  -p:TrimMode=full `
  -p:EnableCompressionInSingleFile=true `
  -p:InvariantGlobalization=true `
  -p:DebugType=none `
  -p:DebugSymbols=false `
  -o dist/self-contained
```

**2. 依赖框架单文件（~224 KB，需目标机有 .NET 10 Runtime）：**

```powershell
dotnet publish main.cs `
  -c Release -r win-x64 `
  --self-contained false `
  -p:PublishAot=false `
  -p:PublishSingleFile=true `
  -p:DebugType=none `
  -p:DebugSymbols=false `
  -o dist/framework-dependent
```

---

## 项目结构

```text
Frameless Window/
├── main.cs              # .NET 10 文件级 C# 入口、Win32 消息循环、DWM 边框与自绘逻辑
├── NativeMethods.txt    # CsWin32 源生成器所需的 Win32 API / 结构体清单
├── .gitignore           # 忽略编译产物、dist/ 与编辑器配置
├── LICENSE              # MIT 开源协议
└── README.md
```

## 开源协议

本项目基于 [MIT License](LICENSE) 开源。
