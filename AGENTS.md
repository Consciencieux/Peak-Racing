# 开发约定

开始修改前，阅读 [架构](docs/ARCHITECTURE.md)、[仓库结构](docs/STRUCTURE.md) 和 [功能目录](docs/FEATURES.md)，确认模块职责、代码位置和现有行为。构建与验证方法见 [CONTRIBUTING.md](CONTRIBUTING.md)。同一项事实应有一个主要维护位置，其他文档按需链接。

## 分支与工具

- 在 `dev` 分支开发。日常实现由开发者决定。改变玩法方向、执行破坏性操作或启用子代理前，先确认用户是否已经授权。
- 使用本机已有的 Godot .NET 编辑器和 .NET SDK。编辑器找不到 `dotnet` 时，先查进程的 PATH、SDK 的位置和 `global.json`。导出模板随 Godot 版本匹配。[构建与导出](CONTRIBUTING.md)

## 驾驶与赛事

- 默认键位参考已发行赛车游戏的操作手册。修改默认键位时同步更新比赛提示和驾驶说明。[默认操作](docs/FEATURES.md#默认操作)
- 车辆物理以 GEVP 脚本和正式车型调校为基准。抓地力异常时先检查轮子接触的路面和车轮参数。引入调校或素材时注明来源与许可。[正式车型](game/vehicles/cars/road_gt.tscn) · [车辆装配](game/vehicles/VehicleFactory.cs) · [资产署名](game/assets/ATTRIBUTION.md) · [GEVP 许可](game/addons/gevp/LICENSE)
- 玩家与电脑车手共用车辆物理。采用赛车 AI 算法时记录所参考的实现和本作如何使用它。圈速和排名由统一的检查点规则计算。[游戏架构](docs/ARCHITECTURE.md)
- 原型阶段直接修正有问题的实现和内部数据结构。旧接口和旧存档格式无需迁移。
- 菜单和设置遵循 Apple HIG。按钮写动作，提示写当前状态或玩家需要采取的操作。实现细节写在开发文档中。

## 文档维护

- 键位与玩法变化写入[驾驶和比赛规则](docs/FEATURES.md)，模块职责和数据流写入[游戏架构](docs/ARCHITECTURE.md)。移动主要目录或源码时更新[仓库结构](docs/STRUCTURE.md)。
- [待办](TODO.md)用复选框逐条记录，可独立完成的工作分开写。任务名写清要交付的结果，末尾链接相关代码或文档。
- 其他仓库只供参考文档结构。目录树、正文和示例取自 Peak Racing。标题以本节内容命名，逐处阅读后再动笔修订。
