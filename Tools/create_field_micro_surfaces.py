"""Create periodic, native 2K material relief, with editable height sources."""
from pathlib import Path
import json
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/Resources/Environment/Surfaces'
SOURCE = ROOT / 'Art/FieldPrecision/SurfaceSources'
N = 2048
rng = np.random.default_rng(20261028)
fy = np.fft.fftfreq(N)[:, None] * N
fx = np.fft.rfftfreq(N)[None, :] * N


def band(low, high, stretch=1):
    spectrum = np.fft.rfft2(rng.standard_normal((N, N)).astype(np.float32))
    radius = np.sqrt((fx * stretch)**2 + (fy / stretch)**2)
    filt = np.exp(-(radius / high)**4) * (1 - np.exp(-(radius / low)**4))
    image = np.fft.irfft2(spectrum * filt, s=(N, N)).astype(np.float32)
    return image / max(image.std(), .0001)


def pebbles(count, radius):
    seeds = np.zeros((N, N), dtype=np.float32)
    np.add.at(seeds, (rng.integers(N, size=count), rng.integers(N, size=count)), rng.uniform(.3, 1, count))
    kernel = np.exp(-2 * np.pi**2 * radius**2 * (fx**2 + fy**2) / N**2)
    image = np.fft.irfft2(np.fft.rfft2(seeds) * kernel, s=(N, N)).astype(np.float32)
    return image / max(image.std(), .0001)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    SOURCE.mkdir(parents=True, exist_ok=True)
    reports = {}
    for name in ('Soil', 'Rock', 'Bark'):
        broad, grit = band(8, 48), band(90, 330)
        if name == 'Soil':
            height = broad * .18 + grit * .075 + pebbles(17000, 2.1) * .10 - pebbles(900, 8) * .05
        elif name == 'Rock':
            veins = np.exp(-np.abs(band(12, 95)) * 14)
            height = broad * .17 + grit * .055 - veins * .21 - pebbles(2400, 2.7) * .065
        else:
            fibres = band(18, 170, .24)
            height = np.tanh(fibres * 1.3) * .15 + band(70, 310, .40) * .055 + grit * .025
        # Periodic differences match repeat sampling on both texture borders.
        dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 2.8
        dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 2.8
        normal = np.stack((-dx, dy, np.ones_like(dx)), 2)
        normal /= np.linalg.norm(normal, axis=2)[..., None]
        Image.fromarray(np.uint8(np.clip(normal * .5 + .5, 0, 1) * 255 + .5)).save(OUT / f'Detail{name}_Normal.png')
        normalized = (height - height.min()) / (height.max() - height.min())
        Image.fromarray(np.uint16(normalized * 65535)).save(SOURCE / f'{name}_Height16.png')
        np.save(SOURCE / f'{name}_Height.npy', height.astype(np.float32))
        seam = np.mean(np.abs(height[:, 0] - height[:, -1]))
        interior = np.mean(np.abs(np.diff(height, axis=1)))
        assert seam / interior < 1.3, (name, seam, interior)
        assert float(normal[..., :2].std()) > .03, name
        reports[name] = dict(resolution=N, source='generated periodic relief; no upscaling', seamRatio=float(seam/interior), normalDeviation=float(normal[..., :2].std()))
        print('FIELD_SURFACE_READY', name, flush=True)
    (SOURCE.parent / 'SurfaceDetails.json').write_text(json.dumps(reports, indent=2), encoding='utf8')


if __name__ == '__main__':
    main()
