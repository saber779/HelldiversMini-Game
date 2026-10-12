# 2026-10-11 战斗与模型精修

两阵营存活上限提高 20%，开局与道路巡逻小队增多；附近人口目标提高，保留随机交通、来源冷却、死亡释放名额和来源摧毁后停止生成的规则。普通近战/大型近战/远程索敌距离调整为 41/47/58 米，仍检查遮挡并在超过索敌距离 15 米后脱离。

玩家保留原始东海帝王外观，修正右腋下低持枪、双肘收拢、侧移短步与飞扑过头举枪。20 类怪物的 80 段骨骼动作按重型、敏捷、远程类型区分；19 类共享图集升级为 2048 并增加甲壳与机械细节，拾荒虫保留独立详细甲壳资源。装饰合并进两级 LOD，共享一个材质。实弹曳光稍加粗/延长，近距离一帧命中时保留 35 毫秒的最后物理轨迹；碰撞、伤害、速度不依赖曳光。

验证记录：

- `UnityCombatMotionSideSteps.log`：12 类地面场景、2880 帧通过，包括左右步行/跑步、坡面、台阶与涉水；侧移双脚最小间距约 0.14 米，支撑脚每帧滑动不足 1 毫米。
- `UnityCombatMotionRecoverySmooth.log`：23 个源片段质量检查及 3340 帧真实玩家动画通过，覆盖 19 种武器、换弹、投掷、跳跃和飞扑。飞扑双手在头部轴向前方至少约 0.168 米，稳定飞行支撑握把误差约 0.2 毫米；最终骨架未被渲染前更新覆盖。
- `UnityEnemyDetailFinalLive.log`：20 类敌人、80 片段，最大循环断点 0，60 Hz 源采样最大变化 14.55 度；1280 帧实际蒙皮、死亡与动画图清理通过。
- `UnityCombatDensityPerception.log`：两阵营索敌/遮挡/脱离检查通过。最高难度虫族 168、机器人 120 名额满员后不能超员，一死一补、五分钟统计到期保持存活人口、全部生产来源共享名额通过；持续巡逻、远处动画降频、空间查询和清理通过。战术武器三号位、实际手部投掷及拆巢/拆工厂回归通过。
- `UnityCombatTracerFinal.log`：19 武器跨帧射击通过，曳光独立渲染检查为 318 个可见像素，近距离单帧命中轨迹保留、820 米/秒实弹、薄墙阻挡、只命中一次、切换武器后原始伤害和对象池复用通过。
- `UnityCombatArtDeployment.log`：两阵营最长加载批次约 84.19 / 61.22 毫秒，取消部署后清理通过。
- `UnityCombatArtRegressionSettled.log`：地图与完整游戏回归 `POLISH_TEST_PASS`、`SMOKE_TEST_PASS`，覆盖随机道路人口、巡逻、呼援、爬坡、小地图、落洞重新部署、浅深水、任务进度、武器与战备。腋下持枪检查要求后握把低于右上臂关节至少 6 厘米。
- `UnityCombatArtBuild.log`：Windows 构建成功，输出为 `Builds/Windows/MiniHelldivers.exe` 与同目录数据文件。

迭代中发现的侧移落脚超出腿部范围、低持枪前握把过远、飞扑起身源关键帧过急和冲锋虫静止滑步均在交付前修正，保留相应失败日志以供追溯。数值代表上述验证场景，模型与动画仍可继续人工精修，不宣称存在可衡量的“插件最高水准”。

实际预览：`Player/Previews/Live/MotionPolishOverview.jpg`、`Player/Previews/Live/Dive_side_30.png`、`Enemies/Previews/Skeletal/SkeletonActions.png`、`Weapons/Previews/Shooting/KineticTracer.png`（武器预览位于同级 `Art/Weapons/`）。
