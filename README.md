# OraNotes

常驻桌面的剪贴板随记小框。复制文字自动收录，随手存为随记或记下备忘；兼容 LocalSend 协议，可在局域网内与手机、电脑互发文字和链接。

小框可浮动置顶或仅在桌面显示，也可收起为贴边悬浮球；提供浅色 / 深色主题与可选的关闭按钮行为。

## 功能

- **剪贴板收录**：自动记录复制的文字，去重、最新置顶，并保留来源与时间。
- **随记**：输入区实时显示字符数，`Ctrl+Enter` 保存；支持发送、复制、编辑、删除。
- **撤销与导出**：`Ctrl+Shift+Z` 撤销最近一次删除或清空（仅保留一次，退出后失效）；`Ctrl+Shift+E` 将当前页记录导出为 UTF-8 文本。
- **LocalSend 兼容**：接收附近设备发来的文字 / 链接，或把剪贴板与随记发送到附近设备；支持手动输入 IP。
- **贴边悬浮球**：收起后吸附屏幕左 / 右边缘，单击展开，位置自动记忆。
- **显示方式与主题**：浮动于所有窗口上方 / 仅在桌面显示；浅色 / 深色主题即时切换。
- **关闭行为可选**：标题栏关闭按钮默认最小化到托盘，可在设置中改为退出程序。
- **轻量本地应用**：单文件 exe，无外部依赖；数据仅保存在本机，手动触发检测更新。

## 截图

| 剪贴板 | 随记 |
| --- | --- |
| ![剪贴板](docs/screenshots/clips.png) | ![随记](docs/screenshots/notes.png) |
| **发送到附近设备** | **收到 LocalSend 文字** |
| ![发送](docs/screenshots/send.png) | ![接收](docs/screenshots/incoming.png) |
| **设置** | **右键菜单** |
| ![设置](docs/screenshots/settings.png) | ![右键菜单](docs/screenshots/menu.png) |
| **深色主题** | **贴边悬浮球** |
| ![深色主题](docs/screenshots/dark.png) | ![悬浮球](docs/screenshots/ball.png) |
| **检测更新** | |

![检测更新](docs/screenshots/update.png)

## 安装

从 [GitHub Releases](https://github.com/yuriels/oranotes/releases) 下载安装包（[v1.4.0 安装包](https://github.com/yuriels/oranotes/releases/download/v1.4.0/oranotes-1.4.0-setup.exe) / [SHA-256](https://github.com/yuriels/oranotes/releases/download/v1.4.0/oranotes-1.4.0-setup.exe.sha256)），或直接运行[免安装版](https://github.com/yuriels/oranotes/releases/download/v1.4.0/OraNotes.exe)。

- 支持 Windows 10 / 11（64 位），依赖系统自带的 .NET Framework 4.x。
- 按当前用户安装，无需管理员权限；默认目录 `%LOCALAPPDATA%\Programs\Oranotes`。
- 开始菜单快捷方式自动创建，桌面快捷方式可选；升级保留数据与设置，卸载保留 `%APPDATA%\Oranotes`。
- 首次启用 LocalSend 时如弹出 Windows 防火墙提示，请选择允许局域网访问。
- 详细安装流程与退出码见 [安装版重构说明](docs/安装版重构说明.md)；使用说明见 [docs/使用说明.txt](docs/使用说明.txt)。

## 使用

| 操作 | 方式 |
| --- | --- |
| 收录剪贴 | 任意程序中 `Ctrl+C`，自动出现在「剪贴板」页 |
| 切换页面 | `Ctrl+1` / `Ctrl+2` / `Ctrl+Tab` |
| 写随记 | `Ctrl+N` 聚焦输入框，`Ctrl+Enter` 保存 |
| 撤销删除 / 清空 | `Ctrl+Shift+Z`（仅最近一次，退出后失效） |
| 导出当前列表 | `Ctrl+Shift+E`，导出为 UTF-8 文本 |
| 发送到附近设备 | 标题栏「发送」或右键菜单「发送剪贴板内容…」，`Ctrl+Enter` 发送，`F5` 刷新 |
| 收起为悬浮球 | 标题栏收起按钮或右键菜单；拖动贴边，单击展开 |
| 关闭主窗口 | 右上角关闭按钮：默认最小化到托盘，可在「设置 → 关闭按钮」改为退出 |
| 隐藏 / 恢复窗口 | 右键菜单「隐藏到托盘」；单击托盘图标或再次运行 OraNotes 恢复 |
| 检测更新 | 设置或右键菜单中的「检测更新…」 |

### LocalSend

- **接收**：支持文字 / 链接；默认先确认再收下并复制到剪贴板，可在设置中关闭确认。
- **发送**：自动发现附近设备，也可在发送对话框中手动输入 IP；支持 HTTP 与 HTTPS（证书指纹校验）。
- **端口**：默认 TCP/UDP `53317`，被占用时自动顺延；仅接收文字，不支持 PIN 与逆向下载 API。
- **自定义更新源**：可在 `settings.json` 中设置 `updateUrl`（`http://` 或 `https://`），返回 GitHub Releases API 或简单清单 JSON（`version`、`notes`、`download`、`size`）均可。

## 数据与隐私

- 数据目录：`%APPDATA%\Oranotes`，包含 `data.json`（剪贴与随记）、`settings.json`（设置）。
- 剪贴板只收录文本，单条上限 50,000 字符；图片、视频等非文本内容不保存。
- LocalSend 仅在局域网内直接收发；检测更新只在手动触发时访问更新地址，程序不上传任何数据。
- 隐私与安全问题请按 [SECURITY.md](SECURITY.md) 私下报告。

## 构建

环境要求：Windows + .NET Framework 4.x；制作安装包需 NSIS 3.13（默认查找 `build\toolchain\nsis-3.13\Bin\makensis.exe`，也可用 `-NsisPath` 指定）。

```powershell
# 运行核心测试，重建图标与品牌资产，编译免安装版 dist\OraNotes.exe
.\build.ps1

# 重建应用与安装包，并生成 SHA-256 校验文件
.\build-installer.ps1

# 隔离目录安装 / 升级 / 卸载测试
.\tools\TestInstaller.ps1 -NsisPath '.\build\toolchain\nsis-3.13\Bin\makensis.exe'
```

`build.ps1` 会先运行 138 项核心测试，再编译主程序；`tools/TestUiDetails.cs` 提供 5 项界面回归检查。主程序内嵌 Inter Display SemiBold、JetBrains Mono 字体与图标，正文使用系统自带的微软雅黑 UI。

### 字体与许可

| 字体 | 用途 | 授权 |
| --- | --- | --- |
| Inter Display SemiBold | 品牌字标、展示字 | SIL OFL 1.1 |
| JetBrains Mono | 等宽时间、版本号与标签 | SIL OFL 1.1 |
| Microsoft YaHei UI | 正文与强调（系统字体，不内嵌） | 随 Windows 系统授权 |

授权文本见 `assets/licenses/`，安装目录 `licenses/` 同步附带。本项目基于 [MIT License](LICENSE) 开源。

## 目录结构

| 路径 | 说明 |
| --- | --- |
| `src/` | 程序源码：界面与绘制、数据模型、LocalSend、检测更新与各模块测试 |
| `assets/` | 应用图标、`brand/` 品牌资产、内嵌字体与授权文本 |
| `tools/` | 图标与安装器美术生成、界面回归与安装器测试脚本 |
| `installer/` | NSIS 安装包脚本与版本定义 |
| `docs/` | 使用说明、细节优化与安装版重构说明、界面截图 |
| `build.ps1`、`build-installer.ps1` | 应用与安装包构建脚本 |
| `dist/` | 本地构建产物（不纳入版本控制） |

## 已知限制

- 仅支持 Windows 10 / 11 64 位；Windows 11 使用系统原生圆角，Windows 10 使用直角细边框。
- 剪贴板与 LocalSend 仅处理文字，不处理图片、富文本或文件对象。
- 安装包未进行代码签名，Windows SmartScreen 可能提示未知发布者。
- 部分 Wi-Fi / 企业网络会屏蔽组播，此时可在发送对话框中手动输入对方 IP。
- 「仅在桌面显示」依赖资源管理器的桌面层（WorkerW）；独占全屏程序之上不会显示置顶小框。
