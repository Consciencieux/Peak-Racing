# 开发约定

本文件只写会影响改动的约束和验证方式。模块职责看 [游戏架构](docs/ARCHITECTURE.md)，代码位置看 [仓库结构](docs/STRUCTURE.md)，玩家可见的功能见 [功能目录](docs/FEATURES.md)，环境版本和完整步骤见 [构建与导出](CONTRIBUTING.md)。

## 分支与授权

- 在 `dev` 分支开发。
- 改变玩法方向、执行破坏性操作、启用子代理前，先确认用户已授权。
- 用本机已有的 Godot .NET 编辑器和 .NET SDK。编辑器找不到 `dotnet` 时，先查进程 PATH、SDK 位置和 `global.json`。导出模板需与编辑器版本一致。

## 验证

改完代码跑对应的一条：

- `dotnet run --project tests/Racing.RulesCheck`：起跑线、沿程、切弯和罚时，不启动 Godot。
- `godot --headless --path game res://tests/VehicleRegression.tscn`：车辆、牵引力和转向执行器。

改动物理、轮胎或转向时两条都跑。命令以 [构建与导出](CONTRIBUTING.md) 为准，macOS 上 `godot` 可换成 `/Applications/Godot_mono.app/Contents/MacOS/Godot`。

## 车辆与驾驶

- 玩家和电脑车手共用同一套车辆物理、轮胎模型和转向执行器。不要给其中一方单独加抓地、限速或稳定逻辑，差异只能出现在输入怎么算出来。
- 车辆物理以 GEVP 脚本和 `road_gt.tscn` 的调校为准。抓地异常时先查轮子接触的路面分组和车轮参数，车型与装配分别见[车型](game/vehicles/cars/road_gt.tscn)和[车辆装配](game/vehicles/VehicleFactory.cs)。
- 采用 TORCS、Speed Dreams 等现成算法时，在代码里注明出处和本作怎么用它。不要自行发明走线或刹车模型。
- 默认键位参考已发行的赛车游戏。改键位时同步改 [功能目录](docs/FEATURES.md#默认操作) 和比赛内的键位提示。

## 素材与许可

引入模型、贴图、音效或调校时注明来源和许可，记入 [资产署名](game/assets/ATTRIBUTION.md)。GEVP 的改动保留其许可文件。

## 通用

- 原型阶段直接修内部实现和数据结构，不写旧接口或旧存档的迁移。
- 菜单和设置遵循 Apple HIG：按钮写动作，提示写当前状态或玩家要做的操作。界面文字不写实现细节。
- 同一项事实只在仓库的一处维护，其他文档链接过去。待办用复选框记尚未完成的工作。
