# 持枪和投掷姿态

保留东海帝王原始外观、骨架与蒙皮。游戏已使用 Blender 关键帧片段、Unity Animator 和 Animation Rigging，`PlayerAvatar.ConstrainHeldItem` 提供武器实际握持目标；最后平滑完整骨骼姿态，并重新贴合右手握把。

- 普通移动：枪斜抱在胸前，手肘收拢。
- 瞄准或开火：逐渐端枪，枪口对准屏幕中心的目标，双手对齐武器 `RearGrip` / `SupportGrip`。
- 手雷、增援与其他信标：胸侧握持、右键预投时收臂抬手，释放时向前伸臂。
- 换弹：左手依次移动到弹匣、腰部取弹位置和拉栓点，结束回到前握把。

`TokaiTeio_Actions.blend` 已包含 8 个真实的关键帧 Action，可以在 Blender 中选择并编辑。静止/走/跑共用下身混合树，瞄准/换弹/投掷通过上身蒙版混合，不会中断腿部步态。左右手使用 Two Bone IK 对齐 16 种武器。预投姿态负责蓄势，投掷片段负责向前挥臂与恢复；游戏保持原有即时投出逻辑。换弹进度控制片段时间，弹匣和拉栓道具仍由现有武器系统管理。

动作之间交叉混合；已结束或取消的非循环动作停留在最后采样帧再淡出，避免回到起始帧。空中/飞扑和肘击保留程序姿态。最终姿态平滑在动画、握持 IK 和脚底 IK 之后执行，防止结果覆盖平滑造成切换抽搐。

验证入口：`MiniHelldivers.Editor.PlayerActionValidation.Run`。实际游戏姿态截图位于 `Logs/Polish/TokaiTeio_*.png`，整理后的预览保存在 `Previews/`。
