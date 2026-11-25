"""Run both four-process Windows LAN art stress cases against the development build."""
import argparse
from pathlib import Path
import re
import subprocess
import time


def read(path):
    return path.read_text(encoding='utf-8', errors='replace') if path.exists() else ''


def validate(exe, report, port, bots):
    report.mkdir(parents=True, exist_ok=False)
    children = []
    try:
        for index in range(4):
            name = 'host' if not index else f'client-{index}'
            log = report/(name+'.log')
            flags = ['-force-d3d11'] if not index else ['-nographics']
            role = ['-lanSmokeClient'] if index else ['-lanSmokeHost', '-lanArtStress', *(['-lanBots'] if bots else [])]
            args = [str(exe), '-batchmode', *flags, '-screen-width', '1280', '-screen-height', '720',
                    '-screen-fullscreen', '0', '-job-worker-count', '3', '-logFile', str(log),
                    '-lanPort', str(port), '-lanSize', '4', *role]
            children.append((name, subprocess.Popen(args, cwd=exe.parent, creationflags=subprocess.CREATE_NO_WINDOW), log))
            time.sleep(1.3 if not index else .17)
        end = time.monotonic()+175
        while time.monotonic() < end:
            for name, child, log in children:
                text = read(log)
                if child.poll() not in (None, 0) or 'LAN_TEST_FAIL' in text or 'Exception:' in text:
                    raise RuntimeError(f'{name} failed; see {log}\n{text[-2100:]}')
            if all(child.poll() == 0 for _, child, _ in children):
                break
            time.sleep(.5)
        else:
            raise TimeoutError(str(report))
        hashes = set()
        for name, _, path in children:
            text = read(path)
            role = 'host' if name == 'host' else 'client'
            assert f'LAN_TEST_PASS role={role} count=4' in text, path
            hashes.add(re.search(r'LAN_TEST_LAYOUT .*hash=(\S+)', text)[1])
        assert len(hashes) == 1, hashes
        sample = re.search(r'LAN_ART_STRESS[^\r\n]+', read(children[0][2]))
        assert sample, children[0][2]
        print(sample[0]+' mapLayout='+hashes.pop()+' result=PASS', flush=True)
    finally:
        for _, child, _ in children:
            if child.poll() is None:
                child.terminate()
                child.wait(timeout=10)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--port', type=int, default=48115)
    parser.add_argument('--faction', choices=['bugs','bots','both'], default='both')
    args=parser.parse_args()
    root=Path(__file__).resolve().parents[1]
    exe=root/'Releases/LanSmoke/MiniHelldivers-Lan.exe'
    factions=['bugs','bots'] if args.faction=='both' else [args.faction]
    for index, faction in enumerate(factions):
        port=args.port+index
        validate(exe, root/f'Releases/ArtReview/LAN-{faction}-{port}', port, faction=='bots')


if __name__ == '__main__':
    main()
