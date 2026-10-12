# 本轮动作精修验证记录

本轮保留东海帝王模型，动作由 8 个扩充到 23 个。修正空中反向屈膝、脚踝随小腿反折，以及起停和转向时最终落脚约束的跳变。新增动作是 Blender 可编辑关键帧，游戏以 Animator、PlayableGraph 和 Animation Rigging 播放，实际位移由 CharacterController 控制。

- 源动画：23 个片段通过原始采样、循环连续性、实际蒙皮变形和空中膝盖/脚踝方向检查。循环最大断点 0°，源片段每帧最大变化 21.02°（60 帧/秒）。日志：`UnityMotionPolishFinalGround.log`。
- 地面运动：9 类场景、2160 个真实帧通过，覆盖平地走跑、上下坡、台阶、侧移、后退、涉水、坡面静止。日志：`UnityMotionPolishFinalGround.log`。
- 实际动画：3340 个真实帧、3339 个最终渲染帧，19 种武器和全部 9 个新动作阶段通过。起停/转向的最大单帧关节变化 20.86°；空中膝盖前向点积最低 0.981，鞋头相对身体最大偏转约 10°；最终骨架覆盖量为 0。日志：`UnityMotionPolishContactsLive.log`。
- 部署：两阵营最长加载批次分别约为 90.1 / 78.2 毫秒；重复确认、所选落点、装备、取消加载清理通过。日志：`UnityMotionPolishDeploymentCached.log`。
- 战斗：共享刷怪上限、真实帧手部投掷释放、6 类支援、三号位战术武器、多怪运行和清理通过。日志：`UnityMotionPolishCombat.log`。
- Windows 构建成功，输出为 `Builds/Windows/MiniHelldivers.exe` 及同目录的 `MiniHelldivers_Data/`。日志：`UnityMotionPolishBuild.log`。
- 游戏回归：`UnityMotionPolishRegressionRecheck.log` 中 `POLISH_TEST_PASS`、`SMOKE_TEST_PASS`。首次运行的随机增援检查未生成预期小队（`UnityMotionPolishRegression.log`），复跑两阵营均通过；保留失败日志，不能据此声称随机增援校验完全稳定。

实际渲染预览：`Previews/Live/Jump_rise_side.png` 和 `Previews/Live/MotionPolishOverview.jpg`。可编辑动画：`TokaiTeio_Actions.blend`。数值只代表上述验证覆盖的场景，仍可继续逐帧精修重心、惯性、武器专用姿态和动画素材。
