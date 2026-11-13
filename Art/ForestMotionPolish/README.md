# 森林、林谷与动作精修（2026-10-24）

本轮对应地图自然度、人物动作衔接和怪物表现三项。保留原东海帝王角色外观、骨架、权重、操作与武器数值。

## 场景

- 重做阔叶树、松树、白桦树，新增 33 米阔叶巨树、37 米巨型针叶树和 6.4 米中层乔木。地图随机缩放后，大树约 28–42 米。树干、根部与分枝有实际网格；树冠使用弯曲枝叶片，横向叶簇遮蔽天空并投射树影。
- 两阵营各 12 片林地，四片为高大密林；每张 576 棵可碰撞树干，其中 120 棵高大乔木。增加林下蕨类、灌木、草和碎石，保留倒木、树桩及弯曲的通行开口。树种、土壤与湿度/区域信息关联，机器人地图保留较多针叶树。
- 三处林谷由平滑的双侧山脊围合；保护河流、湖泊和任务入口，不挖出新的隐形深水。外围仍有普通树林与开阔地。
- 密林分成四个渲染单元，各自采用三档 LOD；远档保留轮廓。树冠有风动、双面受光和叶背透光，林下植被按坡面校正根部。加载时分批预载自然场景资源。

## 人物与敌人

- Blender 重新制作原骨架上的 34 段人物动作，调整起步、制动、转身和换弹的重心与上身曲线。运行时加入受限的肩部转向滞后和托枪惯性；静止后平稳回正，保持现有脚部 IK、双手握把约束和飞扑动作链。
- 20 类敌人的 80 段骨骼动作区分重型、敏捷、远程支撑和近战姿态；近战打击峰值保持在伤害判定的 0.64 相位，补充蓄力与收招。
- 怪物转向和加减速增加小幅身体重心变化；敏捷虫、重型单位和机器人采用不同支撑时间。关节与脚部校正仍跟随实际位移。
- 七类常见单位补充随骨骼运动的关节保护与机械细节；步兵、狂暴者和火箭步兵增加分片斜面胸甲、头部护板与散热细节，普通步兵补充步枪护罩。保留既有弱点、断肢、独立护甲和两级怪物 LOD，继续共享材质图集。

## 可编辑资源与复现

- `Canopy_Sprays.kra` / `.ora`：原创枝叶、叶脉与支撑枝条的分层源，四个图集区域。图层由脚本建立后实际调用 Krita 保存为原生工程。
- `../Environment/GiantBroadleaf.blend`、`GiantConifer.blend`、`UnderstoryTree.blend` 与原树种 `.blend`：米制树木及三档 LOD。
- `../Player/TokaiTeio_Actions.blend`：原角色骨架的动作源。
- `../Enemies/*/*_Skeletal.blend`：保留原模型的敌人骨骼、细节与动作源。
- `Trees.asset.json` / `EnemyActions.asset.json`：几何预算和动作清单。

从项目根目录运行，制作时关闭 Unity：

```text
python Tools/create_canopy_atlas.py
D:/Blender/blender.exe --background --python Tools/Blender/create_old_growth_forest.py -- C:/Users/33045/Desktop/C/HelldiversMini
D:/Blender/blender.exe --background --python Tools/Blender/create_player_actions.py -- C:/Users/33045/Desktop/C/HelldiversMini
D:/Blender/blender.exe --background --python Tools/Blender/polish_enemy_performance.py -- C:/Users/33045/Desktop/C/HelldiversMini
python Tools/validate_forest_motion.py --checks
```

环境继续使用上一轮 Material Maker/Krita PBR 材质；没有引入商业植物包、动作捕捉或原作素材。本轮效果仍属于现有原创程序资产的精修。验证结果见 `Validation.md`，实景截图位于 `Previews/`。
