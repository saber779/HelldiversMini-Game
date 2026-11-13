"""Original short mechanical cues for weapon handling; deterministic 44.1 kHz PCM."""
from pathlib import Path
import wave
import numpy as np

root=Path(__file__).resolve().parents[2]
output=root/'Assets/Resources/Audio/Combat'
rate=44100
rng=np.random.default_rng(27102026)

def click(t,at,freq,decay):
    local=np.maximum(0,t-at)
    noise=rng.normal(0,1,len(t))
    noise=noise-np.roll(noise,1)*.65
    return (np.sin(local*freq*2*np.pi)*.45+noise*.18)*np.exp(-local/decay)*(t>=at)

for name,duration,events in [
    ('weapon_dry',.10,[(0,1800,.008),(.018,2800,.006)]),
    ('weapon_cycle_bolt',.24,[(0,950,.014),(.07,1250,.025),(.145,2400,.012)]),
    ('weapon_cycle_pump',.36,[(0,650,.035),(.105,1000,.045),(.24,1700,.023)]),
]:
    t=np.arange(round(duration*rate))/rate
    signal=sum(click(t,*event) for event in events)
    fade=np.minimum(1,t/.002)*np.minimum(1,(duration-t)/.015)
    signal=np.tanh(signal*1.3)*fade
    signal=signal/max(.1,float(np.max(np.abs(signal))))*.56
    with wave.open(str(output/(name+'.wav')),'wb') as stream:
        stream.setnchannels(1);stream.setsampwidth(2);stream.setframerate(rate)
        stream.writeframes((signal*32767).astype('<i2').tobytes())
    print('WEAPON_HANDLING_AUDIO_READY',name,len(signal))
