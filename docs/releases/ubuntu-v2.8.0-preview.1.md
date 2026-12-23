## Kick75 Desk 2.8.0 · Ubuntu 24.04 预览版 1

适用于 Ubuntu 24.04 LTS（amd64）和 NuPhy Kick75 IO。支持设置键位、旋钮、板载宏、主背光、逐键灯和侧灯。写入需要 USB 数据线和固件 **4.0.18.6**。

- 右上角显示连接方式和系统提供的蓝牙电量。仅检测到接收器时显示“接收器已插入”。若桌面用户已有对应输入设备权限，通过 2.4G 打字后自动显示“2.4G 无线”，空闲时保留。
- 新增可选的 Codex 侧灯联动。在“灯光 → 侧灯 → 联动设置”中启用并审核 Hooks。需保持 USB 连接和应用运行。
- 实体键盘读写已在 Windows 验证，Linux 实机仍待验证。本预览版不包含 Windows 的全局改键和无限循环。

### 安装

下载本页的 DEB 和 `SHA256SUMS.txt`，在下载目录中执行以下命令。

```sh
sha256sum -c SHA256SUMS.txt && sudo apt install ./kick75desk_2.8.0.ubuntu1_amd64.deb
```

安装完成后重新插拔键盘。可先运行 `kick75desk --check-usb` 检查有线连接，写入前请导出备份。详见[安装与使用指南](https://github.com/ycr-sjtu/Kick75Desk/blob/ubuntu-v2.8.0-preview.1/ubuntu/README.md)。
