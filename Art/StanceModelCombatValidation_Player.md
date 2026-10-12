# 玩家姿态、动作与敌人碰撞

日期：2026-10-11。保留用户提供的 Tokai Teio 网格、骨架、材质与既有武器动作。

## 操作

- C：蹲姿；X：匍匐。菜单可分别设为切换或按住，并保存到 PlayerPrefs。
- 默认采用切换。按住模式释放相应按键后尝试起身，上方有掩体时保持低姿态并继续检查。
- 飞扑落地进入匍匐；W 单按进行匍匐移动，Shift 单按不站起，Shift + W 在头顶空间足够时站起。
- 飞扑后的匍匐与 X 按住状态独立，不能因松开并未按过的 X 自动站起。
- 蹲姿速度 2.3 m/s、匍匐速度 1.25 m/s，继续应用武器负重、瞄准、换弹与水体移动减速。
- 站立 / 蹲姿 / 匍匐 CharacterController 高度分别为 1.82 / 1.20 / 0.76 m，脚底世界位置保持不变。

## 动画制作

通过 `Tools/Blender/create_player_actions.py --stances-only` 生成 11 个原骨架关键帧 FBX：

- CrouchIdle、CrouchWalkCarry/Left/Right/Backward。
- ProneIdle、ProneCrawlCarry/Left/Right/Backward、ProneAim。

独立可编辑源文件：`Art/Player/TokaiTeio_Stances.blend`；动作清单：`Art/Player/PlayerStances.asset.json`。
原 23 个动作 FBX 不重写。`PlayerActionAssetSetup.Prepare` 重绑定并导入全部 34 个动作。

运行时在原手动 Animator/PlayableGraph 加入姿态混合层；蹲姿膝盖前弯、匍匐肩颈抬起与交替腿部爬行均由骨骼曲线完成。Animation Rigging 和最终手部接触保持持枪，蹲姿继续使用地面脚 IK，匍匐不会被站姿脚 IK 拉成站立。低姿态相机平滑降低，准星仍处于屏幕中心，保留开火时的后坐力与相机扰动。

匍匐换弹/投掷采用独立 `ProneUpperBody.mask`：只混合肩、臂、手腕、手指，保留匍匐胸颈与抬头姿态。原站立动作不受此蒙版影响。

## 敌人不能承托玩家

`PlayerEnemyCollision` 只忽略玩家与活体敌人身体 CharacterController / 旧实心部位箱的配对碰撞。敌人的世界碰撞和弹丸命中查询保留。
玩家每次 Move 对附近敌体执行连续水平扫掠与分离，避免高速飞扑穿过敌人，允许沿侧面滑动；分离只作用水平方向，绝不把玩家抬到虫背或机器人头上。脚 IK 和起身空间查询排除敌人，平面阻挡仍在。

`CombatTargetPosition` 提供低姿态实际身体瞄准高度，供远程敌人视线和射击使用。

## 验证

统一 Unity 入口：`MiniHelldivers.Editor.PlayerStanceValidation.Run`。

- 首先导入 34 个动作，并校验实际骨架曲线、每帧角度、循环缝隙和真实皮肤变形。
- Play Mode 使用真实 CharacterController 与最终相机渲染，覆盖 C/X 切换与按住、W/Shift 的独立行为、低掩体阻止站起、离开掩体后起身。
- 高速水平移动不能穿过 Hunter；从其背部落下必须落到真实地面并保持水平分离。
- 连续渲染蹲姿、两方向蹲行、匍匐、两方向爬行、匍匐瞄准、实际飞扑落地与 Shift + W 恢复，再完成真实匍匐换弹，共 1030 帧。
- 游戏瞄准相机保持向前，独立观察相机拍摄角色，避免拍摄视线影响实际枪口姿态。
- 输出 `Art/Player/Previews/Stances/` 下七张实际渲染截图，检查身体高度、移动距离、手部接触、关节跳变。
- 既有 AnimationPolishValidation / PlayerLiveAnimationValidation 更新为飞扑后匍匐预期，继续检查飞扑举枪、肢体方向与后续站立移动。

最终日志：`UnityStanceVerified.log`，结果 `PLAYER_STANCE_PASS`；完整旧动作真实帧回归：`UnityStancePlayerVerified.log`，结果 `PLAYER_LIVE_ANIMATION_PASS`。

- 实际最终渲染 1030 帧；11 个新增动作完成原骨架导入与运行。
- 全部 34 个动作源采样通过，循环缝隙 0.000°，源动作最大每帧变化 21.56°，实际皮肤变形与空中膝盖/脚踝方向通过。
- 蹲姿头骨高 1.181 m，匍匐头骨高 0.497 m；蹲行与爬行两秒移动分别为 4.60 / 2.50 m。
- 最终持枪左手最大误差 0.076 m（包括 Shift + W 实际起身段），实际运行最大关节变化 20.86°。
- 切换/按住保存、飞扑落地保持匍匐、Shift + W 起身、低掩体头顶空间、敌体不能承托玩家、水平防穿越、真实匍匐换弹均通过。
- 根代理检查最终 ProneIdle / ProneAim / ProneReload 实际截图：头部抬起观察，武器放到身体前方，修复首轮头折向地面、枪过高的问题。

最终静态检查：Python 编译、Blender 导出、git diff --check 通过。早期 `UnityStanceNew2.log` 虽通过逻辑检查，其截图曾暴露头部/持枪问题；已修复并以最终日志与截图为交付依据。

追加回归发现并修复：`UnityStancePlayerRegression.log` 的旧真实动画入口在 Shift + W 起身时出现 0.272 m 左手握把误差。胸部约以 4 m/s 升起，而原根坐标手目标仅以 1.6 m/s 跟随，导致武器短暂落后于躯干。现姿态切换时先按胸骨局部位移输送左右手平滑目标，再混合握持偏移。旧入口保持原 0.16 m 接触阈值，新姿态入口加入实际起身段并收紧至同一阈值。

修复后统一重跑通过：`UnityStancePlayerVerified.log` 运行 3340 帧、最终渲染 3339 帧，19 种武器及换弹、投掷、跳跃、飞扑举枪、保持匍匐、Shift + W 起身、左右后退、重复起停/转身均通过。整体左手握把误差 0.115 m、右手误差约 0.000002 m，最终骨骼渲染覆盖差 0°，9 类原全身过渡动作全部真实播放。新姿态入口同轮重跑 1030 帧通过，起身段最大误差已降至不超过 0.076 m。
