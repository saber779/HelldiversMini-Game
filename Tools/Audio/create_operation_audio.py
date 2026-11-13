"""Original procedural score layers and focused weapon cues for Frontier Operation."""
from pathlib import Path
import json
import wave
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Resources/Audio/Combat"
RATE = 22050
rng = np.random.default_rng(141026)
report = {}


def save(name, samples, music=False):
    y = np.asarray(samples, dtype=np.float64)
    y -= y.mean(axis=0)
    y *= .79 / max(.001, np.max(np.abs(y)))
    if not music:
        edge = min(80, len(y)//10)
        y[:edge] *= np.linspace(0, 1, edge)
        y[-edge:] *= np.linspace(1, 0, edge)
    with wave.open(str(OUT / (name+".wav")), "wb") as f:
        f.setnchannels(2 if music else 1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes((y*32767).astype("<i2").tobytes())
    report[name] = {"seconds": len(y)/RATE, "channels": 2 if music else 1,
                    "peak": float(np.max(np.abs(y))), "rms": float(np.sqrt(np.mean(y*y)))}


def make_score():
    # Eight bars in 4/4 at 96 BPM. All periods close on the same 20 s transport.
    seconds, beat = 20, .625
    n = RATE*seconds
    t = np.arange(n)/RATE
    base = sum(np.sin(2*np.pi*f*t)*gain for f, gain in [(73.4,.15),(110,.07),(146.8,.035)])
    base *= .55+.22*np.sin(2*np.pi*.1*t)
    pad = np.zeros(n)
    combat = np.zeros(n)
    evac = np.zeros(n)
    progression = [146.8,130.8,174.6,110]
    for bar in range(8):
        start = int(bar*4*beat*RATE)
        length = int(4*beat*RATE)
        local = np.arange(length)/RATE
        env = np.sin(np.pi*np.arange(length)/(length-1))**1.7
        f = progression[(bar//2)%4]
        pad[start:start+length] += env*(np.sin(2*np.pi*f*local)+.35*np.sin(2*np.pi*f*1.5*local))*.1
    for step in range(32):
        start = int(step*beat*RATE)
        length = min(int(.5*RATE),n-start)
        local = np.arange(length)/RATE
        kick = np.sin(2*np.pi*(47*local+5*(1-np.exp(-local*22))))*np.exp(-local*13)
        noise = rng.normal(0,1,length)
        metal = (noise-np.roll(noise,1))*np.exp(-local*48)*.12
        combat[start:start+length] += kick*.27+metal*(.5 if step%2 else 1)
        evac[start:start+length] += kick*.18
        f = [146.8,220,293.6,261.6,220,174.6,196,220][step%8]
        note = (np.sin(2*np.pi*f*local)+.18*np.sin(2*np.pi*f*2*local))
        note *= np.sin(np.pi*np.arange(length)/(length-1))**2*.13
        evac[start:start+length] += note
    for name, y in [("operation_exploration",base+pad),("operation_combat",combat+base*.4),
                    ("operation_extraction",evac+pad*.5+base*.5)]:
        # Short wrap fade keeps the loop join quiet without changing layer lengths.
        edge = int(.018*RATE)
        y[:edge] *= np.linspace(0,1,edge)
        y[-edge:] *= np.linspace(1,0,edge)
        stereo = np.stack((y,np.roll(y,int(.009*RATE))*.94),axis=1)
        save(name,stereo,True)


def make_weapon(name, body, length, mechanical):
    t = np.arange(round(length*RATE))/RATE
    noise = rng.normal(0,1,len(t))
    low = np.convolve(noise,np.ones(11)/11,mode="same")
    crack = (noise-low)*np.exp(-t*180)*.85
    punch = np.sin(2*np.pi*(body*t+1.4*(1-np.exp(-t*40))))*np.exp(-t*27)*.8
    air = low*np.exp(-t*9)*.8
    y = crack+punch+air
    for start, gain in [(mechanical,.2),(mechanical+.038,.1)]:
        dt=t-start
        y += np.where(dt>=0,np.sin(2*np.pi*1150*dt)*np.exp(-np.maximum(dt,0)*240)*gain,0)
    save(name,y)


if __name__ == "__main__":
    OUT.mkdir(parents=True,exist_ok=True)
    make_score()
    make_weapon("weapon_PrimaryLiberator",105,.38,.068)
    make_weapon("weapon_SecondaryPeacemaker",142,.29,.052)
    make_weapon("weapon_TacticalMachineGun",76,.48,.085)
    path=ROOT/"Art/Audio/FrontierAudio.asset.json"
    path.parent.mkdir(parents=True,exist_ok=True)
    path.write_text(json.dumps(report,indent=2),encoding="utf-8")
    print("FRONTIER_AUDIO_GENERATED cues=6 originalSynthesis=YES synchronizedMusicSeconds=20")
