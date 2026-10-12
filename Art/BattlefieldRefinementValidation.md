# 地图场景精修验证记录

日期：2026-10-11。

新增 22 种 Blender 源模型、66 个 LOD 网格与共享 2048 PBR 图集，两阵营共 12 类场景主题。每张地图随机布置 36 处组合，并在任务外围适量点缀。模型内容、编辑流程和使用范围见 `Environment/Battlefield/README.md`。

## 检查结果

- `BlenderBattlefieldModels.log`：全部 22 类源文件/FBX/三档 LOD 生成完成。
- `UnityBattlefieldImport.log`：导入成功，规范化为米制 Y 轴向上。模型保留 UV 和独立可编辑组件。
- `UnityBattlefieldFinal.log`：通过 `BATTLEFIELD_ART_PASS`。虫族 36 处场景、354 个组合物件、211 个主要碰撞对象；机器人 36 处场景、364 个组合物件、221 个主要碰撞对象。以上数字来自该次随机生成，不计任务外围点缀。两图近/远档新增场景几何分别约 815922 / 122804 和 648064 / 91596 三角形；远档约为近档的 15% / 14%。
- 专项验证包含所有主题实际渲染、掩体碰撞、任务位置和水域留白、地表污迹与可见地面三角形匹配、玩家与机器人穿过战壕、岩拱开口、重新部署随机性，以及返回菜单后合批/碰撞网格释放。
- `UnityBattlefieldWorldRegression.log`：通过 `POLISH_TEST_PASS`、`SMOKE_TEST_PASS`。覆盖河流湖泊、索敌遮挡、武器和投掷、随机巡逻与增援、地图标记、敌人爬坡、工厂入口和产兵、浅深水，以及保留任务进度的重新部署。
- `UnityBattlefieldDeployment.log`：通过 `DEPLOYMENT_PERFORMANCE_PASS`。虫族/机器人最长生成步骤 73.67 / 57.87 毫秒，最长加载批次 81.61 / 62.90 毫秒，确认部署 1.32 / 0.01 毫秒。新增场景后本次总部署时间约 11.12 / 8.31 秒，加载过程持续更新界面。重复点击和取消部署后的清理通过。

专项性能数值来自本机编辑器，不代表所有设备的完整游戏帧率。采用异步预加载、场景合批、LOD、静态碰撞与限量环境粒子控制新增开销。

## 预览

`UnityBattlefieldBuild.log`：Windows 构建成功，新增模型、图集与地表细节 shader 已收录。交付为 `Builds/Windows/MiniHelldivers.exe` 及同目录数据文件；`git -c core.safecrlf=false diff --check` 通过。

- `Environment/Battlefield/Previews/Live/Terminids_BattlefieldOverview.jpg`
- `Environment/Battlefield/Previews/Live/Automatons_BattlefieldOverview.jpg`
- 同目录提供 12 类主题的独立实际场景画面。

预览中发现并修正了图集上下方向错位；地图边缘原有长方墙改为隐藏的保护碰撞，并用贴地断崖和远山覆盖视觉边界。最后一轮专项截图已包含正确图集、断崖轮廓和低密度环境蒸汽/余烟。
