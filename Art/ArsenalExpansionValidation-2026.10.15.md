# 装备扩展与模型精修

## 新增内容

| 类别 | 新增五种 | 行为差异 |
| --- | --- | --- |
| 主武器 | Breaker、Slugger、Adjudicator、Sickle、Eruptor | 自动霰弹、独头弹、中甲战斗步枪、低后坐激光脉冲、低射速爆破步枪 |
| 三号位战术武器 | Stalwart、EAT-17、Spear、Quasar、Airburst | 轻机枪、无备用弹反坦克、锁定后制导、1.4 秒蓄能与取消、32 米定距空爆 |
| 火力支援 | 飞鹰集束轰炸、110 mm 火箭巢、轨道空爆、毒气打击、步进弹幕 | 宽面密集投弹、搜索重甲集中打击、三轮高空爆炸、持续毒气、沿投掷方向推进的弹幕 |

共 9 把主武器、4 把副武器、16 把战术武器、11 项火力支援。各类分组分页，战术武器需空投领取后使用三号位；重新领取武器仓补满该战术武器的弹匣和备用弹，修复旧逻辑只切换而不补弹的问题。

Spear 在 8–180 米内沿准星锁定无遮挡中甲/重甲目标，未锁定不扣弹；发射后跟随移动目标。Quasar 松开开火取消蓄能，完成蓄能才发射，每发冷却 5 秒，使用可更换电池。Airburst 飞行 32 米空爆，遇实体提前引爆。单发武器沿实际中心准星飞行，霰弹单独保留弹丸锥形分布。参数为本项目调校，未声称逐项复现商业游戏内部参数。

## 模型与呈现

- 精修 29 把武器：接缝、紧固件、选择杆、防滑、瞄具、散热、动力线和识别细节；新增 10 把武器各有轮廓差异。独立弹匣、枪机、枪口及双手握点继续接入现有动画。
- 武器使用共享 2048 分辨率颜色、法线和金属度/光滑度贴图。每把枪增加两级 LOD，远景枪身约为近景的 32%，弹匣和枪机继续独立运动。
- 精修战士虫、猎手、机器人步兵、毁灭者的节段肌腱、液压活塞与关节销；保留骨骼静止姿态、已有动作和两级 LOD。20 类怪物继续支持部位破坏。
- 保留用户提供的东海帝王角色。根据实际臂长修正托枪位置：瞄准时支撑手误差从约 11.5 厘米降至约 3 毫米；为稳定瞄准增加 2 厘米以内的回归门限。
- 支援飞机改用 Blender 制作的后掠翼、双发动机、尾翼、挂架与座舱模型，投弹使用带尾翼和识别环的模型。
- 毒气和燃烧区域使用透明粒子代替高亮实心圆盘。新增 10 个原创合成武器音效；与试玩任务合计 65 个单声道效果及 3 条立体声音乐。

模型报告：`ArsenalExpansion/Models.asset.json`、`ArsenalExpansion/SupportModels.asset.json`；实际 Blender 预览拼图：`ArsenalExpansion/ArsenalOverview.jpg`；配装截图：`ArsenalExpansion/Live/`。可编辑武器源位于 `Art/Weapons/`，支援源位于 `Art/ArsenalExpansion/`。

## 已通过的验证

| 范围 | 验证 | 日志 |
| --- | --- | --- |
| 新装备 | 29 把导入武器、LOD 降面、指令无完整前缀冲突、实际开火/装填、蓄能取消、制导跟随移动目标、无碰撞空爆伤害、5 类实际武器仓降落领取及补弹、5 类实际落弹拆巢、持续毒气伤害、退出清理 | UnityArsenalFinalVisual.log |
| 角色与持枪 | 3940 帧，29 把武器，运行时蒙皮、托枪接触、换弹、移动中换弹、投掷、跳跃、飞扑及恢复；支撑手误差约 0.00309 米，无渲染时姿态覆盖 | UnityArsenalPlayerHandsFinal.log |
| 怪物完整性 | 20 类、80 个动作，骨骼长度、有限顶点、近身轨迹、实际部位射线、武器失效、破甲及死亡清理 | UnityArsenalEnemyIntegrity.log |
| 怪物动画 | 20 类实际蒙皮运动、渲染后无姿态覆盖、死亡与动画图释放 | UnityArsenalEnemyLive.log |
| 战斗声音 | 两阵营全部声音可解码、实际开火/换弹、材质命中、暂停、音频优先级、弹痕及爆炸池上限 | UnityArsenalFeedback.log |
| 设置与地图 | 两阵营、设置持久化、地图、武器仓图标及生命周期；非 batchmode 截图已查看 | UnityArsenalInterfaceFinal.log |
| 原有任务 | 原有五类任务、两阵营、可破坏掩体、死亡进度与撤离 | UnityArsenalOriginalMissions.log |
| 人口与投掷 | 两阵营共享存活上限、实际投掷手部释放、旧支援效果、16 把战术武器槽位与高人口清理 | UnityArsenalBalance.log |
| 最终试玩任务 | 最终程序集下再次验证 5556 帧任务链、实际增援、雷达、上传/撤离死亡重部署及完成退出 | UnityArsenalFrontierFinal.log |
| 基础玩法 | 地形、角色、飞扑、装甲、泰坦、投掷物、武器返回与空袭信标 | UnityArsenalSmoke.log |
| Windows 构建 | Build Successful，已更新游戏程序集 | UnityArsenalBuildFinal.log |
| 独立程序启动 | 运行 12 秒、D3D11、进程响应正常，未记录脚本异常；不包含真人战斗与音频听感验收 | UnityArsenalPlayerStartup.log |

## 交付

- 本地程序：`Builds/Windows/MiniHelldivers.exe`。
- 完整 Windows 包：`Releases/HelldiversMini-Windows-x64-2026.10.15-arsenal.zip`，145 个文件，114,250,122 字节，必需运行文件和 ZIP CRC 验证通过。
- SHA256：`ead2467787bc4a7d61d0a2fb1a3b3c84c7e73c701b9ec287163d7b55e56907bc`。
- 旧的 `2026.10.14.zip` 保留，校验文件未更改；本轮没有提交 Git 或发布 GitHub。
- `git diff --check` 通过；生成控制器只清理了空值后的空格，未改变动画含义。

自动验证不等同于真人整局体验和音频听感验收。试玩预计时长与状态流程测试的限制详见 `FrontierValidation-2026.10.15.md`。本轮没有发布到 GitHub。
