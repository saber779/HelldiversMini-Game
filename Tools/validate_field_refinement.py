"""Validate the field kit, enemy perception, animation and complete mission flow."""
from pathlib import Path
import subprocess
import sys
import time

root = Path(__file__).resolve().parents[1]
cases = [
    ("FieldRefinementValidation.Run", "FIELD_REFINEMENT_PASS", False),
    ("PlayerLocomotionValidation.Run", "PLAYER_LOCOMOTION_PASS", False),
    ("PlayerLiveAnimationValidation.Run", "PLAYER_LIVE_ANIMATION_PASS", False),
    ("EnemyLiveAnimationValidation.Run", "ENEMY_LIVE_ANIMATION_PASS", False),
    ("EnemyIntegrityValidation.Run", "ENEMY_INTEGRITY_PASS", False),
    ("EnemyTacticsPerformanceValidation.Run", "ENEMY_TACTICS_PERFORMANCE_PASS", False),
    ("FrontierOperationValidation.Run", "FRONTIER_OPERATION_PASS", False),
    ("WorldPolishValidation.Run", "POLISH_TEST_PASS", False),
    ("DeploymentPerformanceValidation.Run", "DEPLOYMENT_PERFORMANCE_PASS", False),
    ("ProjectValidator.BuildWindows", "Build Successful", True),
]
requested = [x for x in sys.argv[1:] if not x.startswith("--")]
if requested:
    unknown = set(requested) - {case[0].split(".")[0] for case in cases}
    if unknown:
        raise SystemExit(f"Unknown validators: {sorted(unknown)}")
    cases = [case for case in cases if case[0].split(".")[0] in requested]
if "--checks" in sys.argv:
    cases = [case for case in cases if not case[2]]
startup = subprocess.STARTUPINFO()
startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
startup.wShowWindow = 0
for method, marker, quit_on_done in cases:
    log = root / ("UnityField_" + method.split(".")[0] + "_20261025.log")
    command = ["D:/2022.3.62f3c1/Editor/Unity.exe", "-batchmode", "-projectPath", str(root),
               "-executeMethod", "MiniHelldivers.Editor." + method, "-logFile", str(log)]
    if quit_on_done:
        command.append("-quit")
    print("UNITY_CHECK_START " + method, flush=True)
    start = time.monotonic()
    result = subprocess.run(command, startupinfo=startup, timeout=900)
    contents = log.read_text(encoding="utf-8", errors="replace")
    for line in contents.splitlines():
        if any(s in line for s in ("_PASS", "_FAIL", "error CS", "Shader error")):
            print(line, flush=True)
    if result.returncode or marker not in contents:
        print(contents[-6000:], flush=True)
        raise SystemExit(f"UNITY_CHECK_FAILED {method} exit={result.returncode}")
    print(f"UNITY_CHECK_OK {method} seconds={time.monotonic()-start:.1f}", flush=True)
print("FIELD_REFINEMENT_SUITE_PASS", flush=True)
