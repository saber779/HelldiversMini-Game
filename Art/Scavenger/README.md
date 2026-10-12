# 基础虫族小怪：六足拾荒虫

当前增强版为 `Scavenger_Skeletal.blend`，保留 28 根骨骼和独立可编辑部件，并新增待机（Idle）、移动（Walk）、攻击（Attack）、呼援（Call）四段动作。原始 `Scavenger.blend` 保留，包含 79 个按部位命名的网格及 Idle / Crawl / Bite 三段原始动作。

## 在 Blender 中查看

- 默认是展示相机视角；鼠标中键旋转，滚轮缩放。小键盘 0 切换相机视角，小键盘 1 / 3 / 7 查看正面、侧面、顶面。
- 右上角集合 `01 - Editable anatomy` 保存独立甲壳、腿、眼睛、触角和下颚，选中对应部件后可继续编辑。
- 选中 `Scavenger_Rig`，切换到姿态模式调整骨骼。切换到“动画”工作区，在“动作编辑器”中选择动作，按空格播放；增强版为 Idle / Walk / Attack / Call，原版为 Idle / Crawl / Bite。
- `02 - Game export (LOD0 / LOD1)` 保存隐藏的游戏导出网格；`03 - Presentation studio (not exported)` 是灯光、相机和地面。
- 所有贴图已打包到 `.blend`，移动源文件后仍可正常显示。

## 游戏资产

`Assets/Resources/Enemies/Scavenger/` 内包含 FBX、三张 1024 像素贴图和 Unity URP 材质。近处模型约 1.43 万三角面，远处约 4000 三角面，两级网格均蒙皮并共用一个材质。其余 19 类怪物使用 `Assets/Resources/Enemies/Roster/` 内的独立模型。

游戏在导出骨骼上混合四段上半身动作，胸腹、头部、下颚、触角同步变化，随后执行按位移驱动的六足步态和地面 IK。咬击按实际伤害时机蓄力、夹合、收势，静止时脚保持落地；原始 FBX 中的三段动作继续保留。头部碰撞盒跟随头骨，死亡时骨骼收拢并倒地，按原有时限清理尸体与动画资源，多个敌人共用的模型资源不会被销毁。

## 重建资产

在项目根目录执行（重新生成会覆盖本目录模型及 Unity 导出；手工改模后先另存副本）：

```powershell
& 'D:\Blender\blender.exe' --background --python-exit-code 1 --python Tools/Blender/create_scavenger.py -- --project (Get-Location).Path
```

Unity 菜单 `MiniHelldivers > Art > Prepare Scavenger Asset` 更新导入和材质。命令行验证入口为 `MiniHelldivers.Editor.ScavengerAssetValidation.Run`；独立尸体清理测试入口为 `MiniHelldivers.Editor.WorldPolishValidation.RunCorpseCleanupTest`。

增强版骨骼重建、动画导入、跨帧验证说明见 `Art/Enemies/README.md`。

`Previews/` 中保存多个视角及动作渲染。这是可用于游戏的基础小怪第一版，后续可以在同一骨架上继续雕刻甲壳、细化贴图和手工调整动作。
