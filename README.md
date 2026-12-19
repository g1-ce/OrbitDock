# 星港启动器 · OrbitDock

用一个窗口启动 Windows 应用、游戏、文件夹、文档和网站。支持分组嵌套、拖动整理、收藏、搜索和最近启动记录。

## 下载 v1.0.0

| 文件 | 使用方法 |
| --- | --- |
| [Windows 免安装 ZIP](https://github.com/g1-ce/OrbitDock/raw/refs/heads/main/download/OrbitDock-v1.0.0-win.zip) | 推荐。解压到固定目录，双击 **星港启动器.exe**。另附中文说明与桌面快捷方式工具。 |
| [单文件 EXE](https://github.com/g1-ce/OrbitDock/raw/refs/heads/main/download/OrbitDock.exe) | 保存到固定目录，双击 **OrbitDock.exe** 即可运行。 |
| [SHA-256 校验值](download/SHA256SUMS.txt) | 用于核对两个下载文件。 |

需要登录有此私有仓库访问权限的 GitHub 账号。也可以打开 [下载目录](download)，选择文件后点击 **Download raw file**。

## 快速上手

1. 使用 Windows 10 或 11，并确保系统提供 .NET Framework 4.8。成品已编译，无需开发环境。
2. 需要桌面图标时，在解压目录双击 **创建桌面快捷方式.vbs**。如果系统没有 VBScript，右键程序，选「发送到 → 桌面快捷方式」。
3. 首次启动会复制本机桌面的快捷方式，保留原图标。按 **Ctrl + K** 搜索，运行期间按 **Ctrl + Alt + 空格** 可唤出窗口。
4. 将组名拖到其他组上即可嵌套，拖到左栏空白处可恢复顶层。把应用拖入多个分组时会保留原有归属。

更多用法见 [使用说明](使用说明.md)。

## 备份范围

仓库保存源码、图标与插画、构建脚本、测试和免安装成品。个人分组、快捷方式、收藏与启动记录仅保存在本机。若要迁移个人资料，请退出程序后单独备份 `%LOCALAPPDATA%\OrbitDock`。换电脑后还需要检查应用安装路径。

## 构建

在安装了 Visual Studio 2022 和 .NET Framework 4.8 的 Windows 电脑上，使用 PowerShell 进入项目根目录。退出当前启动器，再执行以下命令。

```powershell
.\build.ps1
.\package.ps1
```

构建脚本可加 `-Redraw` 重新绘制图标和插画，或加 `-Stage` 将 EXE 输出到 test 目录。`-Test` 会在本地 test 目录中复制当前桌面的快捷方式并生成测试截图。请勿提交这些个人数据。
