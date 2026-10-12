# 战场天空与敌方远程攻击精修

日期：2026-10-11。按照 Helldivers 2 的阵营战场氛围制作当前项目的天空与攻击效果。

## 实现

- `Assets/Resources/BattlefieldSky.shader`：虫族暖黄绿尘雾和厚云、机器人冷灰蓝密云与暗红日晕。两层风速不同的云、云底阴影、云边暖光、太阳圆盘及地平线雾气衔接。单个天空绘制通道，没有体积射线步进、天空实体或逐帧 CPU 更新。
- `EnemyFiringSockets`：八种实际远程敌人绑定导入骨骼，步行机甲、肩部火箭架及炮艇双发射点交替使用，炮管跟随后坐动作。角色控制器高度不再决定实际射击位置。
- `EnemyProjectile`：复用弹体与软光/亮心短束。保留每帧球体扫描整段飞行路径、来源忽略、非战斗清理、六秒飞行期限和单次伤害。移除射击瞬间延伸三十米的假示踪线。
- `EnemyAttackEffects`：湿润酸液与液滴、红色普通/重型能量弹、带尾翼火箭与尾焰烟尾、坦克重炮闪光、按攻击类型区分的飞溅/碎屑/烟尘。16 枚敌弹在部署阶段预热。粒子发射器共用、数量设上限；攻击照明最多两盏、32 米内启用、无阴影。酸滴共用 54 顶点/80 三角形网格。

本次范围为已有的八种远程敌人；泰坦和巨型机器人当前使用近战/冲锋逻辑。攻击伤害、速度、频率与命中误差没有提升，爆炸大小仅改变视觉表现。

## 验证

专项入口：`MiniHelldivers.Editor.SkyEnemyEffectsValidation.Run`。

最终专项日志：`UnitySkyEnemyFxFinal.log`，通过 `SKY_ENEMY_FX_PASS`。

- 两个天空实际渲染，shader 无编译错误。按相同视角渲染并比较像素，验证两阵营存在明显差异；推进云时间 100 秒后虫族/机器人分别有 225203 / 168510 个像素发生明显变化。太阳方向与方向光对齐。
- 八种敌人执行真实 `ShootPlayer`，验证发射点与所绑骨骼一致、骨骼旋转后发射点跟随、双枪口交替及对应的弹丸样式。逐类渲染弹体、发射与命中特效；对比关闭效果后的图像，均有可见变化。
- 八种弹丸均验证薄墙挡弹、弹丸飞到玩家前不扣血、实际击中扣血且不重复、自身碰撞忽略、未命中六秒清理。
- 两轮各 160 枚同时存在的弹丸，共 6400 次扫描更新；第二轮复用相同的 160 个槽位，仍只有五个粒子发射器和两盏灯。批量扫描/效果发射合计约 20.65 毫秒，属于专项 CPU 测量，并非完整游戏帧率或 GPU 压测。
- 非战斗状态回收所有敌弹，返回菜单后任务效果、材质与自建网格随任务销毁。

预览：

- `Environment/Previews/SkyAndEnemyEffects/BattlefieldSkies.jpg`
- `Environment/Previews/SkyAndEnemyEffects/EnemyAttacks.jpg`
- `Environment/Previews/SkyAndEnemyEffects/EnemyImpacts.jpg`

`UnitySkyFxWorldRegression.log`：通过 `POLISH_TEST_PASS` 和 `SMOKE_TEST_PASS`，包含两地图、随机巡逻、远程遮挡和机器人攻击后移动、水体、武器、信标、地图标记、尸体/工厂与保留任务进度的重新部署。

`UnitySkyFxDeployment.log`：通过 `DEPLOYMENT_PERFORMANCE_PASS`。虫族/机器人最长加载批次约 85.92 / 55.50 毫秒，确认部署约 1.32 / 0.02 毫秒；取消部署与动画图清理通过。

`UnitySkyFxBuild.log`：Windows 构建成功，新天空及能量弹 shader 随 Resources 收录。交付文件为 `Builds/Windows/MiniHelldivers.exe` 及同目录数据文件。`git -c core.safecrlf=false diff --check` 通过。
