# 游戏架构

## 比赛状态与存档

Godot 启动 `Main.tscn` 后，`GameRoot` 读档并打开主菜单。赛前选定的赛道、赛制和圈数随 `RaceOptions` 交给 `RaceSession`，供发车、仪表、计时和重赛使用。完赛时显示最快有效圈速，快速比赛另有名次。`ProfileStore` 按赛道和赛制保存纪录，写完临时文件后再替换主存档。[主菜单与结算](../game/app/GameRoot.cs) · [比赛流程](../game/racing/RaceSession.cs) · [存档读写](../game/persistence/ProfileStore.cs)

## 驾驶输入与车辆物理

键盘、手柄和电脑车手都产生同一种 `DriverCommand`，包含转向、油门、制动、手刹、离合和换挡。`VehicleHandle` 将输入交给车身脚本，并读取车速、挡位、转速和转向反馈。所有参赛车都由 `VehicleFactory` 实例化 `road_gt.tscn`。`VehicleVisual` 按车复制漆面，读取制动和挡位以更新车灯，按前轮转角带动方向盘。`ChaseCamera` 进入座舱时开启一台低分辨率后视相机，只在座舱视角更新镜像。[驾驶指令](../src/Racing.Core/Driving/DriverCommand.cs) · [车型](../game/vehicles/cars/road_gt.tscn) · [镜头](../game/racing/ChaseCamera.cs)

Jolt 以 120 Hz 更新刚体。轮胎、悬挂和传动使用 Godot Easy Vehicle Physics，车型场景保存整车调校。四驱以 35% 前轴扭矩为基准。传动在比较两轴轮速前，先把轮速换算到同一胎半径，并保留前进和倒车的方向。手动和自动换挡共用换向检查，轮胎纵向力和 ABS 都按实际行驶方向判断。脚刹的前轴占 60%。牵引力控制在油门请求产生推进扭矩时读取接地驱动轮的滑移，以参考速度下限减轻起步时对微小轮速差的放大，最多削减 70% 推进扭矩。收油或挂空挡后，扭矩比例逐步恢复。[物理设置](../game/project.godot) · [车辆脚本](../game/addons/gevp/scripts/vehicle.gd) · [车轮模型](../game/addons/gevp/scripts/wheel.gd) · [Simscape 滑移参考速度](https://www.mathworks.com/help/sdl/ref/tireroadinteractionmagicformula.html)

稳定辅助以车体自身的竖直轴测量和修正横摆。接地轮的载荷和路面摩擦决定横向加速度上限。这个上限除以前进速度，得到目标横摆的最大值。侧偏超过 4° 且横摆超过目标至少 0.15 rad/s 时，最多以 1.5 rad/s² 抑制过度旋转。[稳定辅助](../game/addons/gevp/scripts/vehicle.gd) · [带附着上限的横摆参考](https://doi.org/10.3390/app10238741)

车轮通过射线区分柏油、路肩和草地，各路面用不同的轮胎刚度与摩擦参数。四驱的前差速器保持开放，弯中内外前轮可以用不同转速。电脑车手以轮胎模型估算各路面的弯速能力。Road GT 的柏油估值为 10.65 m/s²。[车型调校](../game/vehicles/cars/road_gt.tscn)

玩家转向沿用 GEVP 的 simcade 转向逻辑。车速影响打方向的速度，前轮侧偏超过阈值时回收转角。出现侧滑时，输入留出的余量用于反打辅助。玩家与电脑车手共用每秒 180 度的车轮转向执行器。[转向映射](../src/Racing.Core/Driving/SteeringController.cs) · [GEVP 转向源码](https://github.com/DAShoe1/Godot-Easy-Vehicle-Physics/blob/c392257f54f6ca537dc10bc5badad0c060f18982/addons/gevp/scripts/vehicle.gd)

## 电脑车手

电脑车手沿用 Speed Dreams 的 Simplix 走线思路。赛道提供中、左、右三条走线，每条线按自己的曲率算弯速，并把弯前制动距离沿走线向前一段段推算。制动模型用 GEVP 的轮胎抓地、制动扭矩和空气阻力估算。弯中转向已经用掉的横向抓地，从可用制动能力中扣除。[走线和速度](../src/Racing.Core/AI/RacingLine.cs) · [车辆能力](../game/addons/gevp/scripts/vehicle.gd)

电脑车手预估两车会相遇的时段，并在选线和变线途中检查那段时间的横向间距。跟车则按前车的速度和间距制动。绕过停驶车辆时先选有空位的一侧，低速时用后轴到前方目标点的圆弧计算转向。车手按 Simplix 的位移判据判断车辆是否受阻，确认后方有空位就挂倒挡退出，再刹停、挂前进挡并回到走线。[电脑车手](../game/racing/ComputerDriver.cs) · [Simplix 的相遇与碰撞判断](https://github.com/argos-research/speed-dreams/blob/e98535c568ca4d7079327a21129f9edf89e4207f/src/drivers/simplix/src/unitopponent.cpp#L377-L437) · [Simplix 的脱困动作](https://github.com/argos-research/speed-dreams/blob/e98535c568ca4d7079327a21129f9edf89e4207f/src/drivers/simplix/src/unitdriver.cpp#L4360) · [Pure Pursuit](https://publications.ri.cmu.edu/implementation-of-the-pure-pursuit-path-tracking-algorithm)

## 赛道与计时

`CircuitDefinition` 列出可选赛道，每个场景用 `RaceCircuit` 装配原尺寸网格、闭合中心线和碰撞。主路和路缘标为 `LegalSurface`，维修通道标为 `PitLane`，缓冲区、草地和砂石不算主路。名字里带草地或路缘、但前缀不是路面类型的网格也同样加碰撞。发车位、重置位置和电脑车手的走线共用闭合中心线。[赛道目录](../game/tracks/CircuitDefinition.cs) · [赛道装配](../game/tracks/RaceCircuit.cs)

计圈沿用 TORCS `ReManage` 的正反向规则。第一次正向通过起跑线开始计时，记下沿程位置。同一次过线已经计过时，倒车或复位后的再次通过不加圈。排名按连续沿程更新，线外开过起点也会更新。复位时重新取样，重置动作本身不参与过线判定。[计时与排名](../src/Racing.Core/Racing/RaceRules.cs) · [复位位置](../game/racing/RaceSession.Driving.cs)

四轮持续离开主路和路缘 0.3 秒时取消有效圈速。车轮离地后，车身超过路面半宽加 2 米也算出界。切弯沿用 TORCS `ReRaceRules` 的内侧判据，车轮超出主路和路缘，且车身中心超过内侧边线 0.7 倍车宽时，立即取消本圈成绩。圈速入账前先结算这一帧的判罚。[圈速规则](../src/Racing.Core/Racing/RaceRules.cs) · [TORCS 过线与切弯](https://torcs.sourceforge.net/api/raceengine_8cpp_source.html)

快速比赛在车辆返回赛道时结算本次抄近的收益。实际路线必须短于赛道内最短弧长，再用这段路的最高车速估算参考用时。实际节省的时间超过一个物理帧才累计罚时。完赛以冲线用时加罚时排序，玩家等到名次确定后进入结果页。[罚时与名次](../src/Racing.Core/Racing/RaceRules.cs) · [比赛流程](../game/racing/RaceSession.cs)

追尾镜头由 `ChaseCamera` 根据车型锚点和平面运动方向更新。[镜头](../game/racing/ChaseCamera.cs)

[源码导航](STRUCTURE.md) · [返回项目首页](../README.md)
