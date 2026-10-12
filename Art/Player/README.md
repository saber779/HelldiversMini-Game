# 东海帝王玩家模型完善版

`TokaiTeio_Refined.blend` 从用户提供的赛马娘 FBX 导入，保留原来的 8 个蒙皮部件、413 根骨骼、服饰、面部、耳朵、头发、尾巴及原始色彩图。可直接在 Blender 中编辑，并已打包贴图。

本次改善：在 496 个已有混合权重的手臂、腿部关节顶点上轻度平滑蒙皮；添加服装织物与发丝细法线、分区金属度/光滑度；游戏中绑定 30 个手指关节，手指根据握枪、瞄准和换弹阶段弯曲，左手对齐各武器的前握持点。皮肤和面部保持平滑，没有覆盖原有外观。

Unity 使用 `Assets/Resources/Player/TokaiTeio/refined/TokaiTeio_Refined.fbx`，原始 FBX 保存在 `source/`。`TokaiTeio_Refined.blend` 保存模型和骨架；`TokaiTeio_Actions.blend` 保存同一模型、打包贴图及 23 个可编辑关键帧 Action，包括原先的 IdleCarry、WalkCarry、RunCarry、AimPose、Reload、ThrowableHold、ThrowReady、Throw。动作由脚本生成关键帧，仍可在 Blender 的 Pose Mode / Action Editor 逐帧调整。

动画已接入游戏：Animator 混合树融合静止、走路、抱枪跑步，上身蒙版融合瞄准、换弹和投掷，Animation Rigging 1.3.1 的双臂 Two Bone IK 对齐每种武器的握把。换弹片段跟随武器实际进度，投掷预备与手雷/信标共用。角色根位移仍由 CharacterController 控制，动画不改变原模型尺寸。最终骨骼姿态平滑处理地面与空中动作切换。

本轮增加 15 个可编辑片段，动作总数为 23：左右侧移和后退各有走/跑片段，另有 MoveStart、MoveStop、TurnLeft、TurnRight、JumpRise、JumpFall、JumpLand、DiveFlight、DiveRecover。Animator 用二维方向混合树融合前后左右，再按速度融合走跑；手动 PlayableGraph 叠加起停、原地转向和全身空中动作。跳跃采样跟随实际垂直速度，落地缓冲和飞扑起身跟随实际落地时机，角色位移继续由 CharacterController 控制。上身换弹/瞄准/投掷及双手 IK 保持同一条动画链路。肘击、头发和服饰仍为程序动画。

本轮同时纠正 Blender → Unity 的朝向转换：源动画的膝盖弯曲参考方向与角色实际朝向一致，空中脚踝不继承小腿的全部旋转，而是独立保持鞋头朝前和轻微绷脚。急停、转身时双脚交替收回稳定站姿；方向切换的落脚目标缓动，最终腿部和脚踝约束保持转动速度上限，防止缓动结束时剩余修正一次跳变。

2026-10-11：低持枪改为枪托靠右腋下、机匣位于上臂下方，肘部收拢；开镜/射击平滑转换为肩射。左右侧移缩短步幅并由领先脚迈出、另一脚收步，侧移使用独立的窄摆动弧和支撑时间，保留世界落脚锚点及最小间距。飞扑时双手将枪横举到头顶前上方，枪身顺着飞扑方向调平，落地恢复时逐渐放下；Blender 源动作与最终双臂约束同步修改，避免片段被握枪 IK 覆盖。

创建角色时缓存骨骼名称索引，并在每个蒙皮部件上先分类脚部骨骼，再校准鞋底；避免对每个顶点的四组权重重复调用层级查询。部署性能检查的两阵营最长加载批次约为 84.19 / 61.22 毫秒，取消加载后的资源清理通过。

`PlayerLiveAnimationValidation.Run` 本轮验证 3340 个真实帧，覆盖 19 种武器和全部 9 个新动作阶段，并专门检查反复起停、左右转身、三个方向移动、膝盖方向与鞋头方向。当前这组场景每帧最大关节变化约 20.87°（60 帧/秒），空中鞋头相对身体前方偏转小于 10°，最终骨架未被后续动画更新覆盖。`PlayerLocomotionValidation.Run` 的 12 类地面场景、2880 帧也通过，新增左右侧向跑步与左侧步行检查，原始鞋底蒙皮接触仍约为 0.9–1.7 厘米净空。飞扑稳定阶段双手沿躯干轴向超出头部约 16.8 厘米，握把保持接触。`Previews/Live/Dive_side_30.png` 展示过头举枪飞扑，`Previews/Live/MotionPolishOverview.jpg` 汇集实际渲染。这些数值只代表验证覆盖的场景，动作仍可继续手工精修。

动画源 FBX 位于 `Assets/Animations/Player/TokaiTeio/Source/`，运行时 `.anim`、上身蒙版及 `PlayerLocomotion.controller` 位于 `Assets/Resources/Player/TokaiTeio/Animations/`。Unity 菜单 **MiniHelldivers → Art → Prepare Player Action Animations** 可重新导入/生成运行时资源。专项验证入口是 `MiniHelldivers.Editor.PlayerActionValidation.Run`，包括源动画循环连续性、实际蒙皮变形、动作切换与既有游戏回归检查。

实际运行时，控制器只交给手动 PlayableGraph，Animator 不再同时播放另一个默认控制器。角色在 LateUpdate 完成动作采样和姿态平滑，再执行脚底与双手的最终约束，避免平滑或 Unity 动画更新覆盖接触位置。`MiniHelldivers.Editor.PlayerLiveAnimationValidation.Run` 会跨实际帧移动角色，在最终渲染阶段检查骨骼稳定性，并检查 19 种武器、开火、换弹、信标投掷、跳跃和飞扑恢复；`Previews/Live/` 保存真实蒙皮渲染的连续跑步和持枪截图。

走跑关键帧加大屈膝和摆动脚的抬升，抱枪时双手与武器协调摆动、两肘交替运动；瞄准后收紧抱枪摆动。迈步频率跟随 CharacterController 的实际水平速度，撞墙不会继续原地高速迈腿。重武器跑动保留跑步姿态，涉水则逐步转为较慢的步态。水深超过 12 厘米后逐渐增加阻力，1 米水深速度约为陆地的 65%，1.45 米及更深时约为 52%；浅水安全与深水溺水规则保持独立。

`PlayerFootPlacement` 在实例创建时从原始蒙皮顶点校准鞋底，支撑阶段锁定世界落脚点，脚踝顺应坡面并从脚跟滚向脚尖，身体高度根据腿长调整。最终地面步态沿实际落脚点生成摆动轨迹，预先探测下一落脚高度；上坡、台阶与后退缩短步幅，台阶落脚和身体高度跳变带缓冲。腿部使用固定的解剖弯曲平面，后退时膝盖仍朝前弯曲；下一帧从实际渲染的最终姿态过渡，避免跨台阶或离地时切回旧姿态。脚底和握把在姿态平滑后最终解算，手臂的最终 IK 也限制单帧转动，换弹和投掷目标平滑切换。运行时不逐帧读取鞋底网格。

专项验证 `MiniHelldivers.Editor.PlayerLocomotionValidation.Run` 在 2160 个真实帧中覆盖平地走跑、上下坡、低台阶、侧移、后退、涉水和坡面静止，并使用原始鞋底蒙皮独立测量接触高度、支撑脚滑步、每帧腿部关节变化和握把距离。当前九类场景通过：支撑阶段鞋底净空约 0.9–1.7 厘米，腿部每帧关节变化小于 22 度（60 帧/秒），双手持枪跑动时前握把误差约 1.3 厘米；这些数值仅代表该验证的场景和采样。预览在 `Previews/Locomotion/`。

当前动作是可编辑的脚本生成关键帧，配合地面接触、速度和动作阶段融合；尚未达到大型商业游戏的动作完成度。后续可进一步逐帧雕琢身体重心、惯性和武器专用姿态，或增加动作采集素材。已安装的 Blender 用于编辑骨骼关键帧，Unity Animator 与 Animation Rigging 用于播放、融合和 IK；它们是 Unity 内的功能及包。需要辅助人体动作时，可选 Cascadeur，或导入 Mixamo / Rokoko 等来源的动作，再针对本模型的自定义骨架重定向与修正握枪接触。

`Previews/` 保存建模视图及实际游戏动作预览。重新运行 `Tools/Blender/polish_player.py` 或 `Tools/Blender/create_player_actions.py` 会覆盖对应生成资产，手工修改前请另存副本。编辑 Action 后按单个动作导出对应源 FBX，再使用 Unity 的导入菜单；无需重新运行生成脚本。
