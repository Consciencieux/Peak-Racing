# Peak Racing

Peak Racing 是一款离线桌面赛车游戏。驾驶 Road GT 在 Street 1 或 Pinabashi Park 挑战圈速，也可以和七名电脑车手比赛。支持键盘和手柄。

比赛前可以调整驾驶辅助、键位和手柄死区。赛制、默认操作和计时规则见[功能目录](docs/FEATURES.md)。

## AI 车手展示

你可以让自己训练的车手参加比赛。已有模型包时，按[游戏内导入步骤](docs/FEATURES.md#ai-车手展示)开始展示。训练和导出模型使用独立的 [tiny-racing-policies](https://github.com/Consciencieux/tiny-racing-policies) 仓库。

## 从源码运行

用 Godot .NET 编辑器打开 `game/project.godot`，等资源导入完成后按 F5。所需版本和命令行启动方式见[构建与导出](CONTRIBUTING.md)。修改项目前请读[开发约定](AGENTS.md)。

各版本的变化见[更新日志](CHANGELOG.md)。仓库提供[项目许可证](LICENSE)和[第三方素材署名与许可](game/assets/ATTRIBUTION.md)。
