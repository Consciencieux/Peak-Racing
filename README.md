# Peak Racing

Peak Racing 是一款离线桌面赛车游戏，目前有一辆车和一条赛道。计时赛单车跑三圈，快速比赛与七名电脑车手同场竞速。支持键盘和手柄。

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
| [项目许可证](LICENSE) · [第三方许可](THIRD_PARTY_NOTICES.md) | 游戏、车辆和素材的来源与许可 |
