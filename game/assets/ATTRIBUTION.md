# 资产署名

## 车辆物理

车身和车轮脚本改自 Godot Easy Vehicle Physics（GEVP）。插件附带的 [MIT 许可证](../addons/gevp/LICENSE)保留 David Shoemaker、Dechode 与 Baron Wittman 的署名。

## Noto Sans SC

游戏界面使用 Noto Sans SC Regular 2.004，随游戏分发。字体采用 SIL Open Font License 1.1。上游字体与许可见[上游字体](https://github.com/notofonts/noto-cjk/blob/Sans2.004/Sans/SubsetOTF/SC/NotoSansSC-Regular.otf)和[许可证](fonts/OFL.txt)。

## Road GT 引擎声

引擎声由 Ange Yaghi 的 [Engine Sim](https://github.com/ange-yaghi/engine-sim/tree/85f7c3b959a908ed5232ede4f1a4ac7eafe6b630) 生成，使用上游的 F136 V8 配置和 `smooth_39.wav` 排气脉冲响应。本作的[生成脚本](../../scripts/engine-audio/generate.py)将每个转速的收油与带负载循环分别写入两个声道。[MIT 许可证](audio/ENGINE-SIM-LICENSE.txt)

## Mid-Engine Supercar（`vehicles/road_gt/`）

- 名称：Mid-Engine Supercar v2 LOD1
- 作者：tevy（https://tevy.dev/）
- 来源：https://tevy.dev/models/supercar
- 固定下载：https://tevy.dev/models/supercar/v2/lod1.glb
- 许可：CC0 1.0（https://creativecommons.org/publicdomain/zero/1.0/）
- 原始规格：约 44,632 三角面；材质含 `paint`、玻璃、内饰与车灯；独立 `wheel_*` / `steer_*` 节点
- 模型：`vehicles/road_gt/road_gt.glb`
- 改动：解码 `EXT_meshopt_compression` 与 `KHR_texture_basisu`（KTX2 → PNG/JPEG），使 Godot 4.7.2 可导入；在 Blender 中绕竖直轴旋转，使 Godot 前方为 `-Z`、上方为 `+Y`；保持米制与根缩放 `(1,1,1)`；车漆材质名保持 `paint`

入库贴图按原始通道顺序修正了转换时对调的红蓝通道。车身、内饰和轮组沿用原模型，车漆、玻璃、灯罩材质与倒车灯由本作另行装配。

## Street 1（`environment/street_1/`）

Andrew Sumner 于 2005 年制作赛道和街景。`StreetOne.glb` 内的街景网格、贴图和衍生美术采用 Free Art License。源包为 Speed Dreams 资源清单中的 Street-1 revision 0，SHA-256 为 `21514a20d28de9f18e773a0e2d95d8626ab6374eae296633057f489428cb80c5`。作者声明及原始网格、贴图见源包，下载地址、资源清单和许可原文分别是[原始资源包](https://files.speed-dreams.net/public/2b072cf0cb12322a3fb83081b8d7db1e)、[资源清单](https://www.speed-dreams.net/assets.json)和[许可证](../../third_party/speed-dreams/Free-Art-License-1.3.txt)。

原始 `street-1.xml` 的文件头署名 Charalampos Alexopoulos（2005 年，Track Editor），采用 GPL-2.0-or-later。该 XML 提供重建柏油路、边带、路缘、护栏、维修通道与 `StreetOneRoute.json` 所用的几何定义。原始 XML 随赛道源包提供，许可见[GPL 许可证](../../third_party/speed-dreams/COPYING.txt)，道路中心线见[中心线数据](../tracks/street_1/StreetOneRoute.json)。

共用路面定义与 `concrete.rgb`、`concrete2.rgb`、`pylon1.rgb`、`pylon2.rgb`、`pylon3.rgb`、`tr-road1-pit.rgb` 来自 Speed Dreams 2.4.2 基础资产发行包，SHA-256 为 `de38e166bc469ceaf59d350b9a67ca72b90d912d0adf9d16ebb24505c92fec0c`。作者为 Speed Dreams 贡献者，共用贴图按项目的 Free Art License 声明使用。发行包、源码与授权说明见[基础资产发行包](https://files.speed-dreams.net/public/796b5cc8e16a970f595b1b23c9e9dc2b)、[基础资产源码](https://forge.a-lec.org/speed-dreams/speed-dreams-data)和[上游授权说明](https://torcs.sourceforge.net/licenses/)。

Peak Racing 使用 LibreCorsa 的 AGPL-3.0 转换器离线生成 GLB，维持米制与原始道路宽度、坡度及街景坐标。转换按原 `.acc` 恢复草地、路缘、护栏、砂地和轮胎墙的贴图引用，保留原模型中与主路相接的街面，省去原引擎的阴影、刹车痕与走线叠加层。Godot 将贴图保存在导入场景内。转换器源码与许可证见[固定转换器源码](https://github.com/librecorsa/librecorsa/blob/db2ae4b0a8c8fd25ee3ecc0c6f17a64ff29a2580/scripts/tracks/extract_sd_track.py)和[转换器许可证](https://github.com/librecorsa/librecorsa/blob/db2ae4b0a8c8fd25ee3ecc0c6f17a64ff29a2580/LICENSE)。

## Pinabashi Park（`environment/pinabashi/`）

赛道由 Christophe Guionneau、Bernhard Wymann 和 Eckhard M. Jaeger 制作。场景与贴图采用 [Free Art License](../../third_party/speed-dreams/Free-Art-License-1.3.txt)，路线 XML 采用 [GPL-2.0-or-later](../../third_party/speed-dreams/COPYING.txt)。[原始资源包](https://files.speed-dreams.net/public/21f37ed6c3fc3d8a4c0a726957b29b13)对应 Speed Dreams [资源清单](https://www.speed-dreams.net/assets.json)中的 Pinabashi revision 0，SHA-256 为 `0ebae81a6e241a008742514e01ef93117fb0c8ee0b4333dd4f4a61114a899c4c`。

沿用 Street 1 的 LibreCorsa 转换器和 Speed Dreams 基础贴图。转换保留原路线及坡度，把 XML 中旧名 `gt1-*` 对应到源包内的同名 `pp-*` 贴图。[中心线数据](../tracks/pinabashi/PinabashiRoute.json)
