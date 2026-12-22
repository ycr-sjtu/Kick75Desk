# 构建和发布 Kick75 Desk

## 目录

| 路径 | 用途 |
| --- | --- |
| `src/Device` | USB HID 接口、通信协议、扩展数据、蓝牙状态 |
| `src/Configuration` | 配置模型、按键映射、板载宏、写入校验、离线合并和恢复 |
| `src/Input` | 宏录制、按键统计、Windows 热键和本机播放 |
| `src/Shared` | 两端共用的键位图、赋值逻辑与变更说明 |
| `src/UI` | WPF 主窗口和对话框，部分视图也由 Ubuntu 版编译 |
| `ubuntu` | Avalonia 桌面客户端、Linux hidraw、打包脚本和无窗口测试 |
| `src/Properties/AssemblyInfo.cs` | 应用版本和程序集信息 |
| `assets` | 应用图标、公开配色和打包清单 |
| `tests` | 模拟设备、协议与回滚测试、输入与导航检查、离屏渲染 |
| `tools` | 图标生成工具和发布打包脚本 |
| `build`、`dist` | 本地生成物，Git 忽略 |

## Ubuntu 开发与打包

参见 [Ubuntu 构建指南](../ubuntu/README.md)。Ubuntu 项目直接编译共用配置、协议与部分视图，在编译时定义 `AVALONIA`。修改共用文件后应同时运行两个平台的测试。Ubuntu 工作流会保存单独的安装包与校验文件，现有 Windows 标签发布流程保持独立。

## Windows 开发

命令行构建使用 64 位 Windows 上的 .NET Framework 4.x 编译器和 WPF，无需还原 NuGet 包。可用 Windows PowerShell 5.1 或 PowerShell 7。若使用 Visual Studio，请安装 .NET Framework 4.7.1 目标包并打开 `src/Kick75Desk.csproj`。

```powershell
.\build.ps1
.\build.ps1 -Test
.\build.ps1 -Package
```

三个命令分别用于编译、编译并测试、编译测试后打包。发布时只需执行最后一个。命令行程序位于 `build\Kick75Desk.exe`。Visual Studio 生成的调试程序位于 `src\bin`。

如果 Windows PowerShell 默认禁止执行本地脚本，可在确认源码可信、且电脑管理策略允许的前提下，仅为本次构建进程指定 `RemoteSigned`。这不会修改长期执行策略。

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1 -Package
```

测试通过 `Fake` 模拟硬件，界面测试构造离线窗口，结果保存在 `build\page*.png`。测试不会访问真实 USB 配置接口。README 示例使用第 31、25、32 号渲染图。上传图片前务必检查隐私信息。

修改配色时，将 240 字节的 `.k75rgb` 文件放入 `assets/palettes`，并在 `assets/palettes.txt` 中登记文件名。每个文件按 80 个按键、每键 3 个 RGB 字节排列。更改图标时，在根目录运行以下命令，检查 `build\Kick.ico` 后再替换 `assets\Kick75Desk.ico`。

```powershell
New-Item -ItemType Directory -Force -Path build | Out-Null
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:build\MakeIcon.exe tools\MakeIcon.cs
.\build\MakeIcon.exe
```

## 首次上传

在 GitHub 创建一个空仓库，保留本地已有的 README 和许可证。以下命令适用于尚未配置远程地址且已有本地提交和版本标签的仓库。请替换地址中的占位内容。

```powershell
git remote add origin https://github.com/OWNER/REPO.git
git push -u origin main
git push origin v2.7.0
```

普通分支推送与拉取请求会触发 [Windows 构建](../.github/workflows/windows.yml)。推送形如 `v2.7.0` 的标签后，[发布工作流](../.github/workflows/release.yml)会在 Windows 环境重新构建并执行测试，再使用 [GitHub CLI](https://cli.github.com/manual/gh_release_create) 的 `--draft` 创建未发布的 Release。工作流使用仓库令牌，需要启用 Actions 并允许发布任务写入仓库内容。检查附件和说明后，在 GitHub Releases 页面手动发布。

如果不使用 Actions，可在对应标签上手工创建 Release，使用 `docs/releases/v2.7.0.md` 作为说明，并上传同一次构建产生的以下三个文件。避免混用本地与云端构建的校验文件。

| 文件 | 用途 |
| --- | --- |
| `dist/v2.7.0/Kick75Desk-2.7.0.exe` | 独立程序，内嵌 MIT 许可证 |
| `dist/v2.7.0/Kick75Desk-2.7.0-portable.zip` | 同一程序、中文指南、许可证及预设配色 |
| `dist/v2.7.0/SHA256SUMS.txt` | 以上两个下载文件的 SHA-256 校验值 |

每次打包按清单写入 ZIP，并对每个条目校验内容。此版本未签名，校验值用于核对文件内容。下载后在文件所在目录运行以下命令，与同一 Release 附带的 `SHA256SUMS.txt` 比较。

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\Kick75Desk-2.7.0.exe, .\Kick75Desk-2.7.0-portable.zip
```

## 后续版本

1. 修改 `src/Properties/AssemblyInfo.cs` 里的 `AppInfo.Version`，例如 `2.7.1`。新增对应的 `docs/releases/v2.7.1.md`，并更新 README 里的发布说明链接。
2. 执行 `.\build.ps1 -Package -ExpectedTag v2.7.1`。版本不符、测试失败或文件校验失败都会阻止打包。
3. 检查 `git status` 和 `git diff --cached`，只提交源码、资源、文档和工作流。不要提交设备快照、宏、抓包、个人测试记录、签名证书或生成的程序。
4. 提交并推送分支，再运行 `git tag -a v2.7.1 -m "Kick75 Desk 2.7.1"` 和 `git push origin v2.7.1`。
