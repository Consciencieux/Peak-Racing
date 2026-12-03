# 待办

## Road GT 近景

- [x] 核对车型的轮廓、玻璃、灯具、内饰和轮轴，修正入库贴图的红蓝通道。[车型资产](game/assets/vehicles/road_gt/)
- [x] 把车漆、玻璃和灯具的调校落到车型资源，分别接通示宽灯、制动灯和倒车灯。[车型装配](game/vehicles/cars/road_gt.tscn)
- [x] 验证四轮挂点和前轮转向，检查八辆赛车的漆面是否独立。[车辆外观](game/vehicles/VehicleVisual.cs)
- [ ] 在车辆近景中检查刹车盘和卡钳随车轮转动、转向和悬挂行程的位置。[车辆外观](game/vehicles/VehicleVisual.cs)

## 比赛规则

- [x] 过线限制在起跑线宽度内，线外经过起点不计圈。[计时与排名](src/Racing.Core/Racing/RaceRules.cs)
- [x] 四轮持续离开主路或进入维修通道时取消最快圈，路缘仍算赛道；Pinabashi 和 Street 1 的草地补上碰撞。[赛道装配](game/tracks/RaceCircuit.cs)
- [x] 快速比赛只对抄近获利补罚时，等最终名次确定后再结算。[比赛流程](game/racing/RaceSession.cs)
- [x] 逆行持续约一秒才提示；重置写明是重置取消了本圈成绩。[比赛界面](game/racing/RaceSession.cs)
- [x] 读档失败、写档失败和清除存档分别使用对应的提示，清除时写入空存档。[存档读写](game/persistence/ProfileStore.cs)
- [x] 计圈和名次改为起跑线与沿程距离，仪表不再提示检查点。[计时与排名](src/Racing.Core/Racing/RaceRules.cs)
- [x] 短切弯取消本圈成绩，冲线前的护栏碰撞计入本圈。[计时与排名](src/Racing.Core/Racing/RaceRules.cs)
- [x] 重置放回当前沿程附近的路面，找不到空位时说明原因。[重置位置](game/racing/RaceSession.Driving.cs)
- [x] 存档菜单只说明恢复、保存失败或清除，未识别的手柄键不再显示编号。[比赛菜单](game/app/GameRoot.cs) · [键位](game/input/InputBindings.cs)

## 赛道与比赛

- [x] 按原尺寸导入 Street 1 的道路、街景和路线，接通路面与护栏碰撞。[赛道场景](game/tracks/street_1/StreetOneCircuit.tscn) · [资产署名](game/assets/ATTRIBUTION.md)
- [x] 将 Street 1 接入计时赛和八车快赛，检查玩家与七名电脑车手的首圈计时和走线。[比赛流程](game/racing/RaceSession.cs)
- [x] 接入 Pinabashi Park，在赛前选择赛道、赛制和圈数，并让重赛沿用本场设置。[赛道目录](game/tracks/CircuitDefinition.cs) · [比赛菜单](game/app/GameRoot.cs)
- [ ] 复查并排入弯、超车和绕行停驶车辆时的碰撞。[电脑车手](game/racing/ComputerDriver.cs)

## 座舱与驾驶反馈

- [x] 从驾驶者眼点加入座舱视角，接通方向盘、仪表和中央后视镜，检查直道和入弯时的视野。[车型装配](game/vehicles/cars/road_gt.tscn) · [视角](game/racing/ChaseCamera.cs)
- [ ] 从转速、负载、轮胎接地和滑移驱动引擎、胎噪、路肩声和风噪。[车辆状态](game/vehicles/VehicleHandle.cs)
- [ ] 用实体手柄在 Street 1 试驾，检查带油过弯、弯中制动和出入路缘时的反馈。[驾驶和比赛规则](docs/FEATURES.md)

## 黄昏、夜间与湿路

- [ ] 接通日间、黄昏、夜间与湿路预设，由同一预设控制光照、降雨、路面湿度和抓地力。[赛道场景](game/tracks/)
- [ ] 检查夜间弯道和制动点，完成湿路上的轮胎水雾、水声、顶棚遮雨与座舱雨天视野。[车辆状态](game/vehicles/VehicleHandle.cs)

## 性能与发布

- [ ] 在 Apple Silicon 上以 1080p、八车、120 Hz 物理检查帧率和帧时间，以稳定接近 60 FPS 为目标调校反射、灯光、雨滴、玻璃和模型细节。[构建与导出](CONTRIBUTING.md)
- [ ] 完成整圈试驾与八车比赛回放，整理素材署名，并导出可启动的 Apple Silicon 游戏包。[资产署名](game/assets/ATTRIBUTION.md) · [构建与导出](CONTRIBUTING.md)
