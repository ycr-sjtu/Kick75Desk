# Kick75 Desk · Ubuntu 桌面版

**2.8.0 Ubuntu 预览版 1** 面向 Ubuntu 24.04 LTS（amd64，Intel / AMD 64 位）。适用于 NuPhy Kick75 IO 有线版协议，USB 标识为 `19f5:1026`，配置接口为 `03`。写入仅对已适配的 **4.0.18.6** 固件开放。其他固件如果能够通过设备检查，只能读取。暂不支持 QMK / VIA、HE 或其他型号。

本版增加自动连接识别、电量显示和可选的 Codex 侧灯联动。Windows 和 Ubuntu 共用侧灯写入逻辑，实机验证在 Windows 上完成。Linux 下的实体键盘读写仍待验证。此软件为非官方项目。

## 安装

从 [Ubuntu 2.8.0 预览版 1](https://github.com/ycr-sjtu/Kick75Desk/releases/tag/ubuntu-v2.8.0-preview.1) 下载 `kick75desk_2.8.0.ubuntu1_amd64.deb` 和同一页的 `SHA256SUMS.txt`。在这两个文件所在目录打开终端，校验通过后安装。

```sh
sha256sum -c SHA256SUMS.txt && sudo apt install ./kick75desk_2.8.0.ubuntu1_amd64.deb
```

安装包自带 .NET 运行时，apt 会处理系统依赖。安装完成后重新插拔键盘，保持有线，关闭 NuPhyIO 网页。建议将键盘背面的系统开关拨到 **Win**，这样空格两侧为 Alt。Mac 模式下 Cmd 在 Ubuntu 通常对应 Super。

在应用菜单中打开 **Kick75 Desk**，也可在终端运行 `kick75desk`。以登录桌面的普通用户运行。可先单独检查 USB，以下命令只读取设备，不改动配置，不输出按键或宏内容。

```sh
kick75desk --check-usb
```

## 使用

1. 打开「备份」并导出原配置，妥善保管 `.k75` 文件。宏动作在文件中可读，请避免录制敏感信息。
2. 在「键位」编辑 Windows 或 Mac 两套板载布局，每套含基础、Fn、Fn + M、Fn + X 四层。切换编辑页不会拨动实体系统开关。调整旋钮、组合键、宏与高级键后，改动保留在草稿中。
3. 「宏录制」支持板载序列、鼠标动作、延时、有限重复、绑定和 JSON 导入导出。「灯光」包含主背光、80 键逐键配色、侧灯和渐变，附带配色位于 `/opt/kick75desk/palettes`。部分固件断电后不能保留自定义色，请另存 `.k75rgb`。
4. 在「设置」调整休眠、防抖与快捷键锁定。只写当前硬件模式的灯光，切换硬件开关后请重新读取。
5. 点击「写入键盘」并核对变更。软件会重读设备、保存并校验原配置，再写入、读回验证。写入期间不要拔线、拨开关或同时打开其他控制台。如果中途失败，请重新读取并从「备份」分项恢复，不能假设已自动恢复所有改动。

自动备份默认位于 `~/.local/share/Kick75Desk/Backups`，遵循 `XDG_DATA_HOME`。支持 Windows 版的模式标记备份，离线编辑需要 4.0.18.6 的快照。接线后点「核对草稿」，原配置已改变时会停下，先导出草稿再重新读取。旧备份缺少模式标记时跳过灯光。

## 按键测试与无线使用

在主键位图选「按键测试」，按住变橙，松开变绿。可查未测清单和本次统计。同一键值对应多个位置时，点击实际按下的黄色键帽确认。出厂布局用 Fn + Del 的 Insert 输出验证 Fn。

- 测试和录制只接收当前窗口的输入，失焦会暂停测试或结束录制。来自其他键盘的输入也可能被计入。桌面环境可能先处理 Super、Alt + Tab、音量键等，未收到事件不代表开关损坏。
- 2.4G 和蓝牙可使用前台按键测试，也可打开快照离线编辑，写入需接 USB。暂未移植 Windows 本机全局改键或无限循环。
- 右上角每 2 秒从系统输入设备列表识别有线、蓝牙 1 至 3 和接收器。仅检测到接收器时显示“接收器已插入”。当前用户已有对应输入设备权限时，程序通过轮询检测活动，不读取事件内容。通过 2.4G 正常打字后自动显示“2.4G 无线”，空闲时保留，直到检测到通道切换、接收器断开或软件退出。无权限时只显示“接收器已插入”，无需更改权限。
- 顶部每 30 秒读取一次 `/sys/class/power_supply`。只有系统提供 Kick75 IO-1、IO-2 或 IO-3 的设备名和有效电量时才显示百分比。没有唯一读数时显示“电量 —”。

## Codex 侧灯联动

使用 USB 连接，在「灯光 → 侧灯 → 联动设置」调整颜色和亮度。可预览 3 秒。点击「启用联动」并确认后，程序会备份并合并用户的 `~/.codex/hooks.json`，遵循 `CODEX_HOME`。请在本地 Codex CLI 的 `/hooks` 中审查并信任指向 `/opt/kick75desk/Kick75Desk --codex-hook` 的 6 个命令，重新打开会话。保持本程序运行。

5 颗灯共同表示任务状态。默认执行中为琥珀色，等待授权或工具失败为红色，完成为绿色。10 秒后恢复原灯效。并行会话按失败、授权、执行、完成的顺序显示。仅保存状态、标识哈希及过期时间，存放在 `~/.local/share/Kick75Desk/Codex`，遵循 `XDG_DATA_HOME`。不保存对话内容。

首次联动前自动备份，状态滞留可点「重置状态」。若意外断开，请接回原键盘并从备份核对灯光。卸载前点「停用联动」，再重新打开 Codex。联动设计参考 [Pixelmoss 的项目](https://github.com/Pixelmoss/codex-kick75-status-lights)。

## 排查与卸载

- 设备未找到时，检查有线模式和数据线，确认 `lsusb -d 19f5:1026` 有输出，且只连接一把同型号键盘。
- 如果提示权限不足，确认规则 `/usr/lib/udev/rules.d/70-kick75desk.rules` 已安装，重新插拔 USB 并在活动的本机桌面会话中运行。规则仅为指定配置接口添加 `uaccess`。不要对全部 `hidraw` 开放写权限。
- 默认使用 X11 后端，Wayland 会话需有 XWayland。如果文件选择器不可用，检查桌面文件门户是否正常运行。
- 用 `sudo apt remove kick75desk` 卸载，再拔插一次键盘。用户目录中的备份会保留。

## 从仓库根目录构建

开发环境需要 .NET 10 SDK、Python 3.9+ 和中文字体。使用干净的输出目录。

```sh
dotnet restore ubuntu/tests/Ubuntu.Tests.csproj --locked-mode
dotnet run --project ubuntu/tests/Ubuntu.Tests.csproj --no-restore -c Release -- build/ubuntu-test
dotnet publish ubuntu/Kick75Desk.Ubuntu.csproj --no-restore -c Release -r linux-x64 --self-contained true -o build/ubuntu-publish
python3 ubuntu/package.py
```

产物在 `dist/ubuntu/`。本地构建和 Actions 产物名使用 `2.8.0~ubuntu1`。请搭配同一来源的校验文件使用。GitHub Actions 的 Ubuntu 任务还会在临时 Ubuntu 24.04 环境安装软件包、通过 Xvfb 启动 `kick75desk --smoke-test` 并卸载。该启动检查不访问真实键盘。自动化任务只保存构建产物，不会发布 Release。

设备通信参考 [Linux 内核 hidraw 文档](https://docs.kernel.org/hid/hidraw.html)，权限匹配遵循 [udev 规则文档](https://man7.org/linux/man-pages/man7/udev.7.html)。运行环境参考 [Avalonia Linux 部署指南](https://docs.avaloniaui.net/docs/deployment/linux) 和 [.NET 在 Ubuntu 上的系统依赖](https://learn.microsoft.com/en-us/dotnet/core/install/linux-ubuntu-install)。
