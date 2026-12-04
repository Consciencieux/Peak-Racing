# 游戏架构

本文件记录模块职责、数据流、算法出处和调校参数。玩家可见的功能见[功能目录](FEATURES.md)。

## 比赛状态与存档

Godot 启动 `Main.tscn` 后，`GameRoot` 读档并打开主菜单。赛前选定的赛道、赛制和圈数随 `RaceOptions` 交给 `RaceSession`，供发车、仪表、计时和重赛使用。倒数三秒结束时开放驾驶输入，倒数期间只更新观测位置。`ProfileStore` 按赛道和赛制保存纪录，写完临时文件后再替换主存档。见[主菜单与结算](../game/app/GameRoot.cs)、[比赛流程](../game/racing/RaceSession.cs)和[存档读写](../game/persistence/ProfileStore.cs)。

## 驾驶输入与车辆物理

键盘、手柄和电脑车手都通过 `DriverCommand` 请求转向、油门、制动、手刹、离合、换挡和换向。玩家的踏板曲线和自动挡倒车键在输入端转换：自动换挡且位于倒挡时，油门和制动踏板互换，只有车辆接近停稳时按住制动才会换向。`VehicleHandle` 将转换后的指令交给车身脚本。所有参赛车都由 `VehicleFactory` 实例化 `road_gt.tscn`，按本场比赛设置启用自动换挡、ABS、牵引力控制和稳定辅助。`VehicleVisual` 按车复制漆面，读取制动和挡位以更新车灯，按前轮转角带动方向盘。`ChaseCamera` 进入座舱时开启一台低分辨率后视相机，只在座舱视角更新镜像。见[驾驶指令](../src/Racing.Core/Driving/DriverCommand.cs)、[玩家输入](../game/input/PlayerDrivingInput.cs)、[车型](../game/vehicles/cars/road_gt.tscn)和[镜头](../game/racing/ChaseCamera.cs)。

Jolt 以 120 Hz 更新刚体。轮胎、悬挂和传动使用 Godot Easy Vehicle Physics，车型场景保存整车调校。四驱以 35% 前轴扭矩为基准。传动在比较两轴轮速前，先把轮速换算到同一胎半径，并保留前进和倒车的方向。手动和自动换挡共用换向检查，轮胎纵向力和 ABS 都按实际行驶方向判断。脚刹的前轴占 60%。牵引力控制只在油门请求产生推进扭矩时读取接地驱动轮的滑移。起步时车速接近零，轮速差除以参考速度会把滑移放大，所以参考速度设了下限。牵引力最多削减 70% 推进扭矩，收油或挂空挡后逐步恢复。见[物理设置](../game/project.godot)、[车辆脚本](../game/addons/gevp/scripts/vehicle.gd)和[车轮模型](../game/addons/gevp/scripts/wheel.gd)，滑移参考速度的算法见 [Simscape 滑移参考速度](https://www.mathworks.com/help/sdl/ref/tireroadinteractionmagicformula.html)。

稳定辅助读取车身绕竖直轴的旋转速度，也就是横摆角速度。接地轮的载荷和路面摩擦决定横向加速度上限，这个上限除以前进速度就是抓地力允许的最大横摆角速度。侧偏超过 4°，且实际横摆比目标多出至少 0.15 rad/s 时，最多以 1.5 rad/s² 反向抑制。实现见[稳定辅助](../game/addons/gevp/scripts/vehicle.gd)，横摆上限的推导参见[带附着上限的横摆参考](https://doi.org/10.3390/app10238741)。

车轮通过射线区分柏油、路肩和草地，各路面用不同的轮胎刚度与摩擦参数。四驱的前差速器保持开放，弯中内外前轮可以用不同转速。电脑车手以轮胎模型估算各路面的弯速能力。Road GT 的柏油横向加速度由轮胎摩擦和车型的横向抓地比例算出，约 10.6 m/s²。[车型调校](../game/vehicles/cars/road_gt.tscn)

转向指令表示当前可用转角的比例。开启转向辅助时，Road GT 的车速曲线决定这个范围，18 km/h 时给 75%，75 km/h 时约 18%，144 km/h 时约 12%；关闭后指令直接乘以车型最大转角。键盘按住逐渐打方向，松开按同一速率回正，反打时加快回正。打满单侧行程需要 0.4 秒。摇杆直接输入偏转比例。玩家和电脑的指令都经 `VehicleHandle.ApplyInput` 按可用转角缩放，由 `set_driver_command` 存为归一化输入，`process_steering` 再乘以车型最大转角；前轮以每秒 180° 转向目标角，并做阿克曼修正。带油过弯时，纵向和横向轮胎力由 GEVP 的轮胎模型共同计算。Road GT 的车身线性阻尼设为零，滑行阻力由车辆模型计算。车型曲线与键盘输入见[车型曲线](../game/vehicles/cars/road_gt.tscn)和[键盘输入](../src/Racing.Core/Driving/HumanSteer.cs)，转向与回正速率的参考实现见 [Godot 示例的转向与回正](https://github.com/godotengine/godot-demo-projects/blob/master/3d/truck_town/vehicles/vehicle.gd) 和 [PhysX 示例的按键速率](https://github.com/NVIDIAGameWorks/PhysX-3.4/blob/master/PhysX_3.4/Snippets/SnippetVehicle4W/SnippetVehicle4W.cpp)。

脚刹力矩按各轮静载下的路面抓地力和轮胎半径求和，再按前后轴制动比例分到车轮。弯速规划按同样的比例计算每轮可用制动力，同时考虑踏板行程和轮胎抓地上限。[车轮制动](../game/addons/gevp/scripts/vehicle.gd)

弯前自动刹车和手动模式下的刹车提示用同一条速度曲线。当车辆有冲出路面的趋势时，辅助还会按当前行进方向和前方路宽估算回到安全线路所需的转弯半径。自动模式收油并按需补充制动力，手动模式只显示提示。车辆仍在向路外滑行时，自动模式限制继续增加油门。速度规划与踏板控制见[速度规划](../src/Racing.Core/AI/RacingLine.cs)和[踏板控制](../game/racing/RaceSession.Driving.cs)，圆弧曲率与前视点的取法见[圆弧曲率与前视点](https://www.ri.cmu.edu/publications/implementation-of-the-pure-pursuit-path-tracking-algorithm/)。

## 引擎声

Road GT 的音色由 Engine Sim 离线生成。每辆车的 `EngineAudio` 读取 GEVP 当前转速和实际油门，在相邻转速、收油和带负载样本之间交叉混合。播放相位随转速推进，松油和换挡时继续播放。所有车辆使用同一组样本，声音从各自车身位置发出。播放实现见[引擎声播放](../game/vehicles/EngineAudio.cs)，素材来源见[素材来源](../game/assets/ATTRIBUTION.md#road-gt-引擎声)。

## 电脑车手

电脑车手沿用 Speed Dreams 的 Simplix 走线思路。赛道提供中、左、右三条走线，每条线按自己的曲率算弯速，并把弯前制动距离沿走线向前一段段推算。制动模型用 GEVP 的轮胎抓地、制动扭矩和空气阻力估算。转弯已经占用的横向抓地，要从可用的制动力里扣掉。走线与弯速见[走线和速度](../src/Racing.Core/AI/RacingLine.cs)，车辆能力见[车辆能力](../game/addons/gevp/scripts/vehicle.gd)。

电脑车手预估两车会相遇的时段，并在选线和变线途中检查那段时间的横向间距。跟车则按前车的速度和间距制动。绕过停驶车辆时先选有空位的一侧，低速时用后轴到前方目标点的圆弧计算转向。车手按 Simplix 的位移判据判断车辆是否受阻，确认后方有空位就请求倒挡，再刹停、请求前进挡并回到走线。关闭自动换挡时，电脑车手参考同一套车速和轮速换挡判据，主动发出升降挡指令。车手实现见[电脑车手](../game/racing/ComputerDriver.cs)，相遇判断与脱困动作分别见 [Simplix 的相遇与碰撞判断](https://github.com/argos-research/speed-dreams/blob/e98535c568ca4d7079327a21129f9edf89e4207f/src/drivers/simplix/src/unitopponent.cpp#L377-L437) 和 [Simplix 的脱困动作](https://github.com/argos-research/speed-dreams/blob/e98535c568ca4d7079327a21129f9edf89e4207f/src/drivers/simplix/src/unitdriver.cpp#L4360)，低速转向的取法见 [Pure Pursuit](https://publications.ri.cmu.edu/implementation-of-the-pure-pursuit-path-tracking-algorithm)。

## 赛道与计时

`CircuitDefinition` 列出可选赛道，每个场景用 `RaceCircuit` 装配原尺寸网格、闭合中心线和碰撞。主路和路缘标为 `LegalSurface`，维修通道标为 `PitLane`，缓冲区、草地和砂石不算主路。名字里带草地或路缘、但前缀不是路面类型的网格也同样加碰撞。发车位、重置位置和电脑车手的走线共用闭合中心线。赛道目录与装配见[赛道目录](../game/tracks/CircuitDefinition.cs)和[赛道装配](../game/tracks/RaceCircuit.cs)。

计圈沿用 TORCS `ReManage` 的正反向规则。第一次正向通过起跑线开始计时，记下沿程位置。同一次过线已经计过时，倒车或复位后的再次通过不加圈。排名按连续沿程更新，线外开过起点也会更新。复位时重新取样，重置动作本身不参与过线判定。计时与排名见[计时与排名](../src/Racing.Core/Racing/RaceRules.cs)，复位位置的取法见[复位位置](../game/racing/RaceSession.Driving.cs)。

过线点还要落在起跑线宽度内，横向不超过路面半宽，高度不超过 3 米。四轮持续离开主路和路缘 0.3 秒时取消有效圈速，维修通道按离开主路处理。车轮离地后，车身超过路面半宽加 2 米也算出界。切弯沿用 TORCS `ReRaceRules` 的内侧判据，车轮超出主路和路缘，且车身中心超过内侧边线 0.7 倍车宽时，立即取消本圈成绩；弯道按 2000 米以下的半径判定。圈速入账前先结算这一帧的判罚。车头持续一秒逆着赛道时提示逆行。规则实现见[圈速规则](../src/Racing.Core/Racing/RaceRules.cs)，过线与切弯的判断沿用 [TORCS 过线与切弯](https://torcs.sourceforge.net/api/raceengine_8cpp_source.html)。

快速比赛在车辆返回赛道时结算这次抄近的收益。判据是同一段路的最短合法距离：弯道里按允许压到的内侧边线折算，也就是路面半宽加 0.7 倍车宽，直道就用沿程距离。再用这段路的最高车速估算参考用时，省下的时间超过一个物理帧才累计罚时。完赛以冲线用时加罚时排序，玩家等到名次确定后进入结果页。罚时与名次见[罚时与名次](../src/Racing.Core/Racing/RaceRules.cs)，赛程见[比赛流程](../game/racing/RaceSession.cs)。
