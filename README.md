# Peak Racing

Peak Racing 是一款离线桌面赛车游戏。驾驶 Road GT 在 Street 1 或 Pinabashi Park 赛道挑战圈速，也可以和七名电脑车手比赛。赛前可选圈数。支持键盘和手柄。

## 运行游戏

准备 Godot 4.7.2 .NET 版和 .NET SDK 11.0.100，然后在仓库根目录构建。

```sh
dotnet build Racing.slnx
```

用 Godot 打开 `game/project.godot`，等资源导入完成后按 F5。[构建与导出](CONTRIBUTING.md)

## 文档

| 文档 | 内容 |
| --- | --- |
| [驾驶和比赛规则](docs/FEATURES.md) | 键位、驾驶辅助、圈速与车辆重置 |
| [游戏架构](docs/ARCHITECTURE.md) | 车辆物理、电脑车手、比赛规则与存档 |
| [仓库结构](docs/STRUCTURE.md) | 目录树和源码位置 |
| [开发约定](AGENTS.md) | 分支、依赖与项目内的开发约定 |
| [待办](TODO.md) | 尚未完成的工作 |
| [项目许可证](LICENSE) · [third_party](third_party/) | 许可证原文 |
