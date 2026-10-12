# 阵营战场场景

以 Helldivers 2 的荒野、虫族侵蚀和机器人占领区为氛围参考，为此项目制作的新环境模型。源文件由本机 Blender 生成，每个 `.blend` 保留独立组件，Unity 使用规范化为米制 Y 轴向上的静态合批网格。

## 场景组合

两张 780 米地图各布置 36 处场景，每次部署随机选择位置、朝向与小物件分布，并保留大片开放地带。任务外围还有额外点缀；虫巢/工厂主体、入口、产兵出口、撤离区和已选落点保留空间。

| 虫族地图 | 主要元素 |
| --- | --- |
| 孵化地 | 有机甲壳尖塔、带缝线虫卵、酸液排气口、废弃虫洞边缘 |
| 骨骸沟地 | 肋骨化石、玄武岩柱、坍塌虫洞与残留虫卵 |
| 侵蚀岩拱地带 | 可穿行岩拱、分层岩柱、散落骨骸 |
| 被侵占殖民地 | 残墙、露出的钢筋、货柜、有机侵蚀和设备残留 |
| 坠机地 | 破损运输机、弯折天线、散落货箱与油桶 |
| 被侵占勘探营地 | 发电设备、坏损通讯设施、货柜与甲壳生长 |

| 机器人地图 | 主要元素 |
| --- | --- |
| 补给站 | 带波纹板和锁杆的货柜、加固货箱、油桶、发电机 |
| 战壕阵地 | 两侧支护和低木板地面、沙袋、拒马，保留进出口 |
| 通讯前哨 | 桁架雷达塔、接收天线、供电设备和混凝土掩体 |
| 工业管线场 | 带法兰/阀门/支架的管线、热交换设备、油桶和仓储 |
| 装甲残骸地 | 烧毁坦克、破损履带和炮管、散落军用设备 |
| 加固废墟 | 断裂观察塔、混凝土残墙、战壕和沙袋阵地 |

新增 22 种资源：`ChitinSpire`、`EggClutch`、`BileVent`、`RibFossil`、`RockArch`、`BasaltColumn`、`BurrowRim`、`ColonialRuin`、`BrokenAntenna`、`SupplyCrate`、`FuelBarrels`、`SandbagWall`、`ConcreteBarrier`、`TankWreck`、`DropshipWreck`、`RadarMast`、`PipeManifold`、`Generator`、`TrenchWall`、`SteelHedgehog`、`RuinedTower`、`CargoContainer`。

PBR 图集按金属、涂装、混凝土、甲壳和有机组织划分，包含磨损、锈蚀、孔隙、法线、金属度/光滑度及少量红色灯光的自发光遮罩。少量区域有低密度蒸汽/余烟。地表烧灼与污迹按可见地面实际三角形贴合；新断崖遮住地图边缘原先突兀的长条方墙，并连接远景山体。

## 性能与编辑

- 每种模型三档 LOD，每处场景把所有模型合并为一个共享材质绘制批次；新增场景最低档几何约为近档的 14–15%。小型点缀不添加碰撞，主要掩体与结构具有贴地的静态网格碰撞。
- 低处顶点随地面坡度调整，碰撞模型也执行相同的贴地处理。岩拱保持真实开口，战壕支护之间留有通路。废弃虫洞为封闭的装饰凹迹，不新增掉落洞。
- 新模型在部署界面异步预加载，场景生成按物件与 LOD 分步执行；任务结束会释放合并网格及碰撞网格，源网格/材质继续共享。
- 原有随机方块遗迹由 180 次尝试减至 75 次，为更丰富的场景组合腾出空间。虫巢/工厂仍是原有任务目标与刷怪来源；新废墟、油桶、雷达塔和载具是场景与掩体，不新增任务或可召唤物资。

制作脚本：`Tools/Blender/create_battlefield_surfaces.py`、`Tools/Blender/create_battlefield.py`。前者用工作区 Python 生成图集，后者使用 Blender 后台生成模型。两者只重建本目录的新资产。手工修改后应另存源文件，避免被生成脚本覆盖。

FBX 位于 `Assets/Art/Battlefield/Source/`，Unity 菜单 **MiniHelldivers → Art → Prepare Battlefield Models** 提取共享静态网格与材质；保持各资源名称和 `_LOD0/1/2` 后缀即可。

## 验证与预览

专项入口：`MiniHelldivers.Editor.BattlefieldArtValidation.Run`。覆盖 22 模型/66 网格、三档简化、单位轴向/UV/PBR、两阵营场景多样性、真实碰撞、任务和水域留白、地表三角形贴合、玩家/机器人战壕通行、岩拱开口、重新部署随机性与网格销毁。

实机预览位于 `Previews/Live/`，两张总览为 `Terminids_BattlefieldOverview.jpg`、`Automatons_BattlefieldOverview.jpg`，另有每个场景组合的独立画面。
