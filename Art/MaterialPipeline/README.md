# 材质、动作与场景资产流程（2026-10-22）

本轮使用免费工具：Blender 5.2.2、Material Maker 1.7、Krita 6.0.4，接入 Unity 2022.3 URP。

## 可编辑源文件

- `MaterialMaker/*.ptex`：六个原创节点图，分别控制岩石、树皮、林地腐殖土、河岸泥土、虫巢甲壳和工厂漆面。可以在 Material Maker 中打开、修改节点后重新导出。
- `Krita/*.kra`：五个原生分层工程，包括保留原配色的底层、程序表面细节以及地衣/泥土/边缘氧化层；同时保留可交换的 `.ora`。这些层由脚本建立并通过 Krita 实际转换、合成导出，并非人工逐笔绘画。
- `Exports/`：Material Maker 实际渲染出的 2K PBR 贴图与 Unity/URP 材质参考。
- `Baselines/`：修改前的贴图副本，重复生成时以此为基准，避免叠加变暗或越来越粗糙。
- `../Environment/*.blend`：四类岩石和四种树木，保留原有 UV、颜色顶点与三档 LOD。
- `../Environment/Landmarks/*.blend`：工厂和虫巢的可编辑分件及三档游戏网格。
- `../Player/TokaiTeio_Actions.blend`：原角色、原骨架及 34 个动画动作，未改原人物的颜色贴图和权重。

## Unity 贴图规范

| 贴图 | 颜色空间 / 导入 | 通道 |
| --- | --- | --- |
| BaseColor | sRGB | 原有色彩，避免烘焙强光影 |
| Normal | Normal Map | 使用 Material Maker 的 Unity/URP 导出约定 |
| SurfaceMask | Linear | R 金属度、G AO、B 预留、A 光滑度；自然地表金属度为零 |
| Landmark_MetallicSmoothness | Linear | R 金属度、A 光滑度 |
| Landmark_Occlusion | Linear | G 环境遮蔽 |

环境颜色/法线保留 2K，SurfaceMask 按 1K 导入以节省显存；全部启用 mipmap。保留树皮的白桦半区和植被透明图集布局。地形使用原有坡度、林地、区域和湿度遮罩，混合对应表面与粗糙度；近水区域更湿亮。树种及蕨类、灌木分布跟随相同的区域/湿度信息，仍保留通行开口。

## 再制作顺序

从项目根目录运行，Unity 项目须先关闭：

1. `python Tools/create_material_projects.py` 生成或重建 Material Maker 节点源。
2. Material Maker 1.7 在本机的原生批量导出会触发访问冲突；使用同版本官方 Godot 4.7 运行已安装 Material Maker 的资源包，待加载器初始化后导出：

   `D:/MaterialMaker/material_export_runtime.exe --main-pack D:/MaterialMaker/material_maker.exe C:/Users/33045/Desktop/C/HelldiversMini/Tools/material_maker_export.tscn -- C:/Users/33045/Desktop/C/HelldiversMini`

   该辅助运行器位于 Material Maker 安装目录，以便找到其原生节点库。它只用于资产制作，游戏运行不需要这些工具。
3. `python Tools/finish_material_pipeline.py`，实际调用 Krita 保存 `.kra` 并导出游戏贴图，再打包线性通道。
4. `D:/Blender/blender.exe --background --python Tools/Blender/refine_unified_environment.py -- C:/Users/33045/Desktop/C/HelldiversMini` 更新资产；只更新 Blender 内的材质副本时追加 `--editable-only`。
5. `D:/Blender/blender.exe --background --python Tools/Blender/create_player_actions.py -- C:/Users/33045/Desktop/C/HelldiversMini` 更新原骨架上的关键帧。
6. Unity 菜单执行环境资产、任务地标、人物动画 Prepare，或批量调用 `MiniHelldivers.Editor.MaterialPipelineValidation.CaptureKit`。

## 动作整合

Blender 与运行时脚 IK 使用一致的支撑相位；前向步行/跑步支撑占比为 0.46/0.32，侧移为 0.24/0.18。脚掌中段保持平稳，前后分别过渡脚跟着地和脚尖离地。现有 Animator 方向混合、动作层、Animation Rigging 托枪约束及地面探测继续使用；持枪接触点由最终 IK 校正。飞扑、蹲姿、匍匐、换弹和投掷仍保留原动作链。

本轮是现有资源的程序材质与动画细修，没有使用 Painter，也没有引入新的商店资产或改变敌人骨架。
