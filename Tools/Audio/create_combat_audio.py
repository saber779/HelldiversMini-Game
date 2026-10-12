"""Original, layered mono combat cues. No recordings or game assets are used.

Re-run with Python + NumPy. Short cues are mono PCM to keep 3D voices cheap.
"""
from pathlib import Path
import json
import wave
import numpy as np

RATE = 22050
ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Resources/Audio/Combat"
PREVIEW = ROOT / "Art/Audio"
rng = np.random.default_rng(670109)
report = {}


def signal(duration):
    t = np.arange(round(duration * RATE)) / RATE
    noise = rng.normal(0, 1, len(t))
    low = np.convolve(noise, np.ones(18) / 18, mode="same")
    return t, noise, low


def save(name, y, peak=.86):
    y = np.asarray(y, dtype=np.float64)
    # DC rejection and gentle ramps prevent clicks at either edge.
    y -= y.mean()
    edge = min(100, len(y) // 10)
    y[:edge] *= np.linspace(0, 1, edge)
    y[-edge:] *= np.linspace(1, 0, edge)
    y *= peak / max(1e-5, np.max(np.abs(y)))
    with wave.open(str(OUT / (name + ".wav")), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes((y * 32767).astype("<i2").tobytes())
    report[name] = {"seconds": round(len(y)/RATE, 3), "rms": round(float(np.sqrt(np.mean(y*y))), 4), "peak": peak}


def gun(name, mass, tone, energy=False):
    t, noise, low = signal(.42 + mass*.13)
    attack = noise*np.exp(-t/(.007+mass*.006))*.8
    thump = np.sin(2*np.pi*(tone*t - tone*.25*t*t))*np.exp(-t/(.042+mass*.05))
    crack = (noise-low)*np.exp(-t/.032)*.35
    tail = low*np.exp(-t/(.13+mass*.06))*.48
    mechanism = np.sin(2*np.pi*1750*t)*np.exp(-((t-.043)/.009)**2)*.12
    if energy:
        chirp = np.sin(2*np.pi*(750*t + 1450*t*t))*np.exp(-t/.105)
        attack *= .38
        crack *= .2
        tail *= .5
        mechanism = chirp*.6
    save(name, attack + thump*.65*mass + crack + tail + mechanism)


def mechanical(name, heavy=False):
    t, noise, low = signal(.23)
    env = np.exp(-((t-.015)/.009)**2) + .7*np.exp(-((t-.076)/.013)**2)
    ring = np.sin(2*np.pi*(760 if heavy else 1300)*t)*np.exp(-t/.065)
    save(name, (noise*.28 + low + ring*.24)*env, .66)


def foot(name, material):
    t, noise, low = signal(.28)
    env = np.exp(-((t-.022)/.027)**2)
    body = np.sin(2*np.pi*95*t)*np.exp(-t/.045)*.45
    if material == "water":
        body = low*env*2 + np.sin(2*np.pi*(620*t+1250*t*t))*np.exp(-t/.07)*.16
        tail = noise*np.exp(-t/.09)*.07
    elif material == "metal":
        body += np.sin(2*np.pi*930*t)*np.exp(-t/.12)*.16
        tail = noise*env*.22
    elif material == "rock":
        body += low*env*.5
        tail = noise*env*.28
    else:
        body += low*env*1.1
        tail = noise*np.exp(-t/.065)*.14
    save(name, body+tail, .6)


def hit(name, material):
    t, noise, low = signal(.32)
    if material == "metal":
        y = noise*np.exp(-t/.01)*.5
        for freq in (1210, 1850, 2870):
            y += np.sin(2*np.pi*freq*t)*np.exp(-t/.09)*.13
    elif material == "chitin":
        y = low*np.exp(-t/.055)*1.2 + noise*np.exp(-t/.018)*.38
        y += np.sin(2*np.pi*(200*t-110*t*t))*np.exp(-t/.08)*.25
    elif material == "wood":
        y = noise*np.exp(-t/.016)*.4 + np.sin(2*np.pi*430*t)*np.exp(-t/.055)*.5
    else:
        y = noise*np.exp(-t/.023)*.45 + low*np.exp(-t/.07)*1.2
    save(name, y, .72)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    PREVIEW.mkdir(parents=True, exist_ok=True)
    weapons = {
        "PrimaryLiberator": (.75, 170, False), "PrimaryPunisher": (1.4, 95, False),
        "PrimaryDiligence": (1.05, 145, False), "PrimaryScorcher": (.8, 155, True),
        "SecondaryPeacemaker": (.45, 240, False), "SecondaryRedeemer": (.48, 230, False),
        "SecondarySenator": (.95, 120, False), "SecondaryVerdict": (.62, 205, False),
        "TacticalMachineGun": (1.05, 125, False), "TacticalHeavyMachineGun": (1.35, 95, False),
        "TacticalLaserCannon": (.4, 195, True), "TacticalArcThrower": (.75, 180, True),
        "TacticalFlamethrower": (.35, 95, True), "TacticalRailgun": (1.5, 100, True),
        "TacticalAutocannon": (1.6, 85, False), "TacticalGrenadeLauncher": (.8, 105, False),
        "TacticalAntiMaterielRifle": (1.6, 110, False), "TacticalRecoillessRifle": (1.8, 75, False),
        "TacticalCommando": (1.35, 95, False),
    }
    for name, parameters in weapons.items():
        gun("weapon_"+name, *parameters)
    for name in ("reload_out", "reload_in", "reload_bolt", "weapon_switch", "throw_release"):
        mechanical(name, name == "reload_bolt")
    for material in ("dirt", "rock", "metal", "water"):
        for variant in range(2):
            foot(f"step_{material}_{variant}", material)
    for material in ("soil", "stone", "wood", "metal", "chitin"):
        hit("impact_"+material, material)
    hit("enemy_metal_hit", "metal")
    hit("enemy_chitin_hit", "chitin")
    gun("robot_shot", .6, 160, True)
    gun("robot_heavy", 1.25, 85, True)
    gun("robot_rocket", 1.4, 75)
    t, noise, low = signal(.62)
    save("bug_spit", low*np.exp(-t/.2) + np.sin(2*np.pi*(240*t-75*t*t))*np.exp(-t/.13)*.35)
    t, noise, low = signal(1.5)
    save("explosion", low*np.exp(-t/.45)*3 + noise*np.exp(-t/.04)*.7
         + np.sin(2*np.pi*48*t)*np.exp(-t/.25))
    for name in ("bug_call", "enemy_death_bug"):
        t, noise, low = signal(.85)
        phase = 2*np.pi*(330*t-145*t*t)
        save(name, (np.sin(phase)+.3*np.sin(phase*2.03))*(np.sin(np.pi*t/.85)**2)*.45
             + noise*np.exp(-t/.18)*.12, .7)
    for name in ("robot_call", "enemy_death_metal", "objective_complete", "extraction_ready"):
        t, noise, low = signal(.65)
        env = np.exp(-((t-.09)/.06)**2) + .75*np.exp(-((t-.3)/.08)**2)
        freq = 940 if "call" in name else 680 if "death" in name else 1300
        save(name, np.sin(2*np.pi*freq*t)*env*.5 + low*np.exp(-t/.12)*.3, .64)
    for name in ("player_hurt", "melee", "landing"):
        t, noise, low = signal(.28)
        save(name, low*np.exp(-t/.09)*2 + np.sin(2*np.pi*83*t)*np.exp(-t/.05)*.4
             + noise*np.exp(-t/.017)*.25, .65)
    # Seamless environmental beds use periodic Fourier components and periodic noise.
    for faction in ("bugs", "robots"):
        t, noise, low = signal(8)
        spectrum = np.fft.rfft(noise)
        frequencies = np.fft.rfftfreq(len(noise), 1/RATE)
        spectrum *= np.exp(-frequencies/420)
        wind = np.fft.irfft(spectrum, n=len(noise))
        y = wind*(.8+.2*np.sin(2*np.pi*t/8))
        if faction == "bugs":
            y += .015*np.sin(2*np.pi*2475*t)*(np.sin(2*np.pi*t*1.5)**8)
        else:
            y += .018*np.sin(2*np.pi*60*t) + .012*np.sin(2*np.pi*120*t)
        # Save without edge ramps so loop boundaries are periodic.
        y -= y.mean()
        y *= .5/max(1e-5, np.max(np.abs(y)))
        with wave.open(str(OUT/("ambience_"+faction+".wav")), "wb") as f:
            f.setnchannels(1); f.setsampwidth(2); f.setframerate(RATE)
            f.writeframes((y*32767).astype("<i2").tobytes())
        report["ambience_"+faction] = {"seconds": 8, "rms": round(float(np.sqrt(np.mean(y*y))),4), "peak": .5}
    assert all(.002 < x["rms"] < .4 and x["peak"] < 1 for x in report.values())
    (PREVIEW/"CombatAudioManifest.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(f"COMBAT_AUDIO_ASSETS_PASS cues={len(report)} rate={RATE} mono=YES clipped=NO")


if __name__ == "__main__":
    main()
