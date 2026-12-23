# Kick75 Desk

NuPhy Kick75 IO 的非官方桌面客户端。通过 USB 配置 Windows 和 Mac 两套键位、旋钮、宏和灯光。程序在本机运行，无需登录。

## 下载 2.8.0

| 系统 | 下载 | 说明 |
| --- | --- | --- |
| Windows 10 / 11 | [便携包 ZIP](https://github.com/ycr-sjtu/Kick75Desk/releases/download/v2.8.0/Kick75Desk-2.8.0-portable.zip) · [单文件 EXE](https://github.com/ycr-sjtu/Kick75Desk/releases/download/v2.8.0/Kick75Desk-2.8.0.exe) | [正式版说明与校验文件](https://github.com/ycr-sjtu/Kick75Desk/releases/tag/v2.8.0) |
| Ubuntu 24.04 LTS（amd64） | [安装包 DEB](https://github.com/ycr-sjtu/Kick75Desk/releases/download/ubuntu-v2.8.0-preview.1/kick75desk_2.8.0.ubuntu1_amd64.deb) | [预览版 1 与校验文件](https://github.com/ycr-sjtu/Kick75Desk/releases/tag/ubuntu-v2.8.0-preview.1) · [安装指南](ubuntu/README.md) |

首次使用 Windows 版建议下载便携包，内含中文指南和预设配色。Linux 下的实体键盘读写仍待验证。

[使用指南](docs/guide.md) · [构建与发布](docs/development.md) · [MIT 许可证](LICENSE)

![Kick75 Desk 主键位图，显示 Windows 布局与旋钮控制](docs/images/keymap.png)

## 2.8.0 新功能

- **连接方式**　右上角自动显示 USB 有线、2.4G 无线或蓝牙通道 1 至 3。仅检测到接收器时显示“接收器已插入”。通过 2.4G 正常打字后自动显示“2.4G 无线”，空闲时保留，直到检测到切换、拔出接收器或关闭软件。键盘休眠或关机时也可能保留上次确认的状态。
- **键盘电量**　显示系统提供的蓝牙电量，每 30 秒刷新。Windows 断开蓝牙后会用“上次”标明缓存读数。悬停可查看来源。
- **Codex 侧灯联动**　通过 USB 让 5 颗侧灯显示任务状态。默认执行时为琥珀色，等待授权或收到工具失败事件时为红色，完成时亮绿灯 10 秒，随后恢复原灯效。可分别调整颜色和亮度。

联动默认关闭。在“灯光 → 侧灯 → 联动设置”中启用，审核并信任 Codex Hooks 后保持程序运行。请先将程序放到固定位置。[配置步骤与注意事项](docs/guide.md#键盘电量和-codex-侧灯联动)

| 连接状态与电量 | Codex 侧灯联动 |
| --- | --- |
| ![蓝牙通道 1 与系统电量](docs/images/wireless.png) | ![Codex 任务状态配色与亮度设置](docs/images/codex-lights.png) |

## Windows 版快速开始

解压便携包后运行 `Kick75Desk.exe`，也可直接运行单文件版。两个版本包含同一程序。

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

- 两个平台均可编辑键盘的 Mac 配置。仅支持上表的 IO 型号和已适配固件，不含固件升级、配对管理或整机重置。无线模式下不能直接写入板载配置或控制 Codex 侧灯。
- 连接检测只识别设备来源，不记录按键内容。Codex 联动只保存本地状态、会话与任务标识哈希及过期时间，不保存对话。联动设计参考 [Pixelmoss 的项目](https://github.com/Pixelmoss/codex-kick75-status-lights)。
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
