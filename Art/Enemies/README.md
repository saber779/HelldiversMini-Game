# 虫族与机器人模型集合

每个类型的目录保存独立 Blender 源文件，原有拾荒虫源文件位于 `Art/Scavenger/`。本集合包含其余 19 类，游戏现有 20 类敌人均可使用导入模型。新增信息素呼援虫固定驻守，在可打断的前摇后释放烟雾并召唤地下虫群，见 `PheromoneCaller/README.md`。

虫族包括战士、冲锋虫、猎手、喷吐虫、泰坦、巢穴守卫、虫群指挥官、潜伏虫和飞行虫。按类型区分镰爪、正面重甲、外露弱点、酸囊与脉络、高足、冠刺、翼膜与翼骨。机械敌人包括步兵、狂战士、毁灭者、侦察步行机、重型机器人、火箭步兵、火箭毁灭者、坦克和炮艇，分别完善链锯、转管炮、导弹架、盾牌、活塞、散热器、烟囱、履带轮组及引擎。

Unity 导出位于 `Assets/Resources/Enemies/Roster/`。每类都有近景和约 30% 三角面数量的远景蒙皮网格，共用 PBR 图集和一个材质；头部碰撞盒跟随头骨。

2026-10-11 精修：共享敌人图集提升至 2048，增加甲壳生长纹、边缘色差、组织微孔、金属磨损与独立粗糙度；甲壳边沿和胫节增加贴合表面的细脊，机器人胸甲/车辆装甲增加接缝与紧固件，排气管增加隔热环。这些部件合并进近、远两级蒙皮，运行时不增加装饰对象和材质。拾荒虫保留已有独立甲壳图集。重型单位降低身体摆动，敏捷单位增强攻击伸展，远程机器人的攻击改为抬枪而非大幅挥臂；双足机器人脚踝独立保持鞋头方向，侦察步行机保留反关节构造。

## 当前骨骼与动作版本

20 类敌人均已接入骨骼动作。当前可编辑源文件为各类型目录内的 `<类型>_Skeletal.blend`；拾荒虫为 `Art/Scavenger/Scavenger_Skeletal.blend`。原始 `.blend` 文件保留。

- 虫族增加胸部及分节腹部，软组织、酸囊和腹部在相邻骨骼间混合蒙皮，甲壳保留硬质形态。拾荒虫继续使用已有胸腹骨架。
- 双足机器人增加骨盆、脊柱、胸部骨骼，腿连接骨盆，头部和手臂连接胸部，活塞使用混合权重。坦克增加 14 个轮组骨骼，坦克和炮艇增加炮管后坐骨骼。
- 每类有 Idle（待机）、Walk（移动）、Attack（攻击）、Call（呼援）四段动作，共 80 段。动作是脚本生成的可编辑 Blender 四元数关键帧，尚需进一步手工打磨。
- 游戏通过 Unity Animator / Playables 混合上半身动作，在 `LateUpdate` 手动采样后执行腿部 IK，避免自动动画覆盖最终姿势。移动动作按位移采样，静止时脚不原地踏步；近处脚部检测地形及障碍物表面，支撑阶段保持落脚位置，减少滑步。
- 攻击姿势与原有实际伤害时机对应，远程射击叠加手臂及炮管后坐，受击叠加躯干反应；呼援使用独立动作，原有中断规则继续生效。
- 死亡先释放动作图，再执行骨骼收拢与原有倒地动画；尸体到期清理，任务销毁时也释放动作图。

打开 `_Skeletal.blend`，选择骨架并进入“动画”工作区，在“动作编辑器”选择上述动作播放或调整。脚部在游戏内由 IK 驱动；导入的上半身动作不会覆盖 Root 位移、缩放及腿部骨骼。

动画源导出为 `Assets/Animations/Enemies/Source/<类型>/*.fbx`，运行时动作位于 `Assets/Resources/Enemies/Animations/<类型>/*.anim`。`SkeletalAnimations.asset.json` 记录骨骼数量、源文件和动作时长。

`Previews/` 保存每类静态建模审阅图；`Previews/Skeletal/` 是 Unity 跨帧运行时拍摄的蒙皮动作预览，其中 `SkeletonActions.png` 对比战士与机器人步兵的待机、巡逻及攻击，`WalkSequence.png` 展示四个连续步态采样。`Enemies.asset.json` 记录每类部件、骨骼和 LOD 面数。本轮属于可继续细化的游戏基础资产，尚未达到大型商业游戏的雕刻、贴图与手工动画精度。

## 重建与验证

原始建模脚本为 `Tools/Blender/create_enemy_roster.py`。骨骼增强脚本读取原始模型并覆盖生成的 `_Skeletal.blend`、运行时 FBX 和动画导出；手工修改增强版前请另存副本。

`Tools/Blender/refine_enemy_details.py` 被骨骼增强脚本调用，烘焙细节图集并添加有限数量的几何细节；`SkeletalAnimations.asset.json` 的 `refinement` 字段记录各模型新增部件。当前工具可持续精修，但不存在可客观验证的“插件最高水准”；高质量手工雕刻、拓扑与动作捕捉仍需要专门的制作与审阅。

```powershell
& 'D:\Blender\blender.exe' --background --python-exit-code 1 --python Tools/Blender/upgrade_enemy_skeletons.py -- (Get-Location).Path
```

可在项目路径后追加类型名，例如 `Warrior Trooper`，只重新生成指定类型。Unity 菜单 `MiniHelldivers > Art > Prepare Enemy Skeletal Animations` 从源 FBX 更新 80 段动画；`Prepare Player Weapons And Enemies` 更新模型材质。

验证入口：

- `MiniHelldivers.Editor.EnemySkeletalValidation.Run`：20 类骨架、蒙皮权重、80 段动作循环与曲线、运行时姿势、玩家及世界回归检查。
- `MiniHelldivers.Editor.EnemyLiveAnimationValidation.Run`：20 类敌人的真实 Update / LateUpdate / 渲染跨帧检查，验证蒙皮变形、姿势未被覆盖、死亡与动作图清理，并保存动作预览。
- `MiniHelldivers.Editor.WorldPolishValidation.RunCorpseCleanupTest`：尸体被中断或行为禁用后的清理检查。

运行 `python Tools/create_enemy_skeletal_preview.py` 可从已有 Unity 截图重新整理动作对照图。
