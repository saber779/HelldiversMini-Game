# 验证记录 · 2026.10.27

Unity 2022.3.62f3c1，Windows。日志位于工作区根目录 `UnityDeploymentCharacters_*_20261027.log`。

## 界面与流程

- `DEPLOYMENT_FLOW_PASS`：使用 EditorWindow 承载实际 HUD，并发送原生 IMGUI 鼠标与滚轮事件，验证任务卡选择、进入落点页、选择落点、继续配装、主武器滚到底后选中最后一把武器、战术与火力支援滚动，以及返回后保留选择。
- 直接调用菜单入口不能跳过任务和落点步骤；无落点不能进入配装或部署。
- `UI_MATERIAL_PASS`：960×640、1280×720、1920×1080 的 27 个界面状态通过布局检查，生成 35 张实际截图；两阵营落点坐标转换、非法落点拒绝、装备预览与材质通道检查通过，GUI/运行时错误为 0。
- 人工检查小窗口实际截图后，修正设置页按钮裁字和选中颜色；最终界面与构建已重新验证。

## Windows 实际窗口

`Tools/check_display_window.py` 启动构建后的游戏，实际点击设置控件，再通过 Windows 客户区尺寸检查：

- `DISPLAY_WINDOW_PASS`：960×640、1280×720 切换成功。
- `DISPLAY_BORDERLESS_PASS`：切换无边框全屏，实际客户区 1920×1080，再切回窗口并选择 1280×720。
- `DISPLAY_PERSISTENCE_PASS`：关闭游戏后重新启动，恢复 1280×720；两份 Player 日志未发现异常或着色器错误。

日志：`WindowsDisplayValidation20261027_1.log`、`WindowsDisplayValidation20261027_2.log`。检查结束后恢复用户原有显示偏好，只关闭本次启动的游戏。

## 角色、敌人和游戏机制

- `PLAYER_LOCOMOTION_PASS`：18 个场景、5,040 帧，实际鞋底蒙皮接地、膝盖方向、托枪摆臂、坡面台阶与涉水通过。
- `PLAYER_LIVE_ANIMATION_PASS`：3,940 帧、29 把武器，托枪、换弹、投掷、跳跃、飞扑和恢复通过；渲染阶段没有覆盖最终姿态。
- `ENEMY_LIVE_ANIMATION_PASS`：20 类敌人、80 个动作、1,280 帧，实际蒙皮变形、死亡回收和动画图清理通过。
- `ENEMY_INTEGRITY_PASS`：骨骼长度、有限包抄、近距离追击、断肢、武器破坏、局部破甲、头部击杀及碎片回收通过。
- `FRONTIER_OPERATION_PASS`：8,825 帧完整任务链，包含情报、清剿、上传、雷达、暂停、死亡重新部署、撤离与登船。流程由脚本操作，部分等待加速。
- `ENEMY_TACTICS_PERFORMANCE_PASS`：两阵营合计 3,600 帧密集交火，敌人逻辑、动画、错开射击、呼援、特效预算与清理通过。

| 编辑器 CPU 测量 | 虫族 | 机器人 |
| --- | ---: | ---: |
| 敌人数量 | 168 | 120 |
| 主线程 P95 | 18.23 ms | 18.46 ms |
| 主线程最大值 | 69.46 ms | 59.99 ms |
| 敌人逻辑 P95 | 5.22 ms | 3.05 ms |
| 敌人动画 P95 | 2.18 ms | 1.12 ms |
| 确认部署调用 | 2.25 ms | 0.06 ms |
| 部署总耗时 | 18.72 s | 12.07 s |
| 部署最长单步 | 57.66 ms | 57.72 ms |
| 部署最长批次 | 63.53 ms | 61.28 ms |

性能数据来自编辑器自动化测试，不能直接视为独立游戏的 GPU 帧率。`DEPLOYMENT_PERFORMANCE_PASS` 同时覆盖重复点击忽略、落点落地、装备保留、加载中途取消和部分角色资源清理。

## 构建

`ProjectValidator.BuildWindows`：`Build Successful`，开启可调整大小的游戏窗口。最终构建在界面修正后重跑，实际 Player 显示验证针对该构建。

本轮生成独立版本的本地 Windows 压缩包，保留先前版本。

- 压缩包：`Releases/HelldiversMini-Windows-x64-2026.10.27-deployment-characters.zip`。
- 145 个文件，148,553,993 字节；完整 ZIP CRC 和必需运行库检查通过。
- SHA256：`49bdf56b4f584a3d00fcd0458a3a57de96d180550e4c54470c084dd086306743`。
