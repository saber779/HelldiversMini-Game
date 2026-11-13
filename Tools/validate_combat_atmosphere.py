"""Run real Unity player-loop regressions sequentially, followed by a Windows build."""
from pathlib import Path
import subprocess, sys, time

root=Path(__file__).resolve().parents[1]
cases=[
 ('CombatFeedbackValidation.Run','COMBAT_FEEDBACK_PASS',False),
 ('SkyEnemyEffectsValidation.Run','SKY_ENEMY_FX_PASS',False),
 ('EnemyTacticsPerformanceValidation.Run','ENEMY_TACTICS_PERFORMANCE_PASS',False),
 ('FrontierOperationValidation.Run','FRONTIER_OPERATION_PASS',False),
 ('WorldPolishValidation.Run','POLISH_TEST_PASS',False),
 ('DeploymentPerformanceValidation.Run','DEPLOYMENT_PERFORMANCE_PASS',False),
 ('ProjectValidator.BuildWindows','Build Successful',True),
]
requested=[x for x in sys.argv[1:] if not x.startswith('--')]
if requested: cases=[case for case in cases if case[0].split('.')[0] in requested]
if '--checks' in sys.argv: cases=[case for case in cases if not case[2]]
startup=subprocess.STARTUPINFO();startup.dwFlags|=subprocess.STARTF_USESHOWWINDOW;startup.wShowWindow=0
for method,marker,quit_on_done in cases:
    log=root/('UnityCombatAtmosphere_'+method.split('.')[0]+'_20261025.log')
    command=['D:/2022.3.62f3c1/Editor/Unity.exe','-batchmode','-projectPath',str(root),
        '-executeMethod','MiniHelldivers.Editor.'+method,'-logFile',str(log)]
    if quit_on_done: command.append('-quit')
    print('UNITY_CHECK_START '+method,flush=True);start=time.monotonic()
    result=subprocess.run(command,startupinfo=startup,timeout=900)
    contents=log.read_text(encoding='utf-8',errors='replace')
    for line in contents.splitlines():
        if any(s in line for s in ('_PASS','_FAIL','error CS','Shader error')):print(line,flush=True)
    if result.returncode or marker not in contents:
        print(contents[-6000:],flush=True)
        raise SystemExit(f'UNITY_CHECK_FAILED {method} exit={result.returncode}')
    print(f'UNITY_CHECK_OK {method} seconds={time.monotonic()-start:.1f}',flush=True)
print('COMBAT_ATMOSPHERE_SUITE_PASS',flush=True)
