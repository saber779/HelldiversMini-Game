"""Generate original weathered battlefield PBR atlas. Run with workspace path as argument."""
import sys,numpy as np
from PIL import Image,ImageFilter
from pathlib import Path
root=Path(sys.argv[1]) if len(sys.argv)>1 else Path(__file__).resolve().parents[2]
p=root/'Assets/Resources/Environment/Battlefield/Surfaces';p.mkdir(parents=True,exist_ok=True)
n=2048;y,x=np.mgrid[0:n,0:n].astype(np.float32)/n;rng=np.random.default_rng(4931)
raw=Image.fromarray((rng.random((128,128))*255).astype('uint8')).resize((n,n),Image.Resampling.BICUBIC)
cloud=np.asarray(raw.filter(ImageFilter.GaussianBlur(8)),dtype=np.float32)/255;fine=rng.random((n,n)).astype(np.float32)
c=np.zeros((n,n,4),np.float32);c[:,:,3]=1;g=np.zeros_like(c);h=np.zeros((n,n),np.float32)
regions={'armor':(.04,.30,(.25,.29,.28),.14,.25),'steel':(.34,.43,(.40,.44,.45),.83,.44),'rubber':(.47,.55,(.055,.062,.067),0,.16),'ochre':(.59,.70,(.43,.39,.28),0,.12),'green':(.74,.82,(.29,.34,.115),.02,.35),'tissue':(.85,.90,(.24,.12,.075),0,.45),'optic':(.935,.975,(.9,.11,.025),0,.7)}
for name,(lo,hi,col,metal,smooth) in regions.items():
    selected=(y>lo-.014)&(y<hi+.014)
    value=np.array(col)[None,None,:]*(.74+cloud[:,:,None]*.43+(fine[:,:,None]-.5)*.11)
    height=(cloud-.5)*.015+(fine-.5)*.003
    if name in ['armor','steel']:
        rust=(cloud>.64)&(fine>.19);value[rust]=np.array((.31,.16,.07))*(.8+fine[rust,None]*.25)
        scratches=(np.abs(np.sin(x*1517+np.sin(y*63)*4))>.998)&(cloud>.45);value[scratches]*=1.34
    elif name in ['green','tissue']:
        ridge=np.sin(x*144+np.sin(y*82)*2);value*=.92+np.maximum(0,ridge)[:,:,None]*.13;height+=ridge*.01
    elif name=='ochre':
        pores=fine>.98;value[pores]*=.56;height[pores]-=.015
    c[selected,:3]=value[selected];g[selected,0]=metal;g[selected,3]=smooth;h[selected]=height[selected]
normal=np.stack(((np.roll(h,1,1)-np.roll(h,-1,1))*4,(np.roll(h,1,0)-np.roll(h,-1,0))*4,np.ones_like(h)),2)
normal/=np.linalg.norm(normal,axis=2)[:,:,None];normal=np.concatenate((normal*.5+.5,np.ones((n,n,1))),2)
emission=np.zeros_like(c);emission[:,:,3]=1;emission[(y>.921)&(y<.989),:3]=np.array((1,.176,.02))
for name,array in [('Battlefield_BaseColor',c),('Battlefield_Normal',normal),('Battlefield_MetallicSmoothness',g),('Battlefield_Emission',emission)]:
    # Atlas coordinates are UV bottom-up; PNGs store their top row first.
    Image.fromarray((np.clip(array[::-1],0,1)*255).astype('uint8'),'RGBA').save(p/(name+'.png'))
