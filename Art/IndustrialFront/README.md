# 工业前线美术制作记录

工厂及六种代表性道具使用原模型的中、远景级别和碰撞资源；近景网格已重新烘入 Unity 的 Resources。六个机器人区域和工厂外道路的地表图形使用合并网格，采样实际地表高度，并裁去涉水位置。布置只在机器人地图启用，不读取任务随机数。

九种虫的近景 FBX 额外使用一个甲壳材质槽，远景仍为原来的单材质网格。近景细节跟随原骨骼；部位断裂时新网格和碎片均保留各自的 UV 与材质槽。沿用原始骨架及动画资源，新增细节面不扩大受击盒。

## 可复现流程

1. 在仓库根目录执行 `blender -b --python-exit-code 1 --python Tools/Blender/refine_industrial_front.py -- <仓库绝对路径>`。脚本从仓库已有 Blender 源重新生成游戏 FBX、面数记录及本目录的可编辑 `.blend`。生成的 `.blend` 含重复的贴图和原始网格，留在本地即可，不需要同源文件一起上传。
2. Unity 运行 `MiniHelldivers.Editor.IndustrialFrontValidation.Bake`，烘焙七套场景近景模型并检查九种虫的 FBX 和材质。运行 `MiniHelldivers.Editor.IndustrialFrontValidation.Run`，用固定种子部署两个阵营，验证步态与攻击姿势、九种敌人部位破坏的材质、六种工业地表和工厂入口，并导出截图。
3. Unity 运行 `MiniHelldivers.LanBuildValidation.BuildWindowsSmoke` 后执行 `python Tools/validate_art_lan.py`，用同机四进程测试两派联机与布局一致性。
