"""Deterministic surface pass. Preserves all FBX, UVs, rigs and original player albedos."""
from pathlib import Path
import json
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]


def save(path, pixels):
    Image.fromarray(np.uint8(np.clip(pixels, 0, 1) * 255 + .5)).save(path)


def read(path):
    return np.asarray(Image.open(path).convert('RGBA'), dtype=np.float32) / 255


def enemy_surfaces():
    folder = ROOT / 'Assets/Resources/Enemies/Roster/Surfaces'
    n = 2048
    y, x = np.mgrid[0:n, 0:n].astype(np.float32) / n
    rng = np.random.default_rng(20261021)
    grain = rng.random((n, n), dtype=np.float32)
    broad = (np.sin(x * 37 + np.sin(y * 31) * 2) * np.sin(y * 71 + x * 17) + 1) * .5
    pits = np.clip((grain - .965) * 25, 0, 1)
    ridge = (np.sin(x * 271 + np.sin(y * 63) * 3 + np.sin(x * 41)) * .5 + .5) ** 8
    veins = (np.sin(x * 92 + np.sin(y * 73) * 1.6) * .5 + .5) ** 24
    scratch = np.clip((np.sin(x * 823 + y * 159 + np.sin(y * 87)) - .99) * 75, 0, 1)
    settings = {
        'armor': (.04, .30, (.235, .275, .25), .03, .27),
        'steel': (.34, .43, (.41, .44, .46), .85, .48),
        'rubber': (.47, .55, (.038, .045, .044), 0, .15),
        'ochre': (.59, .70, (.42, .26, .11), 0, .31),
        'green': (.74, .82, (.25, .32, .09), 0, .34),
        'tissue': (.85, .90, (.19, .095, .065), 0, .48),
        'optic': (.935, .975, (.92, .075, .018), 0, .73),
    }
    color = np.ones((n, n, 4), np.float32)
    mask = np.zeros_like(color)
    occlusion = np.ones_like(color)
    emission = np.zeros_like(color); emission[:, :, 3] = 1
    height = np.zeros((n, n), np.float32)
    for key, (lo, hi, base, metal, gloss) in settings.items():
        region = (y > lo - .012) & (y < hi + .012)
        v = np.clip((y - lo) / (hi - lo), 0, 1)
        rim = np.clip(1 - np.minimum(v, 1 - v) / .07, 0, 1) ** 2
        c = np.asarray(base)[None, None, :] * (.8 + .32 * broad + .035 * grain)[:, :, None]
        h = .012 * grain
        ao = np.full((n, n), .98, np.float32)
        metallic = np.full((n, n), metal, np.float32)
        smooth = np.clip(gloss + (broad - .5) * .13 - pits * .07, .05, .85)
        if key in ('ochre', 'green'):
            c *= (1 - .15 * veins - .08 * pits)[:, :, None]
            c = c * (1 - rim[:, :, None] * .24) + np.array((.62, .42, .18)) * rim[:, :, None] * .24
            h += ridge * .17 - veins * .055 - pits * .09
            ao -= veins * .15 + pits * .11
        elif key == 'tissue':
            c *= (1 - veins * .19)[:, :, None]
            h += np.sin(x * 193 + np.sin(y * 55)) * .035 - veins * .06
            smooth += veins * .08
            ao -= veins * .18
        elif key in ('steel', 'armor'):
            wear = np.clip(rim * (.3 + broad * .55) + scratch * .22, 0, .8)
            c = c * (1 - wear[:, :, None]) + np.array((.48, .5, .5)) * wear[:, :, None]
            metallic += (1 - metallic) * wear * .85
            h -= scratch * .08 + pits * .035
            smooth -= scratch * .08
            ao -= pits * .1
        elif key == 'rubber':
            h += np.sin(x * 405) * .012
        elif key == 'optic':
            emission[region, :3] = np.array((.72, .022, .003))
        color[region, :3] = c[region]
        mask[region, 0] = metallic[region]; mask[region, 3] = smooth[region]
        occlusion[region, 1] = ao[region]
        height[region] = h[region]
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 2.2
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 2.2
    normal = np.stack((-dx, -dy, np.ones_like(dx)), 2)
    normal /= np.linalg.norm(normal, axis=2)[:, :, None]
    # Atlas coordinates are UV bottom-up, while Pillow rows are top-down.
    # Blender's image save also encodes scene-linear albedo into sRGB PNG.
    for pixels in (color, emission):
        rgb = np.clip(pixels[:, :, :3], 0, 1)
        pixels[:, :, :3] = np.where(rgb <= .0031308, rgb * 12.92, 1.055 * rgb ** (1 / 2.4) - .055)
    save(folder / 'Roster_BaseColor.png', np.flipud(color))
    save(folder / 'Roster_Normal.png', np.flipud(np.concatenate((normal * .5 + .5, np.ones((n, n, 1))), 2)))
    save(folder / 'Roster_MetallicSmoothness.png', np.flipud(mask))
    save(folder / 'Roster_Occlusion.png', np.flipud(occlusion))
    save(folder / 'Roster_Emission.png', np.flipud(emission))


def player_surfaces():
    folder = ROOT / 'Assets/Resources/Player/TokaiTeio'
    names = {'body': 'tex_bdy1003_00_diff', 'hair': 'tex_chr1003_00_hair_diff', 'tail': 'tex_tail0001_00_1003_diff'}
    for key, name in names.items():
        pixels = read(folder / 'textures' / (name + '.png'))
        h, w = pixels.shape[:2]; y, x = np.mgrid[0:h, 0:w].astype(np.float32)
        rgb = pixels[:, :, :3]; luma = rgb.mean(2)
        metallic = np.zeros((h, w), np.float32)
        if key == 'body':
            gold = (rgb[:, :, 0] > .5) & (rgb[:, :, 1] > .24) & (rgb[:, :, 2] < rgb[:, :, 1] * .7)
            skin = (rgb[:, :, 0] > rgb[:, :, 1] * 1.08) & (rgb[:, :, 1] > rgb[:, :, 2] * 1.08) & (luma > .48) & ~gold
            weave = np.sin(x * np.pi * .5) * np.sin(y * np.pi * .5) * .033
            height = weave * (~skin & ~gold) + np.sin(x * .73) * .006 * gold
            smooth = np.where(gold, .48, np.where(skin, .23, np.where(luma < .18, .29, .18))).astype(np.float32)
            smooth += np.sin(x * .047) * np.sin(y * .031) * .018
            metallic[gold] = .64
        else:
            height = np.sin(x * .46 + np.sin(y * .021) * 1.5) * .028
            smooth = .36 + .055 * np.sin(x * .037 + y * .016)
        dx = np.roll(height, -1, 1) - np.roll(height, 1, 1)
        dy = np.roll(height, -1, 0) - np.roll(height, 1, 0)
        # These masks follow the original PNG rows, rather than atlas UV rows.
        normal = np.stack((-dx, dy, np.ones_like(dx)), 2)
        normal /= np.linalg.norm(normal, axis=2)[:, :, None]
        mask = np.stack((metallic, np.zeros_like(luma), np.zeros_like(luma), smooth), 2)
        save(folder / 'refined' / (key + '_Normal.png'), np.concatenate((normal * .5 + .5, np.ones((h, w, 1))), 2))
        save(folder / 'refined' / (key + '_MetallicSmoothness.png'), mask)


if __name__ == '__main__':
    enemy_surfaces(); player_surfaces()
    print(json.dumps({'enemy': '2K chitin, wet tissue, painted armor, exposed steel, AO and optics',
                      'player': 'cloth weave, gold trim, leather and hair; original albedos and all rigs preserved'}))
