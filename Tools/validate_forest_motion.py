"""Sequential Unity checks. Each player-loop validator exits Unity itself."""
from pathlib import Path
import subprocess, re, sys, time

root=Path(__file__).resolve().parents[1]
unity='D:/2022.3.62f3c1/Editor/Unity.exe'
cases=[
    ('ForestMotionPolishValidation.Run','UnityForestFinal20261024.log','FOREST_MOTION_LIVE_PASS',False),
    ('PlayerLiveAnimationValidation.Run','UnityForestPlayerLive20261024.log','PLAYER_LIVE_ANIMATION_PASS',False),
    ('EnemyLiveAnimationValidation.Run','UnityForestEnemyLive20261024.log','ENEMY_LIVE_ANIMATION_PASS',False),
    ('EnemyIntegrityValidation.Run','UnityForestEnemyIntegrity20261024.log','ENEMY_INTEGRITY_PASS',False),
    ('WorldPolishValidation.Run','UnityForestWorld20261024.log','POLISH_TEST_PASS',False),
    ('DeploymentPerformanceValidation.Run','UnityForestDeployment20261024.log','DEPLOYMENT_PERFORMANCE_PASS',False),
    ('ProjectValidator.BuildWindows','UnityForestBuild20261024.log','Build Successful',True),
]
if '--final' in sys.argv:
    cases=[case for case in cases if case[0] not in {'PlayerLiveAnimationValidation.Run','WorldPolishValidation.Run'}]
elif '--checks' in sys.argv:
    cases=[case for case in cases if case[0]!='ProjectValidator.BuildWindows']
startup=subprocess.STARTUPINFO();startup.dwFlags|=subprocess.STARTF_USESHOWWINDOW;startup.wShowWindow=0
for method,log,marker,quit_on_done in cases:
    command=[unity,'-batchmode','-projectPath',str(root),'-executeMethod','MiniHelldivers.Editor.'+method,'-logFile',str(root/log)]
    if quit_on_done:command.append('-quit')
    print('UNITY_CHECK_START '+method,flush=True);begin=time.monotonic()
    result=subprocess.run(command,startupinfo=startup,timeout=600)
    contents=(root/log).read_text(encoding='utf-8',errors='replace')
    for line in contents.splitlines():
        if any(token in line for token in ['_PASS','_FAIL','error CS','Shader error']):print(line,flush=True)
    if result.returncode or marker not in contents:
        print(contents[-5000:],flush=True)
        raise SystemExit(f'UNITY_CHECK_FAILED {method} exit={result.returncode}')
    print(f'UNITY_CHECK_OK {method} seconds={time.monotonic()-begin:.1f}',flush=True)
print('FOREST_MOTION_SUITE_PASS',flush=True)
