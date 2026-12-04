# Peak Racing

Peak Racing 是一款离线桌面赛车游戏。驾驶 Road GT 在 Street 1 或 Pinabashi Park 挑战圈速，也可以和七名电脑车手比赛。支持键盘和手柄。

## AI车手训练

可以用 [tiny-racing-policies](https://github.com/Consciencieux/tiny-racing-policies)训练 AI 驾驶车手。在比赛设置里选「AI 车手展示」，导入该文件夹。游戏按模型里记录的键盘或手柄方式，把转向和踏板送进玩家原来的驾驶输入。展示时的操作和成绩见[功能目录](docs/FEATURES.md#比赛)。

## 运行

用 Godot .NET 版编辑器打开 `game/project.godot`，等资源导入完成后按 F5。安装版本、构建、测试和导出步骤见[构建与导出](CONTRIBUTING.md)。

## 文档

| 文档 | 内容 |
| --- | --- |
| [功能目录](docs/FEATURES.md) | 玩家可见的功能和行为结果 |
| [游戏架构](docs/ARCHITECTURE.md) | 模块职责、数据流、算法出处和调校参数 |
| [仓库结构](docs/STRUCTURE.md) | 目录树和源码位置 |
| [构建与导出](CONTRIBUTING.md) | 环境版本、构建、测试、导出和资产规范 |
| [更新日志](CHANGELOG.md) | 各版本的主要变化 |
| [开发约定](AGENTS.md) | 分支、工具和文档归属 |
| [待办](TODO.md) | 尚未完成的工作 |
| [项目许可证](LICENSE) · [third_party](third_party/) | 许可证原文 |
