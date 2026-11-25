# 前线美术样板 · 2026-11-24

虫族地图的样板从主河东岸约 `(-12, 154)` 向第一处虫巢 `(185, 160)` 延伸。河岸按水线混合湿泥与碎砾，林缘加入蕨类和薄岩肩，入口外的土色、碎石覆盖和压踏痕迹逐渐加重。机器人沿同一片地形使用独立的路线弯折、偏灰的冲刷带和炉渣。新增地表层和岩屑均使用现有高度场，未改水深、碰撞面或目标坐标。

可编辑样板在本目录的 `*_FieldStudy.blend`。`Tools/Blender/refine_front_line_studies.py` 从原有 Blender 源生成精修样板和游戏资源。两只虫的原骨骼和远景网格保留；近景增加一组共用的甲壳和软组织贴图。赛马娘保留原网格、衣装色图及绑定，只更新衣装法线和金属度/粗糙度图。Liberator 保留弹匣、枪机和枪口锚点，左手握点直接写在资产上。Unity 播放现有动作并为支撑脚、枪握点和飞扑着地做最终姿态调整。

可复测方式：

- 在仓库根目录以 Blender 后台模式运行 `Tools/Blender/refine_front_line_studies.py`；`--` 后传仓库绝对路径。
- Unity 图形模式运行 `MiniHelldivers.Editor.FieldPrecisionValidation.Run`。设置 `FIELD_PRECISION_PREVIEWS` 可指定截图目录。固定地图种子 `20261124`；两派各拍林缘、河岸、目标和远山。
- Unity 构建 `MiniHelldivers.LanBuildValidation.BuildWindowsSmoke` 后，运行 `python Tools/validate_art_lan.py`。四进程通过本机网络连接；仅房主渲染，三个客户端无图形。测量 5 秒窗口，验证四个布局哈希一致、队友输入、伤害与复活、目标破坏以及任务结算。额外放入敌人只用于开发版压测，正常任务仍使用原有刷怪规则。
