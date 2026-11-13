"""Sequential real Unity UI, character, mission, performance and build validation."""
from pathlib import Path
import subprocess
import sys
import time

root=Path(__file__).resolve().parents[1]
cases=[
    ('DeploymentFlowValidation.Run','DEPLOYMENT_FLOW_PASS',False),
    ('UiMaterialValidation.Run','UI_MATERIAL_PASS',False),
    ('PlayerLocomotionValidation.Run','PLAYER_LOCOMOTION_PASS',False),
    ('PlayerLiveAnimationValidation.Run','PLAYER_LIVE_ANIMATION_PASS',False),
    ('EnemyLiveAnimationValidation.Run','ENEMY_LIVE_ANIMATION_PASS',False),
    ('EnemyIntegrityValidation.Run','ENEMY_INTEGRITY_PASS',False),
    ('EnemyTacticsPerformanceValidation.Run','ENEMY_TACTICS_PERFORMANCE_PASS',False),
    ('FrontierOperationValidation.Run','FRONTIER_OPERATION_PASS',False),
    ('DeploymentPerformanceValidation.Run','DEPLOYMENT_PERFORMANCE_PASS',False),
    ('ProjectValidator.BuildWindows','Build Successful',True),
]
requested=sys.argv[1:]
if requested:
    unknown=set(requested)-{name.split('.')[0] for name,_,_ in cases}
    if unknown:raise SystemExit('Unknown checks: '+str(unknown))
    cases=[case for case in cases if case[0].split('.')[0] in requested]
startup=subprocess.STARTUPINFO();startup.dwFlags|=subprocess.STARTF_USESHOWWINDOW;startup.wShowWindow=0
for method,marker,quit_on_done in cases:
    log=root/('UnityDeploymentCharacters_'+method.split('.')[0]+'_20261027.log')
    command=['D:/2022.3.62f3c1/Editor/Unity.exe','-batchmode','-projectPath',str(root),
        '-executeMethod','MiniHelldivers.Editor.'+method,'-logFile',str(log)]
    if quit_on_done:command.append('-quit')
    print('UNITY_CHECK_START '+method,flush=True);start=time.monotonic()
    result=subprocess.run(command,startupinfo=startup,timeout=900)
    contents=log.read_text(encoding='utf8',errors='replace')
    for line in contents.splitlines():
        if any(word in line for word in ('_PASS','_FAIL','error CS','Shader error')):print(line,flush=True)
    if result.returncode or marker not in contents:
        raise SystemExit(f'UNITY_CHECK_FAILED {method} exit={result.returncode} log={log}')
    print(f'UNITY_CHECK_OK {method} seconds={time.monotonic()-start:.1f}',flush=True)
print('DEPLOYMENT_CHARACTERS_SUITE_PASS',flush=True)
