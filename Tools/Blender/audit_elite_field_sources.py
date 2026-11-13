"""Read saved dense sculptures and runtime skins for exact polygon statistics."""
from pathlib import Path
import bpy,sys,json
root=Path(sys.argv[sys.argv.index('--')+1]);path=root/'Art/EliteField/EliteAssets.json'
report=json.loads(path.read_text(encoding='utf8'))
for kind in report:
    bpy.ops.wm.open_mainfile(filepath=str(root/f'Art/Enemies/{kind}/{kind}_Skeletal.blend'))
    high=bpy.data.objects[kind+' Dense sculpt source'];near=bpy.data.objects[kind+'_LOD0'];far=bpy.data.objects[kind+'_LOD1']
    report[kind]['sculptPolygons']=len(high.data.polygons)
    report[kind]['sculptTriangles']=sum(len(p.vertices)-2 for p in high.data.polygons)
    assert report[kind]['sculptTriangles']>report[kind]['nearTriangles']*8
    assert len(far.data.polygons)<len(near.data.polygons)*.4
    print('ELITE_AUTHORING_AUDIT_PASS',kind,'sculptTriangles',report[kind]['sculptTriangles'],flush=True)
path.write_text(json.dumps(report,indent=2),encoding='utf8')
