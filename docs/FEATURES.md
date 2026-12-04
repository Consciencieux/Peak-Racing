# 功能目录

本文件登记玩家可见的功能和玩家看到的结果，每条给出入口代码。判罚判据、容差和调校参数在[游戏架构](ARCHITECTURE.md)，构建与导出在[构建与导出](../CONTRIBUTING.md)。

## 比赛

| 功能 | 玩家看到的结果 | 入口 |
| --- | --- | --- |
| 赛道选择 | 可选 Street 1 或 Pinabashi Park | [CircuitDefinition.cs](../game/tracks/CircuitDefinition.cs) |
| 快速比赛 | 玩家和七名电脑车手同场，显示名次 | [RaceSession.cs](../game/racing/RaceSession.cs) |
| AI 车手展示 | 在比赛设置中选择「AI 车手展示」，导入训练导出的模型文件夹。模型接管玩家车辆参加八车比赛，镜头继续跟随这辆车，可以暂停；数值车手还可切换视角 | [比赛设置](../game/app/GameRoot.cs)、[车手模型](../game/racing/PolicyDriver.cs) |
| 计时赛 | 单独发车，不显示名次，只记录圈速 | [RaceSession.cs](../game/racing/RaceSession.cs) |
| 圈数 | 赛前可选；重赛沿用本场赛道、赛制和圈数 | [GameRoot.cs](../game/app/GameRoot.cs) |
| 发车 | 倒数结束后车辆起步，仪表提示「发车」 | [RaceSession.cs](../game/racing/RaceSession.cs)、[RaceHud.cs](../game/racing/RaceHud.cs) |
| 重置车辆 | 把车放回当前位置附近的路面并停稳，本圈不计成绩；附近没有空位时提示稍后再试 | [RaceSession.Driving.cs](../game/racing/RaceSession.Driving.cs)、[RaceRules.cs](../src/Racing.Core/Racing/RaceRules.cs) |

在「AI 车手展示」中，选包含 `model.json`、`observation.json` 和 `policy.onnx` 的导出文件夹。视觉车手观察玩家追尾视角的连续画面，数值车手使用赛道与车辆观测。游戏识别模型的键盘或手柄操作方式，使用训练时的自动挡和车辆辅助设置。展示成绩单独显示在本场结果中。

## 默认操作

| 动作 | 键盘 | 手柄（Xbox 布局） |
| --- | --- | --- |
| 油门 | W 或 ↑ | RT |
| 制动 / 自动挡倒车 | S 或 ↓ | LT |
| 转向 | A、D 或 ←、→ | 左摇杆左右 |
| 手刹 | 空格 | X |
| 降挡 / 升挡 | Q / E | LB / RB |
| 离合 | Shift | B |
| 切换视角 | C | Y |
| 重置车辆 | R | 按下左摇杆 |
| 暂停 | Esc | 菜单键 |

自动换挡时，刹车键同时负责刹车和倒车。前进中按住它会减速，停稳后继续按住就挂入倒挡后退。倒车时两个键对调，刹车键变成后退油门，油门键变成刹车；停稳后按住油门键，车辆回到前进挡。键位与踏板映射见[键位设置](../game/input/InputBindings.cs)和[踏板映射](../game/input/PlayerDrivingInput.cs)。

## 驾驶辅助

| 功能 | 玩家看到的结果 | 入口 |
| --- | --- | --- |
| 预设「标准」 | 开启全部辅助，接近弯道时自动收油并补制动 | [GameRoot.cs](../game/app/GameRoot.cs) |
| 预设「手动刹车」 | 其他辅助全开，关掉弯前自动刹车；需要减速时只提示，不替你踩 | [GameRoot.cs](../game/app/GameRoot.cs) |
| 自动换挡 | 关闭后由玩家自行升降挡，电脑车手同样参考车速和轮速换挡 | [vehicle.gd](../game/addons/gevp/scripts/vehicle.gd) |
| 防抱死、牵引力控制、稳定辅助 | 关闭后相应干预停止 | [vehicle.gd](../game/addons/gevp/scripts/vehicle.gd) |
| 转向辅助 | 车速越高，同样的输入打到的前轮角越小；关闭后可以打到车型的最大转角 | [road_gt.tscn](../game/vehicles/cars/road_gt.tscn) |
| 弯前自动刹车 | 有冲出路面的趋势时补充制动，并按需收油 | [RaceSession.Driving.cs](../game/racing/RaceSession.Driving.cs) |
| 刹车提示 | 辅助算出的刹车比玩家踩得重时，仪表显示「自动刹车」；关掉自动刹车后，同一个判断只显示「刹车」 | [RaceHud.cs](../game/racing/RaceHud.cs) |

选择任一预设会把开关恢复成该预设的组合。改动任一开关后，预设一栏显示「自定义」；它只表示当前组合不是预设，不能选中。[GameRoot.cs](../game/app/GameRoot.cs)

## 比赛界面

| 功能 | 玩家看到的结果 | 入口 |
| --- | --- | --- |
| 车速、挡位、转速 | 追尾、车头和保险杠视角显示在右下角；座舱视角由车内仪表显示 | [RaceHud.cs](../game/racing/RaceHud.cs)、[VehicleVisual.cs](../game/vehicles/VehicleVisual.cs) |
| 圈数 | 显示当前圈和总圈数，例如「第 1/3 圈」 | [RaceHud.cs](../game/racing/RaceHud.cs) |
| 名次 | 快速比赛显示，完赛后隐藏 | [RaceHud.cs](../game/racing/RaceHud.cs) |
| 圈速 | 本圈用时、最佳圈速，罚时单独一行 | [RaceHud.cs](../game/racing/RaceHud.cs) |
| 暂停 | 显示继续、退出比赛和赛中键位；切到其他窗口时自动暂停 | [RaceHud.cs](../game/racing/RaceHud.cs)、[RaceSession.cs](../game/racing/RaceSession.cs) |
| 提示 | 逆行、超出赛道、抄近路、撞墙、驶入维修通道、重置车辆、附近有车 | [RaceRules.cs](../src/Racing.Core/Racing/RaceRules.cs) |
| 结算 | 显示本场最佳有效圈速或名次、罚时，可重赛、返回比赛设置或主菜单 | [GameRoot.cs](../game/app/GameRoot.cs) |

## 视角与车辆呈现

追尾、座舱、车头、保险杠四种视角按切换键循环。刹车时画面略微拉近，转弯时略向弯外偏。座舱视角里方向盘随前轮转动，车内仪表显示车速、挡位和转速，中央后视镜显示车后路况。车尾示宽灯常亮，制动时变亮，倒车时点亮白色倒车灯。参赛车辆共用 Road GT，快速比赛用不同车漆区分。镜头与车辆呈现见[ChaseCamera.cs](../game/racing/ChaseCamera.cs)和[VehicleVisual.cs](../game/vehicles/VehicleVisual.cs)。

## 成绩与存档

| 功能 | 玩家看到的结果 | 入口 |
| --- | --- | --- |
| 最佳圈速 | 按赛道和赛制分别记录，赛前和结算页显示 | [ProfileStore.cs](../game/persistence/ProfileStore.cs) |
| 存档 | 设置和成绩保存在本机，读取失败时主菜单提示并提供清除存档 | [ProfileStore.cs](../game/persistence/ProfileStore.cs) |
| 保存失败 | 主菜单说明本次设置和成绩没有保存 | [ProfileStore.cs](../game/persistence/ProfileStore.cs) |
| 恢复备份 | 主存档读不出时使用备份，并说明已恢复 | [ProfileStore.cs](../game/persistence/ProfileStore.cs) |
| 引擎声 | 每辆车都有独立的引擎声。加速、收油和换挡时，音色随转速和油门变化 | [EngineAudio.cs](../game/vehicles/EngineAudio.cs) |
| 显示器与音量 | 设置页提供全屏和音量 | [GameRoot.cs](../game/app/GameRoot.cs) |
| 键位 | 设置页可改键盘和手柄键位、调手柄死区、恢复默认 | [GameRoot.cs](../game/app/GameRoot.Controls.cs)、[InputBindings.cs](../game/input/InputBindings.cs) |
