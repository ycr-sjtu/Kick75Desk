# Kick75 Desk

NuPhy Kick75 IO 的非官方桌面客户端。通过 USB 读写键盘配置，支持 Windows 和 Mac 两套板载布局。程序在本机运行，无需登录。

**Windows 10 / 11**　[下载 2.7.2 正式版](https://github.com/ycr-sjtu/Kick75Desk/releases/tag/v2.7.2) · [更新说明](docs/releases/v2.7.2.md)。修复主背光切回 RGB 自动配色后亮度意外升到 100% 的问题。

**Ubuntu 24.04 LTS**　[下载 2.7.2 预览版 1](https://github.com/ycr-sjtu/Kick75Desk/releases/tag/ubuntu-v2.7.2-preview.1) · [安装与使用指南](ubuntu/README.md)。适用于 Intel / AMD 64 位电脑，包含相同的主背光修复。Linux 下的实体键盘读写仍待验证。

[使用指南](docs/guide.md) · [构建与发布](docs/development.md) · [MIT 许可证](LICENSE)

![Kick75 Desk 主键位图，显示 Windows 布局与旋钮控制](docs/images/keymap.png)

## Windows 版下载与连接

在仓库的 **Releases** 中选择一个版本。首次使用推荐下载 `Kick75Desk-版本号-portable.zip`，解压后运行 `Kick75Desk.exe`。已有配色和说明时也可直接下载单文件 EXE。两个版本包含同一程序。

| 项目 | 支持范围 |
| --- | --- |
| 运行环境 | 64 位 Windows 10 / 11，建议使用 .NET Framework 4.8 或更高的 4.x 版本 |
| 键盘 | Kick75 IO，USB `19F5:1026`，配置接口 `MI_03`，已适配固件 `4.0.18.6` |
| 有线 | 读取、编辑、备份和写入板载配置 |
| 2.4G / 蓝牙 | 按键测试、本机热键与循环宏、离线编辑。板载写入需接线 |

1. 关闭其他版本和 NuPhyIO 网页。用数据线连接键盘，拨到有线模式。
2. 确认标题栏中的固件和系统模式。在“备份”中导出设备快照。
3. 修改先保留在草稿中。点击“写入键盘”，核对变更后确认。写入期间保持连接，完成后程序会读回核对。

**Windows 上空格两侧的 Alt 发出 Win 键时**，先检查键盘背面的 Mac / Win 开关。拨到 Win 后点击右上角刷新。软件内的模式选择只切换编辑对象。

## Windows 版功能

- **键位与旋钮**　两套系统配置各 4 层，支持组合键、媒体键、宏绑定、多击、切换与双键互斥。
- **灯光**　主背光、80 键逐键配色和侧灯共用一个页面。支持拖动涂色、取色、渐变、撤销与重做。
- **按键测试**　按下变橙，松开变绿。可查看未测按键、按住时间和多键并发情况。
- **宏与本机规则**　支持录制、编辑、复制和重复播放。无限循环依赖本机规则窗口，紧急停止键为 **Ctrl + Alt + F11**。
- **设置与备份**　支持两级休眠、防抖、快捷键锁定、自动备份和分项恢复。

| 逐键灯光 | 按键测试 |
| --- | --- |
| ![逐键配色和渐变工具](docs/images/lighting.png) | ![按住和已测按键的不同状态](docs/images/testing.png) |

界面示例由模拟设备生成。更多操作见[使用指南](docs/guide.md)，预设配色位于 [assets/palettes](assets/palettes/)。

## 使用限制与隐私

- 应用运行在 Windows 上，可编辑键盘的 Mac 配置。仅支持上表的 IO 型号和已适配固件，不含固件升级、配对管理或整机重置。
- 本机热键对这台电脑上的所有键盘生效。关闭规则窗口后释放热键。
- 自动备份保存在 `%LOCALAPPDATA%\Kick75Desk\Backups`。配置、宏和本机规则文件可能包含明文按键序列，请勿上传个人备份或录入密码。
- 灯光按当前硬件模式保存。逐键颜色可能在断电后丢失，请单独保存配色方案。

## 从源码构建

在 64 位 Windows 上用 PowerShell 进入仓库根目录，运行以下命令。测试使用模拟键盘，无需连接设备。

```powershell
.\build.ps1 -Test
```

程序输出到 `build\Kick75Desk.exe`。运行 `.\build.ps1 -Package` 可同时构建、测试并生成 Release 文件。也可以在 Visual Studio 中打开 [Kick75Desk.csproj](src/Kick75Desk.csproj)。

[开发与发布流程](docs/development.md)包含目录说明、校验方式和版本标签操作。

## 许可

本项目使用 [MIT 许可证](LICENSE)。项目与 NuPhy 无隶属关系，产品名称仅用于说明兼容性。相关技术资料见[适配与验证](docs/guide.md#适配与验证)。
