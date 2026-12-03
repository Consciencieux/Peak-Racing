# 资产署名

本目录内资源与仓库代码许可相互独立。下列条目记录入库来源、许可和实际改动。

## Mid-Engine Supercar（`vehicles/road_gt/`）

- 名称：Mid-Engine Supercar v2 LOD1
- 作者：tevy（https://tevy.dev/）
- 来源：https://tevy.dev/models/supercar
- 固定下载：https://tevy.dev/models/supercar/v2/lod1.glb
- 许可：CC0 1.0（https://creativecommons.org/publicdomain/zero/1.0/）
- 原始规格：约 44,632 三角面；材质含 `paint`、玻璃、内饰与车灯；独立 `wheel_*` / `steer_*` 节点
- 入库文件：`vehicles/road_gt/road_gt.glb`、`vehicles/road_gt/preview.webp`
- 改动：解码 `EXT_meshopt_compression` 与 `KHR_texture_basisu`（KTX2 → PNG/JPEG），使 Godot 4.7.2 可导入；在 Blender 中绕竖直轴旋转，使 Godot 前方为 `-Z`、上方为 `+Y`；保持米制与根缩放 `(1,1,1)`；车漆材质名保持 `paint`

原先计划的 Sketchfab `SKYLINE_R32_IMPROVED`（CC BY）因下载需要登录而未采用。

## Asphalt 02（`materials/track/`）

- 名称：Asphalt 02
- 作者：Rob Tuytel / Poly Haven
- 来源：https://polyhaven.com/a/asphalt_02
- 许可：CC0 1.0
- 入库文件：2K `diff`、`nor_gl`、`rough`、`arm` JPG
- 改动：仅按路径整理，未修改像素内容；物理平铺尺寸按页面标注的约 3 m 宽度使用

## Gravel Road 与 Leafy Grass（`materials/track/`）

- Gravel Road 由 Amal Kumar 制作，用于碎石路肩。[Poly Haven](https://polyhaven.com/a/gravel_road)
- Leafy Grass 由 Charlotte Baglioni 制作，用于草地。[Poly Haven](https://polyhaven.com/a/leafy_grass)
- 两组素材采用 CC0 1.0。仓库使用 1K JPG 的颜色、OpenGL 法线及粗糙度贴图，按原始的 2 米尺度平铺。[许可](https://polyhaven.com/license)
