"""Run the expedition regression and Windows build serially in Unity."""
from pathlib import Path
import json
import subprocess
import sys
import time
import atexit
from preserve_expedition_archive import snapshot, restore

root = Path(__file__).resolve().parents[1]
folder = root / 'Art/Expedition'
folder.mkdir(parents=True, exist_ok=True)
cases = [
    ('ProjectValidator.SetupProject', 'project setup completed', True),
    ('ExpeditionValidation.Run', 'EXPEDITION_LIVE_PASS', False),
    ('EliteFieldValidation.Run', 'ELITE_FIELD_LIVE_PASS', False),
    ('UnifiedPolishValidation.Run', 'UNIFIED_POLISH_LIVE_PASS', False),
    ('DeploymentFlowValidation.Run', 'DEPLOYMENT_FLOW_PASS', False),
    ('PlayerLiveAnimationValidation.Run', 'PLAYER_LIVE_ANIMATION_PASS', False),
    ('PlayerLocomotionValidation.Run', 'PLAYER_LOCOMOTION_PASS', False),
    ('EnemyIntegrityValidation.Run', 'ENEMY_INTEGRITY_PASS', False),
    ('EnemySupportValidation.Run', 'ENEMY_SUPPORT_PASS', False),
    ('EnemyTacticsPerformanceValidation.Run', 'ENEMY_TACTICS_PERFORMANCE_PASS', False),
    ('ShootingPresentationValidation.Run', 'SHOOTING_PRESENTATION_PASS', False),
    ('WorldPolishValidation.Run', 'POLISH_TEST_PASS', False),
    ('FrontierOperationValidation.Run', 'FRONTIER_OPERATION_PASS', False),
    ('DeploymentPerformanceValidation.Run', 'DEPLOYMENT_PERFORMANCE_PASS', False),
    ('ProjectValidator.BuildWindows', 'Build Successful', True),
]
if sys.argv[1:]:
    selected = set(sys.argv[1:])
    unknown = selected - {c[0] for c in cases} - {c[0].split('.')[0] for c in cases}
    if unknown:
        raise SystemExit('Unknown checks: ' + str(unknown))
    cases = [c for c in cases if c[0] in selected or c[0].split('.')[0] in selected]
startup = subprocess.STARTUPINFO()
startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
startup.wShowWindow = 0
report_path = folder / 'Validation.json'
report = json.loads(report_path.read_text(encoding='utf8')) if report_path.exists() else {}
saved_archive = snapshot()
atexit.register(restore, saved_archive)
for method, marker, quit_on_done in cases:
    log = root / ('UnityExpedition_' + method.replace('.', '_') + '_20261111.log')
    command = ['D:/2022.3.62f3c1/Editor/Unity.exe', '-batchmode', '-projectPath', str(root),
               '-executeMethod', 'MiniHelldivers.Editor.' + method, '-logFile', str(log)]
    if quit_on_done:
        command.append('-quit')
    print('UNITY_CHECK_START ' + method, flush=True)
    start = time.monotonic()
    result = subprocess.run(command, startupinfo=startup, timeout=1200)
    text = log.read_text(encoding='utf8', errors='replace')
    evidence = [line for line in text.splitlines() if any(x in line for x in ('_PASS', '_FAIL', 'error CS', 'Shader error', marker))]
    for line in evidence:
        print(line, flush=True)
    passed = result.returncode == 0 and marker in text and 'error CS' not in text
    report[method] = dict(passed=passed, seconds=round(time.monotonic()-start, 1), log=log.name, evidence=evidence)
    report_path.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf8')
    if not passed:
        raise SystemExit('UNITY_CHECK_FAILED ' + method + ' exit=' + str(result.returncode))
    print('UNITY_CHECK_OK ' + method, flush=True)
print('EXPEDITION_SUITE_PASS', flush=True)
