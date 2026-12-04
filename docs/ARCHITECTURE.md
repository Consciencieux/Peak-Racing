# 游戏架构

## 比赛状态与存档

Godot 启动 `Main.tscn` 后，`GameRoot` 读档并打开主菜单。赛前选择的赛道、赛制、圈数和辅助设置组成 `RaceOptions`，交给 `RaceSession` 创建车辆、车手、计时规则和仪表。发车时记录车辆位置并开放驾驶输入。比赛把有效圈速和完赛结果回传给 `GameRoot`，由它保存纪录和显示结算。重赛沿用本场选项。

`ProfileStore` 保存设置和按赛道、赛制区分的个人纪录，先写临时文件，再替换主存档。AI 车手展示沿用比赛计时和结算流程，展示圈速跳过个人纪录写入。

## 驾驶输入与车辆物理

玩家输入和电脑车手都生成 `DriverCommand`，请求转向、油门、制动、手刹、离合、换挡和换向。键盘与手柄的踏板曲线、自动挡倒车时的踏板互换在玩家输入端处理。`VehicleHandle` 接收指令，交给由 `VehicleFactory` 从同一车型场景实例化的车身。自动换挡、ABS、牵引力控制和稳定辅助按本场设置启用。

Jolt 以 120 Hz 更新刚体。Godot Easy Vehicle Physics（GEVP）计算轮胎、悬挂和传动，Road GT 的整车调校保存在[车型场景](../game/vehicles/cars/road_gt.tscn)。四驱传动在比较两轴轮速前，把轮速换算到同一胎半径并保留旋转方向。前差速器开放，允许弯中内外前轮以不同转速行驶。自动与手动换挡共用换向检查，轮胎纵向力与 ABS 均按实际行驶方向判断。

牵引力控制在油门请求产生推进扭矩时读取接地驱动轮的滑移。为避免起步时接近零的车速放大滑移，计算时给参考速度设下限。控制器削减推进扭矩，收油或挂空挡后逐步恢复。[滑移参考速度的取法](https://www.mathworks.com/help/sdl/ref/tireroadinteractionmagicformula.html)

稳定辅助用接地轮载荷和路面摩擦估算横向加速度上限，再除以前进速度，得到抓地力允许的最大横摆角速度。车身侧偏且实际横摆超过目标时，辅助施加反向角加速度。[横摆上限的推导](https://doi.org/10.3390/app10238741)

车轮用射线识别柏油、路肩和草地，按接触面选择轮胎刚度与摩擦参数。GEVP 联合计算纵向与横向轮胎力，滑行阻力也由车辆模型计算。电脑车手用同一组轮胎与车型参数估算弯速。脚刹力矩按各轮静载下的抓地力与轮胎半径求和，再分到前后轴。弯速规划按相同的轴间比例、踏板行程和轮胎抓地上限估算可用制动力。

键盘转向按住时逐渐增加，松开时回正，反打时加快回正。摇杆直接给出偏转比例。`VehicleHandle.ApplyInput` 按车速曲线限定辅助开启时的可用转角，车身脚本再将归一化指令换算为前轮目标角，按执行器速率转动并做阿克曼修正。键盘转向和回正参考 [Godot 车辆示例](https://github.com/godotengine/godot-demo-projects/blob/master/3d/truck_town/vehicles/vehicle.gd)和 [PhysX 按键速率示例](https://github.com/NVIDIAGameWorks/PhysX-3.4/blob/master/PhysX_3.4/Snippets/SnippetVehicle4W/SnippetVehicle4W.cpp)。

弯前自动刹车与仪表的刹车提示共用走线速度曲线。车辆有冲出路面的趋势时，辅助还会用行进方向、前方路宽和前视点估算回到安全线路的转弯半径。只有自动制动开启时才收油、补刹车，并在车辆仍向路外滑行时限制继续加油。回到线路所需的曲率和低速车手转向均参考 [Pure Pursuit](https://www.ri.cmu.edu/publications/implementation-of-the-pure-pursuit-path-tracking-algorithm/)。

## 电脑车手

电脑车手沿用 Speed Dreams 的 Simplix 走线思路。赛道提供中、左、右三条走线，每条线按自己的曲率算弯速，再把弯前制动距离沿走线向前一段段推算。制动模型考虑轮胎抓地、制动扭矩和空气阻力。弯中已占用的横向抓地从可用制动力里扣除。

车手预估两车相遇的时段，在选线与变线途中检查横向间距，跟车时按前车速度和车距制动。遇到停驶车辆时先选有空位的一侧，低速时按后轴到前方目标点的圆弧转向。车辆受阻且后方有空间时，车手请求倒挡，再刹停、请求前进挡并回到走线。关闭自动换挡时，车手参考玩家车辆使用的车速和轮速判据主动换挡。[Simplix 相遇判断](https://github.com/argos-research/speed-dreams/blob/e98535c568ca4d7079327a21129f9edf89e4207f/src/drivers/simplix/src/unitopponent.cpp#L377-L437)和[脱困动作](https://github.com/argos-research/speed-dreams/blob/e98535c568ca4d7079327a21129f9edf89e4207f/src/drivers/simplix/src/unitdriver.cpp#L4360)

## 导入的模型车手

`DriverModels` 将模型说明、观测定义和 ONNX 网络读进临时包。`DriverModel` 检查观测字段与动作格式，`OnnxActor` 检查张量形状并试运行网络。加载成功后才替换本机已导入的车手。

展示赛中，`PolicyDriver` 为数值策略组装车辆和赛道观测，为视觉策略堆叠追尾相机的连续画面。每四个物理帧推理一次，期间保持转向和踏板请求。残差模型把网络输出与同一决策帧的内置车手输入合成。请求随后按模型记录的键盘或手柄方式经过玩家输入映射，再交给同一辆 Road GT。训练端的观测顺序、输入输出形状和导出约定见[训练架构](https://github.com/Consciencieux/tiny-racing-policies/blob/main/docs/ARCHITECTURE.md#检查点与导出)。

## 赛道与计时

`CircuitDefinition` 列出可选赛道，`RaceCircuit` 装配原尺寸网格、闭合中心线和碰撞。主路和路缘标为 `LegalSurface`，维修通道标为 `PitLane`。缓冲区、草地和砂石也有碰撞，但在计时规则中属于主路之外。发车、复位与电脑车手走线共用闭合中心线。

计圈沿用 TORCS 的正反向过线规则。第一次正向通过起跑线开始计时，记录沿程位置。过线点须落在起跑线半宽内，高度不超过 3 米。倒车或复位后再次通过已计过的起点不加圈。排名按连续沿程更新，复位时重新取样，避免把复位位移算成过线。

四轮持续离开主路和路缘 0.3 秒时取消有效圈速，维修通道按离开主路处理。车辆腾空时，车身超过路面半宽加 2 米也算出界。半径不超过 2000 米的弯道使用内侧切弯判据，车轮越过主路与路缘且车身中心超过内侧边线 0.7 倍车宽时，本圈立即无效。撞墙也使本圈无效。圈速入账前先结算当帧判罚。车头持续一秒逆着赛道时提示逆行。[TORCS 过线与切弯规则](https://torcs.sourceforge.net/api/raceengine_8cpp_source.html)

竞速时在车辆返回赛道后结算抄近路的收益。直道用沿程距离，弯道按允许压到的内侧边线折算最短合法距离。用这段路的最高车速估算参考用时，节省的时间超过一个物理帧才累计罚时。最终名次按冲线用时加罚时排序。

## 车辆画面与声音

`VehicleVisual` 按车复制漆面，读取制动、挡位和前轮转角更新车灯与方向盘。`ChaseCamera` 进入座舱时才更新低分辨率后视相机。每辆车的 `EngineAudio` 从 GEVP 读取当前转速和实际油门，在相邻转速的收油与带负载样本之间交叉混合。播放相位随转速连续推进，松油和换挡时也保持连续。所有车辆共用录音，各自从车身位置发声。
