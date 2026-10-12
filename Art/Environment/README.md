# 地形与树林模型

2026-10-11 新增战场场景资源，制作方式、预览和验证见 `Battlefield/README.md`。22 类模型有可编辑 Blender 源文件、三档 LOD 和共享 2048 PBR 图集，两张地图各增加 36 处随机场景组合与任务外围点缀。

这批原创环境资产由本机 Blender 制作并实际接入 Unity，两张地图共享几何和材质，树种配比不同。保留 780 米地图与任务系统。

- 树木：Broadleaf（阔叶树）、Pine（松树）、Birch（白桦）、DeadTree（枯树），有弯曲树干、分枝、树根与叶片轮廓；机器人地图有更多松树与枯树。
- 地表植物：Shrub（灌木）、Fern（蕨类）、Grass（草丛）。按连续密度场形成疏密不同的斑块，避开深水、急坡和任务点入口。
- 岩石与杂物：4 种风化 Boulder、FallenLog（倒木）、Stump（树桩），林下散布小碎石。岩石采用世界坐标材质，避免放大后贴图拉伸。
- 地面：1024 像素可平铺土壤、林地枯叶与裸岩纹理及法线；按坡度、树林覆盖与湿润程度混合，并采用 URP PBR 光照。材质为程序制作的原创纹理。
- 山坡：拉长、扭曲的山脊与侧肩取代规则圆包，低幅侵蚀变化保留缓坡；可见地面与 Terrain 碰撞使用相同高度函数。远景改为地图边界外的连续山脉网格。

每个 `.blend` 都可以直接打开编辑。源 FBX 位于 `Assets/Art/Environment/Source/`，Unity 使用导入后规范化为米制 Y 轴向上的共享网格，保存于 `Assets/Resources/Environment/Meshes/`。每类资产提供 3 级 LOD；树林按林区/材质合批，远景保留树冠。叶片采用透明裁剪，正面、阴影和深度使用相同风动位移。

树干使用独立胶囊碰撞，叶片/草丛/灌木不挡路。树根与倒木底部贴合局部坡地。岩石使用 LOD1 网格碰撞；景观细节网格随任务销毁，共享源资产继续复用。

Unity 菜单 **MiniHelldivers → Art → Prepare Environment Models** 重新生成共享网格与材质。修改模型后导出同名 FBX、保持 Wood/Foliage/Stone 与 LOD0/1/2 的命名，再执行此菜单。`Tools/Blender/create_environment.py` 可整批重建，但会覆盖生成资产，手工修改前应另存。

验证入口：`MiniHelldivers.Editor.EnvironmentArtValidation.Run`。检查 13 类资产/3 级 LOD、尺寸与轴向、叶片透明轮廓、材质编译、两张地图的树根贴地、实际碰撞、任务点与水域留白、山坡连续性，并运行现有爬坡、部署、水体、动作和战斗回归。游戏实际预览在 `Logs/Polish/Environment_*.png`。

这是本地工具生成并可继续精修的环境资产，没有声称达到大型商业游戏的扫描资产或手工美术质量。
