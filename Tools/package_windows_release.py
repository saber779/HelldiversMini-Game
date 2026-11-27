"""Package the complete Unity Windows player, excluding developer-only output."""
from pathlib import Path
import argparse
import hashlib
import zipfile


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--version", default="2026.10.12")
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[1]
    build = root / "Builds" / "Windows"
    required = [
        "MiniHelldivers.exe", "UnityPlayer.dll",
        "MiniHelldivers_Data/globalgamemanagers",
        "MiniHelldivers_Data/Managed/Assembly-CSharp.dll",
        "MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll",
    ]
    for name in required:
        if not (build / name).is_file():
            raise SystemExit(f"Incomplete Windows build: {name}")
    output = root / "Releases"
    output.mkdir(exist_ok=True)
    archive = output / f"HelldiversMini-Windows-x64-{args.version}.zip"
    files = [p for p in sorted(build.rglob("*")) if p.is_file()
             and not any("DoNotShip" in part or "BackUpThisFolder" in part for part in p.parts)
             and p.suffix.lower() not in {".pdb", ".log"}]
    instructions = """Mini Helldivers — Windows x64

解压整个 HelldiversMini 文件夹后，双击 MiniHelldivers.exe。
请保留 MiniHelldivers_Data、MonoBleedingEdge 和 UnityPlayer.dll，不能只复制 exe。
无需安装 Unity 或 Blender。

局域网联机：玩家使用同一游戏版本、连接同一路由器或同一 Radmin VPN 网络。房主在主菜单创建房间，队友输入对应的房主 IPv4 地址。
队员各自选择落点和配装，确认后由房主部署。开启“允许中途加入”后，房主可以独自出发，队友也可在任务途中加入。房间最多 4 人。
掉线会自动重试；主动断开可在 ESC 选“返回联机大厅（保留状态）”，再点“返回上次对局”。断线名额保留约 2 分钟，且血量、护甲和弹药不会因重连而补满。

2026.11.27 战斗精修：更新九类机器人的装甲和轮廓、29 把武器的近景模型；射击时手腕、肩膀和武器按枪种产生不同动作，支持可动套筒和泵动护木。

WASD 移动；Shift 奔跑；鼠标左键开火；右键瞄准；R 换弹；1/2/3 切换武器。
Z 飞扑；C 蹲姿；X 匍匐；M 全图；E 交互；Ctrl + WASD 输入战备指令。
主菜单“设置”或 ESC → 设置：更改音量、灵敏度、按键，以及蹲姿/匍匐的按住或切换模式。
ESC → 设置 → 按键讲解：查看新兵操作手册，滚轮浏览；说明会同步显示你修改后的按键。
“显示”页可选择窗口大小 / 渲染分辨率，切换窗口与无边框全屏；自动保存，窗口也支持拖动边框调整。
全屏界面随分辨率放大，“显示”页可进一步调节界面大小。火力支援默认空槽，点击查看后自行装入，可携带 0–4 项。
部署流程：选择任务 → 选择落地点 → 配装 → 确认部署。返回上一步会保留已选内容。
配置分为主副武器、战术武器、火力支援三页；战术武器仓降落后会在地图上显示蓝色“武”标记。

主菜单“推荐试玩：边境清剿”提供一条完整任务链：回收情报 → 清除两处标记据点 → 上传防守 → 呼叫并守住撤离区。
预计游玩 10–15 分钟；可选雷达将侦测范围提高至 125 米，并将撤离等待从 90 秒缩短至 70 秒。
M 地图虚线表示任务顺序，请根据实际水域和地形选择行进路线。
独立任务页还可选择五类行动：摧毁据点、数据回收、上传防守、区域采样、无人机护送。
主武器 9 种、战术武器 16 种、火力支援 11 种；鼠标放在列表上，用滚轮连续浏览，右侧保留详细介绍。
新主武器：Breaker、Slugger、Adjudicator、Sickle、Eruptor。
新战术武器：Stalwart、EAT-17、Spear、Quasar、Airburst；均需呼叫武器仓领取，使用三号位。
Spear 需要瞄准 8–180 米内无遮挡的中甲/重甲目标；Quasar 按住开火 1.4 秒蓄能，松手取消。
空爆火箭在前方 32 米引爆（碰撞可提前引爆）；Eruptor 和反坦克武器可破坏据点。
新火力支援：集束轰炸、110 mm 火箭巢、轨道空爆、毒气打击、步进弹幕；部署前最多选择四项。
角色死亡后可重新部署，已完成任务进度会保留。
蹲姿和匍匐可以降低开火后坐力；武器卡片会显示有效射程，超过有效射程后部分武器伤害逐渐下降。
留意敌人的攻击前摇和冲撞方向提示，可以侧移躲避，或利用实体障碍物掩护。

2026.10.24 场景与动作精修：两张地图各有四片高大密林，巨树约 28–42 米，配有中层树冠、林下植被和弯曲通道；部分树林位于平缓林谷。
人物起停、转身、换弹与托枪惯性已调整；20 类敌人的骨骼动作继续细修，保留断肢、破甲和弱点机制。
2026.10.25 战斗与氛围：命中提示区分黄色命中、灰色装甲受阻、青色破甲和红色击杀；不同材质有独立碎屑、火花、体液与音效。
虫族使用偏暖自然光，机器人使用偏冷工业光；统一雾色、天空和实际生效的后处理，改善林下辨识度及接地阴影。
优化密集交火的特效开销与死亡表现，减少确认部署后的停顿。
2026.10.25 林地与据点：新增落叶、苔藓、蕨类、裸露树根和中空倒木；工厂增加附属车间与装卸物资，虫巢增加卵群和甲壳拱架，摧毁后留下残骸。
敌人会根据朝向和遮挡逐渐确认玩家，附近敌人的黄色问号表示警觉或调查；匍匐、蹲姿更难被发现，枪声会引来调查。
丢失视线后，敌人会前往最后看见的位置搜索；角色侧移、反向移动与敌人攻击收势继续细修。
2026.10.27 部署与角色：任务独立选择，装备与支援改为滚轮浏览，设置新增窗口尺寸与显示模式。
虫族甲片、复眼、外壳轮廓与机器人装甲连接细节继续细化，调整粗糙度、污渍与细节法线，减轻塑料感。
玩家保留原角色造型，细分服装、皮肤、头发和饰边的材质表现。
2026.10.27 战斗体验：附近普通增援先给方向预警，清敌、完成目标和长时间交火后安排短暂休整；撤离阶段仍保持压力。
各类枪械区分回正速度与视觉重量，机枪近失弹可短暂压制无遮挡的远程敌人；增加空仓和机械循环声音。
敌人会短时保护呼援者、掩护远程单位，护卫有对应骨骼姿态；贴近玩家时优先应战。
战士虫和机器人步兵重做部分轮廓与连接细节，使用独立 UV 及五类专用材质贴图；继续优化举放枪与动作收势。
2026.10.30 界面与近景：修正全屏界面比例，火力支援全部手选；新增手枪、重武器各自的携枪、瞄准与换弹动作。
战士虫补充侧腹甲、关节膜与口器连接，机器人补充液压、通风和装甲固定结构；两种样板增加细分表面烘焙法线。
远程攻击显示渐进蓄势与受压制姿态；土壤、岩石和树皮增加原生 2K 近景微表面法线，并随距离淡出。
2026.11.03 模型与动作：细化枪口内壁、瞄具刻度、敌人关节连接、装甲与甲壳轮廓，分开织物、甲壳和金属细节；继续保留原角色造型。
举放枪、换弹、投掷与敌人攻击采用连续速度的权重过渡，收势按原片段速度播放；修复零时间步长下的动作更新。
岩石加入断裂面与风化，潮湿地表高光增加变化；水岸按实际地面三角形裁切，减少岸边穿插。
2026.11.10 大型敌人与战场变化：冲锋虫、泰坦、喷吐虫、重型机甲和坦克使用独立 UV、专属 2K 贴图及细分高模法线烘焙，重做五段攻击和三段冲锋动作。
被障碍阻挡的敌人会请求带体型判断的渐进路径搜索，小怪可过的窄口，大型单位会绕行；掩体破坏后重算路线，机器人交替探身并在受压制时退回。
行动中随机出现三种可选事件：遗失补给箱（补满弹药和急救针）、失联侦察中继（侦察半径增加25米，持续150秒）、敌军追踪信标（增援暂缓25秒）。
地图上用“补 / 讯 / 截”表示可选事件，靠近后按住交互键操作；不会增加主线目标或额外生成敌人，死亡重部署保留事件进度。
2026.11.11 侦察与现场改装：140米内持续瞄准据点2.5秒，或在外围节点按住交互键2秒读取情报；按M选择正面、隐蔽或断供路线，地图不会暂停战斗。
外围“断”节点按住交互键6秒破坏，停止该据点增援，55米内守卫侦察变慢且不能呼援；主建筑仍需爆炸物摧毁。
“材”为回收物，“遗”为阵亡物资，“改”为现场工作台。材料共用80格容量；靠近按住交互键拾取，溢出部分保留。
死亡掉落一半携带物资，重新部署后可取回；任务、侦察、断供和组件保留。物资箱、精英、据点与任务可获得合金、甲壳、核心和样本。
到工作台按交互键打开，四类组件最多同时装两项；每项有收益和代价，拆除不退材料，下一局清空。
反冲稳定器：后坐-22%、换弹耗时+12%；甲壳衬层：直接伤害-15%、冲刺体力消耗+12%。
侦察背包：雷达半径+20米、移动速度-5%；快速装填：换弹耗时-20%、后坐+10%。
ESC可请求提前撤离：确认后输入随机撤离手势，投出信标，在35米内等25秒，再靠近按住交互键3秒登舰。
未完成主线撤离仅保留各项携带材料60%（向下取整），不算胜利；正常完成主线带回100%。地上的材料不会自动带回。
回收成果保存在本机仓库，主菜单和结算页可查看；本局改装消耗携带材料，暂未加入局外科技树。
"""
    with zipfile.ZipFile(archive, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as package:
        for path in files:
            package.write(path, "HelldiversMini/" + path.relative_to(build).as_posix())
        package.writestr("HelldiversMini/游玩说明.txt", instructions.encode("utf-8-sig"))
    with zipfile.ZipFile(archive) as package:
        bad = package.testzip()
        if bad:
            raise SystemExit(f"Archive verification failed: {bad}")
        for name in required:
            if "HelldiversMini/" + name not in package.namelist():
                raise SystemExit(f"Required player file missing in archive: {name}")
    with archive.open("rb") as stream:
        digest = hashlib.file_digest(stream, "sha256").hexdigest()
    checksum = archive.with_suffix(".zip.sha256")
    checksum.write_text(f"{digest}  {archive.name}\n", encoding="utf-8")
    print(f"ARCHIVE_VERIFIED files={len(files)+1} bytes={archive.stat().st_size}")
    print(archive)
    print(f"SHA256 {digest}")


if __name__ == "__main__":
    main()
