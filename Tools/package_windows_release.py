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

WASD 移动；Shift 奔跑；鼠标左键开火；右键瞄准；R 换弹；1/2/3 切换武器。
Z 飞扑；C 蹲姿；X 匍匐；M 全图；E 交互；Ctrl + WASD 输入战备指令。
蹲姿与匍匐可在菜单切换为按住或切换模式。

配装时可选择五类行动：摧毁据点、数据回收、上传防守、区域采样、无人机护送。
角色死亡后可重新部署，已完成任务进度会保留。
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
