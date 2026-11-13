"""Sequential checks for the 2026-11-03 art, transition and control-guide pass."""
from pathlib import Path
import json, subprocess, sys, time

root=Path(__file__).resolve().parents[1]
cases=[
    ('UnifiedPolishValidation.Prepare','UNIFIED_POLISH_ASSETS_PASS',True),
    ('UnifiedPolishValidation.Run','UNIFIED_POLISH_LIVE_PASS',False),
    ('DeploymentFlowValidation.Run','DEPLOYMENT_FLOW_PASS',False),
    ('PlayerLiveAnimationValidation.Run','PLAYER_LIVE_ANIMATION_PASS',False),
    ('PlayerLocomotionValidation.Run','PLAYER_LOCOMOTION_PASS',False),
    ('FieldPrecisionValidation.Run','FIELD_PRECISION_LIVE_PASS',False),
    ('EnemyLiveAnimationValidation.Run','ENEMY_LIVE_ANIMATION_PASS',False),
    ('EnemyIntegrityValidation.Run','ENEMY_INTEGRITY_PASS',False),
    ('ShootingPresentationValidation.Run','SHOOTING_PRESENTATION_PASS',False),
    ('WeaponHandlingValidation.Run','WEAPON_HANDLING_PASS',False),
    ('EnemyTacticsPerformanceValidation.Run','ENEMY_TACTICS_PERFORMANCE_PASS',False),
    ('WorldPolishValidation.Run','POLISH_TEST_PASS',False),
    ('FrontierOperationValidation.Run','FRONTIER_OPERATION_PASS',False),
    ('DeploymentPerformanceValidation.Run','DEPLOYMENT_PERFORMANCE_PASS',False),
    ('ProjectValidator.BuildWindows','Build Successful',True),
]
if sys.argv[1:]:
    chosen=set(sys.argv[1:]);unknown=chosen-{m for m,_,_ in cases}-{m.split('.')[0] for m,_,_ in cases}
    if unknown:raise SystemExit('Unknown checks '+str(unknown))
    cases=[c for c in cases if c[0] in chosen or c[0].split('.')[0] in chosen]
startup=subprocess.STARTUPINFO();startup.dwFlags|=subprocess.STARTF_USESHOWWINDOW;startup.wShowWindow=0
path=root/'Art/UnifiedPolish/Validation.json'
report=json.loads(path.read_text(encoding='utf8')) if path.exists() else {}
for method,marker,quit_on_done in cases:
    log=root/('UnityUnifiedPolish_'+method.replace('.','_')+'_20261103.log')
    cmd=['D:/2022.3.62f3c1/Editor/Unity.exe','-batchmode','-projectPath',str(root),'-executeMethod','MiniHelldivers.Editor.'+method,'-logFile',str(log)]
    if quit_on_done:cmd.append('-quit')
    print('UNITY_CHECK_START '+method,flush=True);start=time.monotonic()
    result=subprocess.run(cmd,startupinfo=startup,timeout=900)
    text=log.read_text(encoding='utf8',errors='replace')
    evidence=[s for s in text.splitlines() if any(w in s for w in ('_PASS','_FAIL','error CS','Shader error','Build Successful'))]
    for line in evidence:print(line,flush=True)
    ok=result.returncode==0 and marker in text
    report[method]={'passed':ok,'seconds':round(time.monotonic()-start,1),'log':log.name,'evidence':evidence}
    path.write_text(json.dumps(report,indent=2,ensure_ascii=False),encoding='utf8')
    if not ok:raise SystemExit(f'UNITY_CHECK_FAILED {method} exit={result.returncode} log={log}')
    print('UNITY_CHECK_OK '+method,flush=True)
print('UNIFIED_POLISH_SUITE_PASS',flush=True)
