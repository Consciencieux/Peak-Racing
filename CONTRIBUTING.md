# 构建与导出

## Godot 和 .NET

场景用 Godot 4.7.2 .NET 版打开。用 VS Code 编辑 C# 时，打开仓库根目录和 `Racing.slnx`。游戏与规则库的目标框架都是 `net11.0`，仓库选择 SDK 11.0.100 或同一功能带的后续补丁。工程配置见 [global.json](global.json) 和 [Racing.Game.csproj](game/Racing.Game.csproj)。

在仓库根目录确认终端选中了哪个 SDK。

```sh
dotnet --list-sdks
dotnet --version
```

如果 VS Code 提示找不到 `dotnet`，在集成终端运行 `command -v dotnet`。通过 macOS 官方安装包装好后，可以直接运行 `/usr/local/share/dotnet/dotnet --info` 确认 SDK 路径。将该目录加入 VS Code 启动时的 PATH，再退出并重新打开编辑器。

## 构建与启动

在仓库根目录运行以下命令。首次构建会还原 NuGet 依赖。

```sh
dotnet build Racing.slnx
godot --headless --path game --editor --import --quit
godot --path game
```

这里的 `godot` 指 .NET 版编辑器的可执行文件。如果 macOS 上的应用名为 `Godot_mono.app`，可以用 `/Applications/Godot_mono.app/Contents/MacOS/Godot` 替换命令中的 `godot`。

## 测试

车辆、牵引力和转向执行器的回归在 Godot 里跑，成功时打印 `Vehicle regression checks passed` 并以 `0` 退出：

```sh
godot --headless --path game res://tests/VehicleRegression.tscn
```

起跑线、沿程、切弯和罚时规则不启动 Godot，成功时打印 `Race rule checks passed`：

```sh
dotnet run --project tests/Racing.RulesCheck
```

检查 AI 车手展示时，准备一个持续给油的测试模型包，将车手文件夹路径作为场景参数传入。场景会加载模型并发车，720 个物理帧后检查车辆是否移动超过 2 米。数值模型可加 `--headless`，视觉模型需要渲染追尾画面。

```sh
godot --path game res://tests/DriverShowcaseRegression.tscn -- "/path/to/driver-folder"
```

## 桌面导出

安装与编辑器版本匹配的 Mono 导出模板。以下命令在仓库根目录执行，导出的文件路径相对于 `game/`。

```sh
mkdir -p dist/windows dist/linux dist/macos
godot --headless --path game --editor --import
godot --headless --path game --export-release "Windows x64" "../dist/windows/Peak Racing.exe"
godot --headless --path game --export-release "Linux x64" ../dist/linux/PeakRacing.x86_64
sh scripts/export-macos.sh
```

Windows 和 Linux 的可执行文件、数据包与 .NET 运行组件一起放在平台目录内，整目录交给玩家。

macOS 包只支持 Apple Silicon（arm64）。[导出脚本](scripts/export-macos.sh) 默认生成 `dist/macos/PeakRacing.zip`，也可以用 `sh scripts/export-macos.sh dist/macos/PeakRacing.dmg` 生成磁盘映像。Godot 安装在其他位置时，用 `GODOT_BIN` 指定可执行文件。

## 发布安装包

在 [VERSION](VERSION) 写入版本号，在[更新日志](CHANGELOG.md) 添加同版本的小节，标题用 `## 0.1.0` 这样的格式。将这两个文件随发布提交合入 `main`，再推送对应的标签，例如 `v0.1.0`。

[发布工作流](.github/workflows/release.yml) 核对版本后构建 macOS arm64 的 `.dmg` 和 Windows x64 的 `.exe` 安装包，连同 SHA-256 校验文件上传到 GitHub Release 草稿。草稿说明取自对应版本的更新日志。也可以在 Actions 中手动构建试装包。

目前 macOS 使用临时签名，Windows 安装程序未签名。公开分发前，为 Mac 应用配置 Developer ID 签名和公证，并为 Windows 安装程序配置代码签名。[Apple 公证指南](https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution)
