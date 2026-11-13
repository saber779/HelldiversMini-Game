"""Original branch sprays with leaf silhouettes; editable layered Krita source."""
from pathlib import Path
import io, math, random, subprocess, zipfile
from PIL import Image, ImageDraw, ImageFilter

root = Path(__file__).resolve().parents[1]
out = root / 'Assets/Resources/Environment/Surfaces'
art = root / 'Art/ForestMotionPolish'
art.mkdir(parents=True, exist_ok=True)
n = 2048
twigs = Image.new('RGBA', (n,n)); leaves = Image.new('RGBA', (n,n))
draw = ImageDraw.Draw(twigs); leafdraw = ImageDraw.Draw(leaves)
rng = random.Random(241024)

def leaf(cx, cy, length, width, a, color):
    points=[]
    for side in [-1,1]:
        samples=range(13) if side==1 else range(12,-1,-1)
        for i in samples:
            t=i/12
            u=(t-.5)*length; v=math.sin(math.pi*t)**.8*width*side
            points.append((cx+u*math.cos(a)-v*math.sin(a),cy+u*math.sin(a)+v*math.cos(a)))
    leafdraw.polygon(points,fill=color)
    leafdraw.line([(cx-length*.35*math.cos(a),cy-length*.35*math.sin(a)),
                   (cx+length*.4*math.cos(a),cy+length*.4*math.sin(a))],fill=tuple(min(255,c+17) for c in color[:3])+(255,),width=2)

for variant in range(4):
    ox=(variant%2)*1024; oy=(variant//2)*1024
    needle=variant==1
    for branch in range(11 if not needle else 14):
        a=-math.pi/2+(branch-5)*.22+rng.uniform(-.12,.12)
        start=(ox+512+rng.uniform(-70,70),oy+810+rng.uniform(-55,55))
        length=rng.uniform(420,710)
        end=(start[0]+math.cos(a)*length,start[1]+math.sin(a)*length)
        end=(min(ox+925,max(ox+95,end[0])),max(oy+100,end[1]))
        draw.line([start,end],fill=(83,76,45,255),width=5 if not needle else 4)
        for j in range(4,23):
            t=j/23; cx=start[0]+(end[0]-start[0])*t; cy=start[1]+(end[1]-start[1])*t
            for side in [-1,1]:
                la=a+side*rng.uniform(.52,1.15)
                distance=rng.uniform(18,48) if not needle else rng.uniform(18,35)
                lx=cx+math.cos(la)*distance; ly=cy+math.sin(la)*distance
                if not (ox+32<lx<ox+992 and oy+32<ly<oy+992): continue
                color=(rng.randint(48,76),rng.randint(83,121),rng.randint(29,47),255)
                leaf(lx,ly,rng.uniform(58,96) if not needle else rng.uniform(70,105),
                     rng.uniform(16,25) if not needle else rng.uniform(4,7),la,color)
                if needle:
                    for k in [-1,1]: leaf(lx+k*10,ly+12,70,5,la+k*.28,color)

composite=Image.alpha_composite(twigs,leaves)
# Colour bleed without changing alpha keeps compressed mip edges clean.
rgb=composite.convert('RGB')
for _ in range(8): rgb=rgb.filter(ImageFilter.MaxFilter(3))
rgb.putalpha(composite.getchannel('A'))
rgb.save(out/'Canopy_BaseColor.png')
Image.new('RGBA',(n,n),(128,128,255,255)).save(out/'Canopy_Normal.png')
layers=[('Leaf sprays and veins',leaves),('Supporting twigs',twigs)]
ora=art/'Canopy_Sprays.ora'
with zipfile.ZipFile(ora,'w') as z:
    z.writestr('mimetype','image/openraster')
    stack=[]
    for i,(name,pic) in enumerate(layers):
        data=io.BytesIO();pic.save(data,format='PNG');src=f'data/layer{i}.png';z.writestr(src,data.getvalue())
        stack.append(f'<layer name="{name}" src="{src}" opacity="1.0" composite-op="svg:src-over" visibility="visible" x="0" y="0"/>')
    z.writestr('stack.xml',f'<image w="{n}" h="{n}" name="Original canopy branch sprays"><stack>'+''.join(stack)+'</stack></image>')
    data=io.BytesIO();composite.save(data,format='PNG');z.writestr('mergedimage.png',data.getvalue())
subprocess.run(['D:/Krita/bin/krita.exe','--nosplash','--export','--export-filename',str(art/'Canopy_Sprays.kra'),str(ora)],check=True,timeout=90)
assert (art/'Canopy_Sprays.kra').stat().st_size>10000
print('CANOPY_ATLAS_READY originalSilhouettes=4 layeredKrita=PASS')
