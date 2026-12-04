# 待办

## 车辆近景

- [ ] 检查刹车盘和卡钳随车轮转动、转向和悬挂行程的位置。[车辆外观](game/vehicles/VehicleVisual.cs)

## 比赛

- [ ] 复查并排入弯、超车和绕行停驶车辆时的碰撞。[电脑车手](game/racing/ComputerDriver.cs)
- [ ] 决定维修通道的判罚：游戏没有进站，确认它算正常路面，还是把提示改成离开赛道。[圈速规则](src/Racing.Core/Racing/RaceRules.cs)

## 座舱与驾驶反馈

- [ ] 根据车速、轮胎接地和滑移接入胎噪、路肩声与风噪。[车辆状态](game/vehicles/VehicleHandle.cs)
- [ ] 用实体手柄在 Street 1 试驾，检查带油过弯、弯中制动和出入路缘时的反馈。[功能目录](docs/FEATURES.md)

## 黄昏、夜间与湿路

- [ ] 接通日间、黄昏、夜间与湿路预设，由同一预设控制光照、降雨、路面湿度和抓地力。[赛道场景](game/tracks/)
- [ ] 检查夜间弯道和制动点，完成湿路上的轮胎水雾、水声、顶棚遮雨与座舱雨天视野。[车辆状态](game/vehicles/VehicleHandle.cs)

## 性能与发布

- [ ] 在 Apple Silicon 上以 1080p、八车、120 Hz 物理检查帧率和帧时间，以稳定接近 60 FPS 为目标调校反射、灯光、雨滴、玻璃和模型细节。[构建与导出](CONTRIBUTING.md)
- [ ] 完成整圈试驾与八车比赛回放，整理素材署名，并导出可启动的 Apple Silicon 游戏包。素材署名与导出步骤见[资产署名](game/assets/ATTRIBUTION.md)和[构建与导出](CONTRIBUTING.md)。
