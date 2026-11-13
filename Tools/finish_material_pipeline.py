"""Krita layered finishing and Unity PBR packing of real Material Maker exports.

Run after create_material_projects.py and the Material Maker export scene.
Every edited albedo has an ORA and native KRA source; no source player albedo
is replaced. Baseline images make repeated runs deterministic.
"""
from pathlib import Path
import io, json, zipfile, subprocess, xml.etree.ElementTree as ET
import numpy as np
from PIL import Image, ImageFilter

ROOT=Path(__file__).resolve().parents[1]
ART=ROOT/'Art/MaterialPipeline'
EXPORTS=ART/'Exports'
SURFACES=ROOT/'Assets/Resources/Environment/Surfaces'
KRITA=Path('D:/Krita/bin/krita.exe')


def read(path):return np.asarray(Image.open(path).convert('RGBA'),dtype=np.float32)/255
def save(path,a):Image.fromarray(np.uint8(np.clip(a,0,1)*255+.5)).save(path)


def baseline(path):
    dest=ART/'Baselines'/path.relative_to(ROOT/'Assets/Resources')
    dest.parent.mkdir(parents=True,exist_ok=True)
    if not dest.exists(): dest.write_bytes(path.read_bytes())
    return read(dest)


def resize(a,size):
    return np.asarray(Image.fromarray(np.uint8(np.clip(a,0,1)*255)).resize(size,Image.Resampling.LANCZOS),dtype=np.float32)/255


def layered(name,layers,destination):
    folder=ART/'Krita';folder.mkdir(exist_ok=True)
    h,w=layers[0][1].shape[:2];root=ET.Element('image',w=str(w),h=str(h),name=name,version='0.0.3')
    stack=ET.SubElement(root,'stack');ora=folder/(name+'.ora')
    merged=layers[-1][1].copy()
    for _,a in reversed(layers[:-1]):merged[:,:,:3]=a[:,:,:3]*a[:,:,3:4]+merged[:,:,:3]*(1-a[:,:,3:4])
    with zipfile.ZipFile(ora,'w') as z:
        z.writestr('mimetype','image/openraster')
        for i,(label,a) in enumerate(layers):
            p=f'data/layer{i}.png';buf=io.BytesIO();Image.fromarray(np.uint8(np.clip(a,0,1)*255+.5)).save(buf,format='PNG');z.writestr(p,buf.getvalue())
            ET.SubElement(stack,'layer',name=label,src=p,opacity='1.0',visibility='visible',x='0',y='0',**{'composite-op':'svg:src-over'})
        z.writestr('stack.xml',ET.tostring(root,encoding='utf-8'))
        buf=io.BytesIO();Image.fromarray(np.uint8(np.clip(merged,0,1)*255+.5)).save(buf,format='PNG');z.writestr('mergedimage.png',buf.getvalue())
    kra=folder/(name+'.kra')
    for source,target in [(ora,kra),(kra,destination)]:
        run=subprocess.run([str(KRITA),'--nosplash','--export','--export-filename',str(target),str(source)],
            stdout=subprocess.PIPE,stderr=subprocess.STDOUT,creationflags=subprocess.CREATE_NO_WINDOW,timeout=120)
        (folder/(name+'-'+target.suffix[1:]+'.log')).write_bytes(run.stdout)
        if run.returncode or not target.exists():raise RuntimeError(f'Krita export failed: {name} {target.suffix} {run.returncode}')
    print('KRITA_SURFACE_FINISHED '+name,flush=True)


def pack(name,basefolder,oldname):
    normal=read(EXPORTS/(name+'_normal.png'))
    old=baseline(basefolder/(oldname+'_Normal.png'))
    old=resize(old,(normal.shape[1],normal.shape[0]))
    # MM Unity/URP normal export already flips its Y channel for Unity.
    v=(normal[:,:,:3]*2-1)*.40+(old[:,:,:3]*2-1)*.60
    v/=np.maximum(.001,np.linalg.norm(v,axis=2))[:,:,None]
    normal[:,:,:3]=v*.5+.5;save(basefolder/(oldname+'_Normal.png'),normal)
    packed=read(EXPORTS/(name+'_metal_smoothness.png'))
    ao=read(EXPORTS/(name+'_occlusion.png'))
    packed[:,:,0]=0;packed[:,:,1]=ao[:,:,1];packed[:,:,2]=0
    save(basefolder/(oldname+'_SurfaceMask.png'),packed)


def environment():
    for name,dest in [('StratifiedRock','Rock'),('WeatheredBark','Bark'),('ForestHumus','ForestFloor'),('AlluvialSoil','Soil')]:
        old=baseline(SURFACES/(dest+'_BaseColor.png'));mm=read(EXPORTS/(name+'_albedo.png'))
        n=mm.shape[0];old=resize(old,(n,n))
        base=old.copy();base[:,:,:3]=old[:,:,:3]*.72+mm[:,:,:3]*.28
        if dest=='Bark':
            # Ordinary bark occupies U<.5; preserve the white-birch half.
            base[:,n//2:]=old[:,n//2:]
        rng=np.random.default_rng(261022)
        coarse=Image.fromarray(np.uint8(rng.random((64,64))*255)).resize((n,n),Image.Resampling.BICUBIC).filter(ImageFilter.GaussianBlur(4))
        field=np.asarray(coarse,dtype=np.float32)/255
        overlay=np.zeros_like(base);overlay[:,:,:3]=(.44,.45,.30) if dest in ['Rock','Bark'] else (.31,.27,.16)
        overlay[:,:,3]=np.clip((field-.64)*.55,0,.12)
        if dest=='Bark':overlay[:,n//2:,3]=0
        layered(dest+'_Surface',[('Sheltered lichen and earth variation',overlay),('Preserved palette with Material Maker microstructure',base)],SURFACES/(dest+'_BaseColor.png'))
        pack(name,SURFACES,dest)


def landmarks():
    folder=ROOT/'Assets/Resources/Environment/Landmarks/Surfaces'
    base=baseline(folder/'Landmark_BaseColor.png');n=base.shape[0]
    normal=baseline(folder/'Landmark_Normal.png');mask=baseline(folder/'Landmark_MetallicSmoothness.png')
    ao=np.ones_like(mask)
    y=(1-(np.arange(n,dtype=np.float32)+.5)/n)[:,None]
    organic=read(EXPORTS/'NestChitin_albedo.png');industrial=read(EXPORTS/'FactoryCoating_albedo.png')
    regions={'armor':(.04,.30),'steel':(.34,.43),'rubber':(.47,.55),'ochre':(.59,.70),'green':(.74,.82),'tissue':(.85,.90),'optic':(.935,.975)}
    wear=np.zeros_like(base)
    for region,(lo,hi) in regions.items():
        rows=np.flatnonzero(((y>lo-.01)&(y<hi+.01))[:,0])
        if region in ['rubber','optic']:continue
        organic_region=region in ['ochre','green','tissue']
        tex=organic if organic_region else industrial
        # Preserve faction/part color identity while adding coherent surface detail.
        luminance=tex[:,:,:3].mean(2)
        detail=np.clip(luminance/(luminance.mean()+.001),.75,1.25)
        base[rows,:,:3]*=(.78+.22*detail[rows,:,None])
        source='NestChitin' if organic_region else 'FactoryCoating'
        ns=read(EXPORTS/(source+'_normal.png'))
        if organic_region:
            nv=(normal[rows,:,:3]*2-1)*.65+(ns[rows,:,:3]*2-1)*.35
        else:
            # Metal panels should read as rigid planes, not hammered rock.
            # The atlas compresses V, so low-frequency normals become huge waves.
            nv=(ns[rows,:,:3]*2-1)*.18
            nv[:,:,2]+=.82
        nv/=np.maximum(.001,np.linalg.norm(nv,axis=2))[:,:,None];normal[rows,:,:3]=nv*.5+.5
        occlusion=read(EXPORTS/(source+'_occlusion.png'))
        ao[rows,:,1]=np.clip(occlusion[rows,:,1],.76,1)
        if region in ['armor','steel']:
            v=(y[rows]-lo)/(hi-lo);edge=np.clip(1-np.minimum(v,1-v)/.07,0,1)
            metal_color=np.array((.46,.49,.46) if region=='armor' else (.64,.66,.65))
            base[rows,:,:3]=metal_color*(.96+.04*detail[rows,:,None])
            wear[rows,:,:3]=(.38,.22,.10);wear[rows,:,3]=edge*np.clip((1-detail[rows])*.8,0,.16)
            mask[rows,:,0]=(.04 if region=='armor' else .82)+edge*(.34 if region=='armor' else 0)
            mask[rows,:,3]=(.18 if region=='armor' else .30)*np.clip(detail[rows],.92,1.08)
    layered('Landmark_Surface',[('Edge oxidation; retain shared atlas regions',wear),('Industrial coating and organic growth microstructure',base)],folder/'Landmark_BaseColor.png')
    save(folder/'Landmark_Normal.png',normal);save(folder/'Landmark_MetallicSmoothness.png',mask);save(folder/'Landmark_Occlusion.png',ao)


if __name__=='__main__':
    import sys
    if '--landmarks-only' not in sys.argv:environment()
    landmarks()
    (ART/'Pipeline.asset.json').write_text(json.dumps(dict(material_maker_graphs=6,krita_native_projects=5,
       resolution=2048,normal_convention='Material Maker Unity/URP',surface_mask='R metallic, G AO, B unused, A smoothness',
       original_player_albedo='preserved',atlas_layouts='preserved'),indent=2),encoding='utf-8')
    print('MATERIAL_FINISHING_COMPLETE',flush=True)
