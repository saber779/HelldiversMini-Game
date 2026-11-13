"""Original armor contact cues: short ringing metal and dry layered shell cracks."""
import json
import numpy as np
from create_combat_audio import signal, save, report, PREVIEW

for metal in (True, False):
    t, noise, low = signal(.22)
    if metal:
        y=(noise-low)*np.exp(-t/.008)*.45
        y+=(np.sin(2*np.pi*3400*t)+.45*np.sin(2*np.pi*5150*t))*np.exp(-t/.045)*.28
    else:
        y=(noise-low*.5)*np.exp(-t/.015)*.5
        y+=np.sin(2*np.pi*(1200*t-1100*t*t))*np.exp(-t/.022)*.2
    save('armor_resist_'+('metal' if metal else 'chitin'),y,.68)
    t, noise, low = signal(.45)
    cracks=sum(np.exp(-((t-c)/.006)**2)*strength for c,strength in ((.012,1),(.04,.7),(.085,.35)))
    y=(noise*.55+low)*cracks
    y+=np.sin(2*np.pi*(165 if metal else 105)*t)*np.exp(-t/.065)*.45
    if metal:
        y+=(np.sin(2*np.pi*1730*t)+.5*np.sin(2*np.pi*2920*t))*np.exp(-t/.11)*.2
    else:
        y+=low*np.exp(-t/.13)*.4
    save('armor_break_'+('metal' if metal else 'chitin'),y,.82)
PREVIEW.mkdir(parents=True,exist_ok=True)
(PREVIEW/'ArmorAudioManifest.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('ARMOR_AUDIO_PASS cues=4 originalMonoPCM=YES')
