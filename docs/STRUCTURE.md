# 仓库结构

```text
Peak-Racing/
├── .github/workflows/           GitHub Release 安装包构建
├── game/                        Godot 工程
│   ├── project.godot            主场景、渲染与物理设置
│   ├── Racing.Game.csproj       游戏脚本项目，引用 Racing.Core
│   ├── export_presets.cfg       桌面导出预设
│   ├── app/                     Main.tscn、主菜单、设置与结算
│   ├── input/                   键盘与手柄映射
│   ├── racing/                  发车、电脑车手、视角与仪表
│   ├── tracks/                  赛道路面碰撞与环境呈现
│   │   ├── street_1/            Street 1 场景与中心线
│   │   └── pinabashi/           Pinabashi Park 场景与中心线
│   ├── vehicles/                车辆装配、驾驶输入与状态读取
│   │   └── cars/                正式车型场景与调校
│   ├── assets/                  车辆与赛道美术；署名见 ATTRIBUTION.md
│   ├── tests/                   无界面车辆回归场景
│   ├── addons/gevp/scripts/     车身和车轮物理
│   └── persistence/             本地设置、成绩与备份
├── src/Racing.Core/             可独立于 Godot 运行的 C# 规则库
│   ├── AI/                      走线曲率与弯前制动
│   ├── Driving/                 驾驶指令和车辆状态
│   ├── Racing/                  圈速、名次与罚时
│   └── Tracks/                  闭合中心线、距离与投影
├── tests/Racing.RulesCheck/     起跑线、沿程和切弯规则检查
├── third_party/speed-dreams/    Speed Dreams 许可证原文
├── docs/                        功能目录、游戏架构与仓库结构
├── scripts/                    安装包构建与引擎声素材生成
├── Racing.slnx                  C# 解决方案
├── global.json                  .NET SDK 选择
├── README.md                    项目入口
├── AGENTS.md                    开发约定
├── CHANGELOG.md                 各版本更新日志
├── VERSION                      发布版本号
├── CONTRIBUTING.md              构建和桌面导出
├── TODO.md                      开发待办
└── LICENSE                      项目许可证
```

## 源码位置

| 要修改的内容 | 入口 |
| --- | --- |
| 主菜单、驾驶设置、结果页 | [GameRoot.cs](../game/app/GameRoot.cs) |
| 默认键位、手柄轴和死区 | [InputBindings.cs](../game/input/InputBindings.cs) |
| 玩家键盘和手柄输入 | [PlayerDrivingInput.cs](../game/input/PlayerDrivingInput.cs) · [HumanSteer.cs](../src/Racing.Core/Driving/HumanSteer.cs) |
| 转向辅助曲线、前轮执行器和换挡 | [road_gt.tscn](../game/vehicles/cars/road_gt.tscn) · [vehicle.gd](../game/addons/gevp/scripts/vehicle.gd) |
| 可选赛道、赛制与圈数 | [CircuitDefinition.cs](../game/tracks/CircuitDefinition.cs) · [RaceOptions.cs](../game/racing/RaceOptions.cs) |
| 发车位、暂停与镜头 | [RaceSession.cs](../game/racing/RaceSession.cs) · [ChaseCamera.cs](../game/racing/ChaseCamera.cs) |
| 电脑车手、重置位置 | [ComputerDriver.cs](../game/racing/ComputerDriver.cs) · [RaceSession.Driving.cs](../game/racing/RaceSession.Driving.cs) |
| 导出的车手模型、导入 | [PolicyDriver.cs](../game/racing/PolicyDriver.cs) · [DriverModels.cs](../game/persistence/DriverModels.cs) |
| 弯前自动刹车与踏板控制 | [RaceSession.Driving.cs](../game/racing/RaceSession.Driving.cs) · [SpeedController.cs](../src/Racing.Core/AI/SpeedController.cs) |
| 每条走线的弯速与制动距离 | [RacingLine.cs](../src/Racing.Core/AI/RacingLine.cs) |
| 比赛仪表与圈速格式 | [RaceHud.cs](../game/racing/RaceHud.cs) · [RaceTime.cs](../game/racing/RaceTime.cs) |
| 赛道场景、路线与碰撞 | [Street 1](../game/tracks/street_1/) · [Pinabashi Park](../game/tracks/pinabashi/) · [RaceCircuit.cs](../game/tracks/RaceCircuit.cs) |
| 天空、日照与反射 | [TrackPresentation.tscn](../game/tracks/TrackPresentation.tscn) |
| 车辆装配与驾驶输入接口 | [VehicleFactory.cs](../game/vehicles/VehicleFactory.cs) · [VehicleHandle.cs](../game/vehicles/VehicleHandle.cs) |
| 引擎声播放与素材生成 | [EngineAudio.cs](../game/vehicles/EngineAudio.cs) · [生成脚本](../scripts/engine-audio/generate.py) |
| 车漆、制动灯与相机锚点 | [VehicleVisual.cs](../game/vehicles/VehicleVisual.cs) |
| 当前使用的车型与调校 | [road_gt.tscn](../game/vehicles/cars/road_gt.tscn) · [物理脚本](../game/addons/gevp/scripts/) |
| 入库资产署名 | [ATTRIBUTION.md](../game/assets/ATTRIBUTION.md) |
| 车辆回归场景 | [VehicleRegression.tscn](../game/tests/VehicleRegression.tscn) |
| 起跑线、沿程和切弯规则 | [Racing.RulesCheck](../tests/Racing.RulesCheck/) |
| 赛道投影、弯速规划、计时与排名 | [Racing.Core](../src/Racing.Core/) |
| 本地成绩和设置的读写 | [ProfileStore.cs](../game/persistence/ProfileStore.cs) |
| 启动场景、物理频率与导出平台 | [project.godot](../game/project.godot) · [export_presets.cfg](../game/export_presets.cfg) |
