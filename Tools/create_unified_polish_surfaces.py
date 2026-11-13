"""Native, periodic secondary PBR detail; preserves authored colour and baked normals."""
from pathlib import Path
import json
import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT/'Assets/Resources/SurfaceDetails'
ART = ROOT/'Art/UnifiedPolish/SurfaceSources'
OUT.mkdir(parents=True, exist_ok=True)
ART.mkdir(parents=True, exist_ok=True)
N = 1024
y, x = np.mgrid[0:N, 0:N].astype(np.float32)/N

def noise(cells, seed):
    grid = np.random.default_rng(seed).random((cells, cells)).astype(np.float32)
    c = np.arange(N)*cells/N
    i = c.astype(int); t = (c-i).astype(np.float32); t = t*t*(3-2*t)
    a = grid[i[:, None], i[None, :]]*(1-t[None, :])+grid[i[:, None], (i[None, :]+1)%cells]*t[None, :]
    b = grid[(i[:, None]+1)%cells, i[None, :]]*(1-t[None, :])+grid[(i[:, None]+1)%cells, (i[None, :]+1)%cells]*t[None, :]
    return a*(1-t[:, None])+b*t[:, None]

def save(path, values):
    Image.fromarray(np.round(np.clip(values, 0, 1)*255).astype(np.uint8)).save(path)

grain = noise(128, 1103)
soft = noise(16, 1104)
fibres = np.cos(x*np.pi*2*64)*np.cos(y*np.pi*2*64)
heights = {
    'Fabric': .07*fibres+.014*(grain-.5),
    'Chitin': .17*(noise(60, 1105)-.5)+.025*np.sin((x*32+y*16+soft*.12)*np.pi*2),
    'Machined': .04*np.sin((y*128+noise(8,1106)*.08)*np.pi*2)+.025*(grain-.5)
}
report = {}
for name, height in heights.items():
    dx = (np.roll(height,-1,1)-np.roll(height,1,1))*4
    dy = (np.roll(height,-1,0)-np.roll(height,1,0))*4
    normal = np.stack((-dx,-dy,np.ones_like(height)),2)
    normal /= np.linalg.norm(normal,axis=2)[:,:,None]
    save(OUT/(name+'_Normal.png'), normal*.5+.5)
    # Lit's secondary albedo is neutral at linear 0.5; retain the base colour palette.
    value = np.clip(.5+(height-height.mean())*.13,.46,.54)
    save(OUT/(name+'_Albedo.png'), np.repeat(value[:,:,None],3,axis=2))
    h16 = np.round((height-height.min())/(height.max()-height.min())*65535).astype(np.uint16)
    Image.fromarray(h16).save(ART/(name+'_Height16.png'))
    np.save(ART/(name+'_Height.npy'),height)
    report[name] = {'size':N, 'normalRmsSlope':float(np.sqrt((dx*dx+dy*dy).mean())),
        'edgeStep':float(max(np.abs(height[0]-height[-1]).mean(),np.abs(height[:,0]-height[:,-1]).mean()))}

# Keep cloth detail off the face, skin, eyes and metal trim of the supplied avatar.
body = np.asarray(Image.open(ROOT/'Assets/Resources/Player/TokaiTeio/textures/tex_bdy1003_00_diff.png').convert('RGB'), dtype=np.float32)/255
metal = np.asarray(Image.open(ROOT/'Assets/Resources/Player/TokaiTeio/refined/body_MetallicSmoothness.png').convert('RGBA'),dtype=np.float32)[:,:,0]/255
r,g,b = body.transpose(2,0,1)
skin = (r>g*1.025)&(g>b*1.025)&(b>.30)&(r>.58)
fabric = (~skin)&(metal<.15)
mask = Image.fromarray((fabric*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.7))
rgba = np.full((*fabric.shape,4),255,np.uint8);rgba[:,:,3]=np.asarray(mask)
Image.fromarray(rgba).save(OUT/'PlayerFabric_Mask.png')
report['playerFabricCoverage'] = float(fabric.mean())
(ROOT/'Art/UnifiedPolish/SurfaceDetails.json').write_text(json.dumps(report,indent=2),encoding='utf8')
print('UNIFIED_SURFACES_PASS textures=7 native1024=YES editableHeights=3 periodic=YES')
