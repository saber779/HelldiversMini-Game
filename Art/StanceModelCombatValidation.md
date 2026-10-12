# 2026-10-11 模型完整性、姿态、部位破坏与任务更新

## 实际修改

- 检查全部 20 种敌人模型和 80 个动作。信息素虫、喷酸虫和泰坦的源网格存在颈胸空洞；共修正 13 种源模型的连接，骨骼名称和原动作兼容性保留。
- 虫族接近玩家改为有限的世界坐标侧翼点，完成、超时或进入近战距离后直接接近。实际连续 CharacterController 测试覆盖左右角色，累计转角约 22–25°，单步最大 0.041 米，均进入攻击范围。
- C 蹲姿、X 匍匐；装备菜单和暂停菜单分别选择切换或按住，设置写入 PlayerPrefs。飞扑落地保持匍匐，Shift + W 尝试起身，头顶空间不足时保持低姿态。
- 保留 Tokai Teio 玩家模型，新增 11 个 Blender 姿态动作（共 34 个），增加匍匐上半身蒙版。修正匍匐抬头、低位持枪，以及起身时枪落后于躯干的实际衔接问题。
- 玩家对活体敌人采用连续水平扫掠和分离，保留平面阻挡；敌体不提供脚底支撑，脚 IK 和起身检测排除敌体。
- 敌人头、腿、武器和甲壳具有实际命中区域和可见破坏。断腿减速，机械武器毁坏停止对应射击，甲壳剥离改变护甲，双翼或双发动机全毁的飞行单位死亡。损坏皮肤共享缓存上限 64，敌部位碎片池上限 24；普通敌人保持每档一个皮肤 renderer。
- 沙袋、混凝土障碍、箱子、油桶、货柜可以被子弹和爆炸摧毁。对应碰撞关闭，并从场景三档 LOD 合批中同时移除三角形；覆盖碎片池上限 48。
- 新增战地数据回收和通讯上传防守，保留拆巢任务为默认。数据任务有 2–4 个终端；防守需要 E 启动后在 16 米内上传，时长随难度 65–105 秒。防守小队来自存活据点，遵守现有刷怪上限、波次准入、来源冷却和恢复期。
- 主要目标完成后进入原撤离指令和信标流程；死亡重新部署保留目标进度。地图显示数据和上传目标，敌方据点继续作为出生源。
- 同一 E 交互只属于最近的终端、补给或战术武器仓；撤离信标范围内优先撤离。自动上传继续运行。
- 工厂和虫巢新增 Blender 模型、共享 PBR 和三档 LOD；精修 7 类精英。工厂保留原爆炸目标和出口，增加屋顶、侧廊、烟囱碰撞。装备和暂停菜单按窄窗口动态调整文本高度、按钮和滚动区域。

## 检查证据

- `UnityStancePlayerVerified.log`：3340 实际帧，3339 渲染帧，19 种武器，原动作、换弹、投掷、跳跃、飞扑和起身通过。恢复段握把误差 0.076 米，整轮左握最大 0.115 米，骨骼渲染覆盖差 0°。
- `UnityStanceVerified.log`：1030 帧，按住/切换、低掩体、敌体不能站顶、匍匐换弹、真实起身通过，握把最大 0.076 米。
- `UnityLandmarkLiveNew.log`：两张地图实际天空地形下四张图，工厂出口、爆炸目标和屋顶/烟囱碰撞通过。
- `UnityIntegrityEnemyRegression.log`：两派系移动、机器人掩体和共享射击名额、视线/导航预算、恢复期与清理通过。
- `UnityIntegrityFeedbackRegression.log`：55 个音频、实际开火换弹、音效预算、弹道暂停恢复、爆炸和材质反馈通过。
- `UnityIntegrityCorpseRegression.log`：7 类尸体生命周期、9 秒清理、停用对象和协程中断清理、地图替换释放网格通过。
- `UnityIntegrityDeploymentRegression.log`：部署按钮耗时约 1.12 / 0.02 毫秒，难度 5 地图加载约 12.53 / 8.31 秒；落点、装备、目标、道路、重复点击和取消清理通过。

- `UnityEnemyIntegrityRelease.log`：20 模型、80 动作、连续左右侧翼接近、四类真实部位射线、双翼/引擎、胶囊后的实际部位命中、共享损坏网格和有限碎片通过。冲锋虫 7600 个主板三角与 1640 个边饰三角共用甲壳破坏组，三个实际母板命中区可射中。预览中刚脱落的甲壳是会飞出并在 6 秒内清理的碎片。
- `UnityOperationsCoverRelease.log`：两派系、三任务类型，实际物理弹与爆炸破坏、三档 LOD 同步删除、共享源不变、远处掩体不受局部爆炸影响、嵌套敌投射物根节点、单 E 终端/补给互斥、死亡保留进度、撤离解锁与资源清理通过。非凸景物网格的爆炸距离采用世界包围盒，避免调用不受支持的 PhysX ClosestPoint。
- `UnityStanceCombatBuild.log`：Windows x64 构建 `Build Finished, Result: Success`。`Builds/Windows/MiniHelldivers_Data/Managed/Assembly-CSharp.dll` 为 483328 字节，更新时间 2026-10-11 20:26:59；EXE 启动器自身时间不代表代码更新。
- `WindowsStanceCombatStartup.log`：更新后的 Windows 版本实际启动，Direct3D 11 / RTX 4060、程序集和输入系统正常初始化，进程响应，未出现异常或着色器错误；已关闭本次隐藏测试进程。

## 实际预览

- 玩家：`Art/Player/Previews/Stances/`，含匍匐瞄准和换弹。
- 敌人：`Art/Enemies/Previews/Integrity/`，含信息素虫完整颈胸和真实破坏。
- 地标：`Art/Environment/Landmarks/Previews/Live/`。
- 配套说明：`StanceModelCombatValidation_Player.md`、`StanceModelCombatValidation_Enemies.md`、`StanceModelCombatValidation_Art.md`。
