<div align="center">

<img src="assets/hero.jpg" alt="StageFlow Suite Hero" width="100%" />

<br />
<br />

# StageFlow Suite

### 桌面，本该如此纯粹。

一套受极简桌面交互美学启发的 Windows 轻量桌面组件套件：**TopClock**（顶部极简时钟）与 **StageFlow**（左侧 3D 窗口流）。<br />
原生编译 · 零外部依赖 · 低至 ~80 MB 内存

[下载最新版本 (Releases)](https://github.com/Ouuu101/StageFlow-Suite/releases) · [快速编译](#从源码构建) · [English](#-english)

</div>

---

<div align="center">
<img src="assets/bento.jpg" alt="Feature Bento Grid" width="100%" />
</div>

<br />

## StageFlow · 秩序，如风流动

让焦点留在中央，让切换停在手边。

- **统一 3D 透视** —— 所有预览卡共享同一透视灭点，无论窗口宽窄，卡片左边线与左下角应用图标严格垂直对齐，上下边缘自然平行。
- **悬停，即刻回应** —— 指针移入时，卡片平滑放大并优雅回正，选谁，一眼明晰。
- **60fps 双向飞跃** —— 点击切换窗口时，原前台窗口柔和缩小并漂移收纳至左栏，目标窗口同步从左栏飞出展开。
- **保留你的全屏背景** —— 默认开启「叠加小窗模式」，从左侧打开副应用时保持主应用全屏铺底，工作流不再被打断。
- **一切由你掌控** —— 支持白名单自选应用、右键单卡置顶或隐藏、`0~30` 秒自主调节停留时长，以及遮挡自动收起。
- **高分辨率清晰预览** —— `760px` 超采样捕获，网页文字与软件界面纤毫毕现。

---

## TopClock · 时间，融于风景

不是悬浮在桌面的插件，而是壁纸本身的一部分。

- **极简锁屏风格排版** —— 顶部居中排布日期与加粗无衬线时间，配合柔和环境投影，与任意壁纸自然融合。
- **静默置底** —— 始终驻留在所有普通窗口下方，不抢占任务栏与 `Alt+Tab`，只在回到桌面时优雅呈现。
- **恰到好处的自由** —— 左键自由拖拽、右键锁定位置、切换 12/24 小时制、中英文日期格式及开机自启。

---

## 原生打造，轻如无物

没有繁重的浏览器内核运行时，没有冗杂的后台服务。  
全部基于 Windows 原生 **.NET / WPF 3D 引擎**单文件源码实现，不依赖任何第三方库，系统自带编译器 2 秒即可构建。

| 组件 | 实测内存占用 | 外部依赖 | 运行实例控制 | 配置文件 |
| :--- | :--- | :--- | :--- | :--- |
| **TopClock** | ~90 MB | 零依赖 | 内置防多开锁 | `settings.ini` |
| **StageFlow** | ~82 MB | 零依赖 | 内置防多开锁 | `settings.ini` |

---

## 快速使用

### 方式一：直接下载（推荐）
前往右侧 [**Releases**](https://github.com/Ouuu101/StageFlow-Suite/releases) 页面下载编译好的 `TopClock.exe` 与 `StageFlow.exe`，放到任意文件夹双击即可运行。

### 方式二：从源码构建
无需安装 Visual Studio，在 Windows 10 / 11 上直接运行根目录的 `build.bat` 即可完成编译（产物位于 `releases\` 目录）：

```bat
build.bat
```

---

## 免责声明与开源协议

- **声明**：本项目为独立编写的 Windows 原生开源工具，仅借鉴极简桌面交互理念，与任何第三方商业品牌或操作系统厂商均无关联；代码中不捆绑任何第三方受版权保护的字体、图标或壁纸资源。
- **协议**：基于 [MIT License](LICENSE) 开源，欢迎提交 Issue 或 Pull Request。

---

<a id="-english"></a>

## English

**Desktop, distilled.**  
A lightweight Windows desktop suite inspired by minimalist stage & lock-screen workflows—featuring **TopClock** and **StageFlow**. Built purely with native .NET/WPF, zero third-party dependencies, and ~80 MB memory footprint.

- **Unified 3D Perspective Shelf**: Shared vanishing point across all cards with vertically aligned left edges and crisp app icon badges.
- **Smooth 60fps Transitions**: Fluid cross-glide animations when switching apps, plus **Overlay Popup Mode** to keep your fullscreen main workspace untouched underneath.
- **Customizable Dwell & App Picker**: Whitelist/blacklist apps, pin favorites to the top, and fine-tune auto-hide dwell duration (`0–30s`).
- **Top-Center Desktop Clock**: Pinned cleanly at the desktop layer below all windows, featuring draggable positioning, 12/24h toggle, and startup support.
- **Single-Instance & Portable**: Built-in Mutex guard prevents duplicate processes; builds in 2 seconds via `build.bat` using Windows' built-in C# compiler.
