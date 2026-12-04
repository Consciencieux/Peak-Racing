# 仓库结构

| 目录 | 用途 |
| --- | --- |
| `game/` | Godot 工程。入口是 `app/Main.tscn`，工程设置在 `project.godot`，桌面导出预设在 `export_presets.cfg` |
| `src/Racing.Core/` | 独立于 Godot 的驾驶输入、走线、赛道投影与比赛规则。根目录的 `Racing.slnx` 同时包含游戏和规则库 |
| `tests/Racing.RulesCheck/`、`game/tests/` | 独立运行的规则检查，以及需要加载 Godot 场景的回归检查 |
| `game/assets/`、`third_party/` | 车辆与赛道美术、音频、字体和第三方许可。各项来源见[资产署名](../game/assets/ATTRIBUTION.md) |
| `scripts/`、`.github/workflows/` | 引擎声生成、桌面安装包构建和发布工作流 |

## 源码位置

| 要修改的内容 | 入口 |
| --- | --- |
| 主菜单、比赛设置与结算 | [GameRoot.cs](../game/app/GameRoot.cs) |
| 改键界面、默认键位与死区 | [GameRoot.Controls.cs](../game/app/GameRoot.Controls.cs)、[InputBindings.cs](../game/input/InputBindings.cs) |
| 踏板映射、键盘转向累积与回正 | [PlayerDrivingInput.cs](../game/input/PlayerDrivingInput.cs)、[HumanSteer.cs](../src/Racing.Core/Driving/HumanSteer.cs) |
| 发车、暂停、复位与驾驶辅助 | [RaceSession.cs](../game/racing/RaceSession.cs) 管理赛程，[RaceSession.Driving.cs](../game/racing/RaceSession.Driving.cs) 处理车辆输入和复位 |
| 车型装配与调校 | [VehicleFactory.cs](../game/vehicles/VehicleFactory.cs) 实例化 [road_gt.tscn](../game/vehicles/cars/road_gt.tscn)，[VehicleHandle.cs](../game/vehicles/VehicleHandle.cs) 读写车辆状态与输入 |
| 传动、制动与轮胎接地 | [vehicle.gd](../game/addons/gevp/scripts/vehicle.gd)、[wheel.gd](../game/addons/gevp/scripts/wheel.gd) |
| 内置车手、走线与踏板控制 | [ComputerDriver.cs](../game/racing/ComputerDriver.cs)、[RacingLine.cs](../src/Racing.Core/AI/RacingLine.cs)、[SpeedController.cs](../src/Racing.Core/AI/SpeedController.cs) |
| 导入模型与检查格式 | [DriverModels.cs](../game/persistence/DriverModels.cs) 保存模型包，[DriverModel.cs](../game/racing/DriverModel.cs) 读取观测和设备定义 |
| 展示赛的观测与推理 | [PolicyDriver.cs](../game/racing/PolicyDriver.cs) 组装观测并生成输入，[DriverView.cs](../game/racing/DriverView.cs) 取帧，[OnnxActor.cs](../game/racing/OnnxActor.cs) 运行网络 |
| 可选赛道和赛制 | [CircuitDefinition.cs](../game/tracks/CircuitDefinition.cs)、[RaceOptions.cs](../game/racing/RaceOptions.cs) |
| 赛道路面、碰撞与沿程投影 | [RaceCircuit.cs](../game/tracks/RaceCircuit.cs) 装配 [Street 1](../game/tracks/street_1/) 和 [Pinabashi Park](../game/tracks/pinabashi/) 的场景与中心线，[LoopTrack.cs](../src/Racing.Core/Tracks/LoopTrack.cs) 计算投影 |
| 圈速、罚时与排名 | [RaceRules.cs](../src/Racing.Core/Racing/RaceRules.cs) |
| 仪表与圈速显示 | [RaceHud.cs](../game/racing/RaceHud.cs)、[RaceTime.cs](../game/racing/RaceTime.cs) |
| 镜头、灯光与车辆外观 | [ChaseCamera.cs](../game/racing/ChaseCamera.cs) 控制视角，[VehicleVisual.cs](../game/vehicles/VehicleVisual.cs) 更新车身，[TrackPresentation.tscn](../game/tracks/TrackPresentation.tscn) 设置日照和反射 |
| 引擎声播放与素材生成 | [EngineAudio.cs](../game/vehicles/EngineAudio.cs)、[生成脚本](../scripts/engine-audio/generate.py) |
| 本地成绩、设置与备份 | [ProfileStore.cs](../game/persistence/ProfileStore.cs) |
