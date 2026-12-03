# 游戏架构

## 比赛状态与存档

Godot 启动 `Main.tscn` 后，`GameRoot` 读档并打开主菜单。进入比赛后，`RaceSession` 管理发车、暂停和结束，`RaceHud` 显示比赛状态。每当玩家跑出更快的有效圈，`GameRoot` 当场更新该模式的纪录。完赛时再显示名次和本场最快圈速。`ProfileStore` 写完临时文件后再替换主存档，备份保留上一次可读的存档。[主菜单与结算](../game/app/GameRoot.cs) · [比赛流程](../game/racing/RaceSession.cs) · [存档读写](../game/persistence/ProfileStore.cs)

## 驾驶输入与车辆物理

键盘、手柄和电脑车手都产生同一种 `DriverCommand`，包含转向、油门、制动、手刹、离合和换挡。`VehicleHandle` 将输入交给车身脚本，并读取车速、挡位、转速和转向反馈。所有参赛车都由 `VehicleFactory` 实例化同一正式车型场景 `road_gt.tscn`；`VehicleVisual` 负责车漆复制、制动灯和相机锚点。[驾驶指令](../src/Racing.Core/Driving/DriverCommand.cs) · [车辆入口](../game/vehicles/VehicleFactory.cs) · [正式车型](../game/vehicles/cars/road_gt.tscn)

Jolt 以 120 Hz 更新刚体。轮胎、悬挂和传动使用 Godot Easy Vehicle Physics，车型场景保存整车调校。四驱以 35% 前轴扭矩为基准。传动在比较两轴轮速前，先把轮速换算到同一胎半径，并保留前进和倒车的方向。手动和自动换挡共用换向检查，轮胎纵向力和 ABS 都按实际行驶方向判断。脚刹的前轴占 60%。牵引力控制在油门请求产生推进扭矩时读取接地驱动轮的滑移，以参考速度下限减轻起步时对微小轮速差的放大，最多削减 70% 推进扭矩。收油或挂空挡后，扭矩比例逐步恢复。[物理设置](../game/project.godot) · [车辆脚本](../game/addons/gevp/scripts/vehicle.gd) · [车轮模型](../game/addons/gevp/scripts/wheel.gd) · [Simscape 滑移参考速度](https://www.mathworks.com/help/sdl/ref/tireroadinteractionmagicformula.html)

稳定辅助以车体自身的竖直轴测量和修正横摆。接地轮的载荷和路面摩擦决定横向加速度上限。这个上限除以前进速度，得到目标横摆的最大值。侧偏超过 4° 且横摆超过目标至少 0.15 rad/s 时，最多以 1.5 rad/s² 抑制过度旋转。[稳定辅助](../game/addons/gevp/scripts/vehicle.gd) · [带附着上限的横摆参考](https://doi.org/10.3390/app10238741)

车轮通过射线区分柏油、路肩和草地，各路面用不同的轮胎刚度与摩擦参数。四驱的前差速器保持开放，弯中内外前轮可以用不同转速。电脑车手以轮胎模型估算各路面的弯速能力。Road GT 的柏油估值为 10.65 m/s²。[车型调校](../game/vehicles/cars/road_gt.tscn)

玩家转向沿用 GEVP 的 simcade 转向逻辑。车速影响打方向的速度，前轮侧偏超过阈值时回收转角。出现侧滑时，输入留出的余量用于反打辅助。玩家与电脑车手共用每秒 180 度的车轮转向执行器。[转向映射](../src/Racing.Core/Driving/SteeringController.cs) · [GEVP 转向源码](https://github.com/DAShoe1/Godot-Easy-Vehicle-Physics/blob/c392257f54f6ca537dc10bc5badad0c060f18982/addons/gevp/scripts/vehicle.gd)

## 电脑车手

电脑车手按 Speed Dreams 的 Simplix 适配测试环道。赛道提供中、左、右三条走线，每条线按自己的曲率算弯速，并把弯前制动距离沿走线向前一段段推算。制动模型用 GEVP 的轮胎抓地、制动扭矩和空气阻力估算。弯中转向已经用掉的横向抓地，从可用制动能力中扣除。[走线和速度](../src/Racing.Core/AI/RacingLine.cs) · [车辆能力](../game/addons/gevp/scripts/vehicle.gd)

电脑车手预估两车会相遇的时段，并在选线和变线途中检查那段时间的横向间距。跟车则按前车的速度和间距制动。绕过停驶车辆时先选有空位的一侧，低速时用后轴到前方目标点的圆弧计算转向。车手按 Simplix 的位移判据判断车辆是否受阻，确认后方有空位就挂倒挡退出，再刹停、挂前进挡并回到走线。[电脑车手](../game/racing/ComputerDriver.cs) · [Simplix 的相遇与碰撞判断](https://github.com/argos-research/speed-dreams/blob/e98535c568ca4d7079327a21129f9edf89e4207f/src/drivers/simplix/src/unitopponent.cpp#L377-L437) · [Simplix 的脱困动作](https://github.com/argos-research/speed-dreams/blob/e98535c568ca4d7079327a21129f9edf89e4207f/src/drivers/simplix/src/unitdriver.cpp#L4360) · [Pure Pursuit](https://publications.ri.cmu.edu/implementation-of-the-pure-pursuit-path-tracking-algorithm)

## 赛道与计时

`CircuitFactory` 沿闭合中心线生成柏油和碎石路肩的网格与碰撞，贴图在一圈内重复整数次，起终点两侧的纹理接在一起。发车门立柱和弯外护栏位于有效赛道之外，两者都可碰撞。`TrackPresentation` 提供天空、日照、反射和远山。[赛道](../game/tracks/CircuitFactory.cs) · [赛道呈现](../game/tracks/TrackPresentation.tscn)

`RaceRules` 按检查线划分赛道区段，在相邻两帧的车身位置之间插值计算穿线时刻。实时名次按完成圈数和当前有效区段内的投影距离排列，赛事区段包含柏油外侧的缓冲区。错过检查线时，进度停在最后一次有效位置，仪表和赛道标出要补过的检查点。圈速资格由接地轮的路面决定，有接地轮且全在柏油之外时取消当圈资格。完赛名次按冲线时刻锁定。玩家主动重置时在已通过的检查线和下一条检查线之间找空位，落位后重新采样。追尾镜头由 `ChaseCamera` 根据车型锚点和平面运动方向更新。[计时与排名](../src/Racing.Core/Racing/RaceRules.cs) · [重置位置](../game/racing/RaceSession.Driving.cs) · [镜头](../game/racing/ChaseCamera.cs) · [SuperTuxKart 比赛规则](https://github.com/supertuxkart/stk-code/blob/b2a9f223326422aa2dd4eea28319b0c5115fde03/src/modes/linear_world.cpp#L269-L297) · [SuperTuxKart 区段追踪](https://github.com/supertuxkart/stk-code/blob/b2a9f223326422aa2dd4eea28319b0c5115fde03/src/tracks/track_sector.cpp#L87-L137)

[源码导航](STRUCTURE.md) · [返回项目首页](../README.md)
