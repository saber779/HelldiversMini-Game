"""Run the combat evolution checks and Windows build in separate sequential Unity sessions."""
from pathlib import Path
import json
import subprocess
import sys
import time

root = Path(__file__).resolve().parents[1]
cases = [
    ('EncounterRhythmValidation.Run', 'ENCOUNTER_RHYTHM_PASS', False),
    ('WeaponHandlingValidation.Run', 'WEAPON_HANDLING_PASS', False),
    ('EnemySupportValidation.Run', 'ENEMY_SUPPORT_PASS', False),
    ('UiMaterialValidation.Run', 'UI_MATERIAL_PASS', False),
    ('ShootingPresentationValidation.Run', 'SHOOTING_PRESENTATION_PASS', False),
    ('CombatFeedbackValidation.Run', 'COMBAT_FEEDBACK_PASS', False),
    ('PlayerLocomotionValidation.Run', 'PLAYER_LOCOMOTION_PASS', False),
    ('PlayerLiveAnimationValidation.Run', 'PLAYER_LIVE_ANIMATION_PASS', False),
    ('EnemyLiveAnimationValidation.Run', 'ENEMY_LIVE_ANIMATION_PASS', False),
    ('EnemyIntegrityValidation.Run', 'ENEMY_INTEGRITY_PASS', False),
    ('EnemyTacticsPerformanceValidation.Run', 'ENEMY_TACTICS_PERFORMANCE_PASS', False),
    ('SixUpgradesEnemyValidation.Run', 'SIX_UPGRADES_ENEMY_PASS', False),
    ('FrontierOperationValidation.Run', 'FRONTIER_OPERATION_PASS', False),
    ('DeploymentFlowValidation.Run', 'DEPLOYMENT_FLOW_PASS', False),
    ('DeploymentPerformanceValidation.Run', 'DEPLOYMENT_PERFORMANCE_PASS', False),
    ('ProjectValidator.BuildWindows', 'Build Successful', True),
]
requested = sys.argv[1:]
if requested:
    unknown = set(requested) - {method.split('.')[0] for method, _, _ in cases}
    if unknown:
        raise SystemExit('Unknown checks: ' + str(unknown))
    cases = [case for case in cases if case[0].split('.')[0] in requested]
startup = subprocess.STARTUPINFO()
startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
startup.wShowWindow = 0
report_path = root / 'Art/CombatEvolution/Validation.json'
report = json.loads(report_path.read_text(encoding='utf8')) if report_path.exists() else {}
for method, marker, quit_on_done in cases:
    log = root / ('UnityCombatEvolution_' + method.split('.')[0] + '_20261027.log')
    command = ['D:/2022.3.62f3c1/Editor/Unity.exe', '-batchmode', '-projectPath', str(root),
               '-executeMethod', 'MiniHelldivers.Editor.' + method, '-logFile', str(log)]
    if quit_on_done:
        command.append('-quit')
    print('UNITY_CHECK_START ' + method, flush=True)
    start = time.monotonic()
    result = subprocess.run(command, startupinfo=startup, timeout=900)
    contents = log.read_text(encoding='utf8', errors='replace')
    evidence = [line for line in contents.splitlines()
                if any(word in line for word in ('_PASS', '_FAIL', 'error CS', 'Shader error', 'Build Successful'))]
    for line in evidence:
        print(line, flush=True)
    passed = result.returncode == 0 and marker in contents
    report[method] = {'passed': passed, 'seconds': round(time.monotonic() - start, 1),
                      'log': log.name, 'evidence': evidence}
    report_path.parent.mkdir(parents=True, exist_ok=True)
    report_path.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding='utf8')
    if not passed:
        raise SystemExit(f'UNITY_CHECK_FAILED {method} exit={result.returncode} log={log}')
    print(f'UNITY_CHECK_OK {method} seconds={report[method]["seconds"]}', flush=True)
print('COMBAT_EVOLUTION_SUITE_PASS', flush=True)
