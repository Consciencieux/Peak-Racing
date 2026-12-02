# 游戏架构

## 比赛状态与存档

Godot 启动 `Main.tscn` 后，`GameRoot` 读档并打开主菜单。进入比赛后，`RaceSession` 管理发车、暂停和结束，`RaceHud` 显示比赛状态。玩家完赛时，`GameRoot` 接收名次和最快有效圈速，更新对应模式的纪录。`ProfileStore` 写完临时文件后再替换主存档，备份保留上一次可读的存档。[主菜单与结算](../game/app/GameRoot.cs) · [比赛流程](../game/racing/RaceSession.cs) · [存档读写](../game/persistence/ProfileStore.cs)

## 驾驶输入与车辆物理

键盘、手柄和电脑车手都产生同一种 `DriverCommand`，包含转向、油门、制动、手刹、离合和换挡。`VehicleHandle` 将输入交给车身脚本，并读取车速、挡位和转速。所有参赛车都由 `VehicleFactory` 实例化同一个 simcade 场景。[驾驶指令](../src/Racing.Core/Driving/DriverCommand.cs) · [车辆入口](../game/vehicles/VehicleFactory.cs)

Jolt 每秒更新 120 次刚体。轮胎、悬挂、传动和驾驶辅助以 Godot Easy Vehicle Physics 的 simcade 预设为基础。车辆平时由后轮驱动，加速打滑时沿用 arcade 预设的可变扭矩分配，逐步把部分驱动力分给前轮。车轮用射线识别接触面，分别读取 `Road`（柏油）、`Dirt`（路肩）和 `Grass`（草地）的摩擦参数。[物理设置](../game/project.godot) · [车辆预设](../game/addons/gevp/scenes/simcade_car.tscn) · [GEVP 上游预设](https://github.com/DAShoe1/Godot-Easy-Vehicle-Physics/tree/c392257f54f6ca537dc10bc5badad0c060f18982/addons/gevp/scenes) · [车轮模型](../game/addons/gevp/scripts/wheel.gd)

## 电脑车手

电脑车手按 Speed Dreams 的 Simplix 适配测试环道。赛道提供中、左、右三条走线，每条线按自己的曲率算弯速，并把弯前制动距离沿走线向前一段段推算。制动模型用 GEVP 的轮胎抓地、制动扭矩和空气阻力估算。弯中转向已经用掉的横向抓地，从可用制动能力中扣除。[走线和速度](../src/Racing.Core/AI/RacingLine.cs) · [车辆能力](../game/addons/gevp/scripts/vehicle.gd)

前方车流限制目标速度，车手根据附近车辆的位置和速度判断哪条线路有空间。变线时，转向和弯速同时在两条线之间过渡。转向根据前方走线、横向偏差和车身横摆计算。电脑车手以车轮转角为目标，仍受车型的转向速率和最大转角约束。玩家使用 GEVP 的侧滑和反打辅助。[电脑车手](../game/racing/ComputerDriver.cs) · [Simplix 上游源码](https://github.com/argos-research/speed-dreams/tree/e98535c568ca4d7079327a21129f9edf89e4207f/src/drivers/simplix/src)

## 赛道与计时

`CircuitFactory` 以闭合中心线生成路面和碰撞网格。`RaceRules` 沿同一条中心线布置检查点，并用相邻两帧的车身位置插值计算穿线时刻。比赛中的名次取决于已完成圈数和当前赛段的合法进度，完赛名次按冲线时刻确定。车辆重置时在已通过的检查点和下一检查点之间找空位，落位后重新采样车身位置。[赛道](../game/tracks/CircuitFactory.cs) · [计时](../src/Racing.Core/Racing/RaceRules.cs) · [重置位置](../game/racing/RaceSession.Driving.cs) · [SuperTuxKart 比赛规则](https://github.com/supertuxkart/stk-code/blob/master/src/modes/linear_world.cpp)

[源码导航](STRUCTURE.md) · [返回项目首页](../README.md)
