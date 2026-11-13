"""Deterministic original synthesized cues for the expanded arsenal."""
import json
import numpy as np
from create_operation_audio import make_weapon,save,report,ROOT,RATE,rng

for name,frequency,duration in [('PrimaryBreaker',94,.34),('PrimarySlugger',65,.48),('PrimaryAdjudicator',114,.32),
    ('PrimaryEruptor',51,.68),('TacticalStalwart',125,.26),('TacticalExpendableAT',44,.8),('TacticalSpear',41,.85),('TacticalAirburstLauncher',61,.7)]:
    make_weapon('weapon_'+name,frequency,duration,.085)
for name,frequency,duration in [('PrimarySickle',1200,.2),('TacticalQuasar',190,.85)]:
    t=np.arange(int(duration*RATE))/RATE
    signal=(np.sin(2*np.pi*(frequency*t+11*(1-np.exp(-t*15))))+.27*np.sin(2*np.pi*frequency*1.6*t))*np.exp(-t*(20 if duration<.3 else 7))
    signal+=rng.normal(0,1,len(t))*.15*np.exp(-t*45)
    save('weapon_'+name,signal)
(ROOT/'Art/Audio/ArsenalAudio.asset.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('ARSENAL_AUDIO_PASS originalCues=10')
