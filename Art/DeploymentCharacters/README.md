# 部署流程、显示设置与角色精修 · 2026.10.27

- 配装的主武器、副武器、战术武器、火力支援改为鼠标滚轮连续滚动；每类列表保存自己的滚动位置，右侧保留装备详情。
- 部署顺序为“选择任务 → 选择落地点 → 配装 → 确认部署”。任务独立一页，包含六类行动；返回上一步保留已选任务、落点与装备。未选择落点时不能跳入配装。
- 主菜单“设置”或游戏中“ESC → 设置 → 显示”可调整窗口大小 / 渲染分辨率，并切换窗口与无边框全屏。提供六档尺寸，设置自动保存；超出桌面的窗口按比例缩小。独立游戏也支持拖动窗口边框。
- 修正 960×640 设置页标签与按钮文字被上下裁切、分辨率选中样式混用的问题。

## 模型与材质

本轮重导出 19 类敌人的网格和远景 LOD，骨骼和原有 80 个敌人动作保持兼容。部分虫族头甲收窄压低、复眼缩小、背刺缩短，增加头部颊甲与甲片侧缘结构；部分机器人增加装甲连接固定件。坦克与炮艇只调整共享材质并重导出 LOD，清道夫沿用原独立模型。

敌人共享图集更新为 2048 像素 BaseColor、Normal、MetallicSmoothness 和 Occlusion，细分甲壳沟纹、裸露金属、掉漆与污渍，降低过于均匀的光泽。沿用共享材质，避免每个新增小部件成为独立绘制对象。

玩家保留东海帝王原外观、网格、骨骼及蒙皮权重，更新服装、皮肤、眼睛、头发、尾部的十张法线和金属度/光滑度图，区分织物、皮革与饰边。可编辑源文件中的贴图也已更新。

这些是现有资产的局部造型和材质精修，近景仍保留程序化模型的轮廓特征，尚未达到写实大作的雕刻、拓扑与专用纹理水平。

## 预览与复现

- `InterfaceOverview.jpg`：独立任务、落点、滚动配装、显示设置。
- `CharacterOverview.jpg`：角色及两阵营敌人近景。图片来自实际 Unity 渲染，仅缩放排版。
- `Previews/`：35 张原始截图，含三种分辨率下的界面。
- `../CharacterRefinement/Characters.asset.json`：各敌人精修部件、面数与骨骼统计。
- `../CharacterRefinement/Baselines/`：本轮首次修改前的 Blender 源文件备份，仅本地制作使用，不进入游戏包。

重建美术：`D:/Blender/blender.exe --background --python Tools/Blender/refine_character_surfaces.py -- <项目绝对路径>`。随后 Unity 执行 `MiniHelldivers.Editor.CharacterRefinementSetup.Prepare` 导入资源。

回归与构建：`python Tools/validate_deployment_characters.py`。实际 Windows 窗口检查：`python Tools/check_display_window.py`。后者只操作自己启动的游戏，结束后恢复原显示偏好。

验证详情见 `Validation.md`。
