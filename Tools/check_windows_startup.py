"""Launch only our newly built player, inspect its startup log, then close it."""
from pathlib import Path
import subprocess, time, re, argparse

root=Path(__file__).resolve().parents[1]
exe=root/'Builds/Windows/MiniHelldivers.exe'
parser=argparse.ArgumentParser()
parser.add_argument('--log', default='WindowsCombatAtmosphereStartup20261025.log')
args=parser.parse_args()
log=root/args.log
startup=subprocess.STARTUPINFO();startup.dwFlags|=subprocess.STARTF_USESHOWWINDOW;startup.wShowWindow=0
process=subprocess.Popen([str(exe),'-screen-width','1280','-screen-height','720','-screen-fullscreen','0',
    '-logFile',str(log)],cwd=exe.parent,startupinfo=startup)
try:
    time.sleep(12)
    if process.poll() is not None:raise SystemExit(f'WINDOWS_STARTUP_FAIL earlyExit={process.returncode}')
    contents=log.read_text(encoding='utf-8',errors='replace')
    errors=re.findall(r'^.*(?:Exception:|Shader error|Crash!!!|Fatal error|Could not load).*$',contents,re.MULTILINE)
    if errors:raise SystemExit('WINDOWS_STARTUP_FAIL '+ '\n'.join(errors))
    if 'Initialize engine version' not in contents or 'GfxDevice' not in contents:
        raise SystemExit('WINDOWS_STARTUP_FAIL engine/graphics startup missing')
    print('WINDOWS_STARTUP_PASS actualPlayer=12s engineAndGraphics=INITIALIZED exceptions=0')
finally:
    if process.poll() is None:
        process.terminate()
        try:process.wait(timeout=10)
        except subprocess.TimeoutExpired:process.kill();process.wait(timeout=10)
