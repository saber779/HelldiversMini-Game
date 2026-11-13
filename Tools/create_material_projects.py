"""Create editable, original Material Maker graphs. Export with Material Maker 1.7.

No external texture libraries are used. Seeds and palettes are versioned here.
"""
from pathlib import Path
import json

ROOT = Path(__file__).resolve().parents[1]
FOLDER = ROOT / 'Art/MaterialPipeline/MaterialMaker'


def gradient(colors):
    return {'gradient': {'type': 'Gradient', 'interpolation': 1, 'points': [
        dict(pos=i/(len(colors)-1), r=c[0], g=c[1], b=c[2], a=1)
        for i, c in enumerate(colors)]}}


def graph(name, scale, palette, rough, strength, seed):
    nodes, connections = [], []

    def node(label, kind, parameters, x, y):
        nodes.append(dict(name=label, type=kind, parameters=parameters,
                          seed_int=seed, node_position=dict(x=x, y=y)))

    def link(src, dst, port=0, output=0):
        connections.append(dict(from_port=output, to_port=port, to=dst, **{'from': src}))

    node('Macro', 'perlin', dict(scale_x=scale[0], scale_y=scale[1], iterations=5, persistence=.56), -650, -220)
    node('Pores', 'perlin', dict(scale_x=64, scale_y=64, iterations=3, persistence=.5), -650, 180)
    node('Strata', 'voronoi', dict(scale_x=scale[0]*2, scale_y=scale[1]*2,
         stretch_x=1, stretch_y=1, randomness=.86, intensity=1), -650, 0)
    node('Erosion', 'warp', dict(amount=.12, eps=.035, mode=0), -390, -40)
    link('Strata', 'Erosion', 0, 1); link('Macro', 'Erosion', 1)
    node('Relief', 'blend', dict(amount=.22, blend_type=0), -160, 0)
    link('Pores', 'Relief'); link('Erosion', 'Relief', 1)
    node('SurfaceColor', 'colorize', gradient(palette), 70, -230)
    link('Relief', 'SurfaceColor')
    node('Roughness', 'colorize', gradient([(rough-.08,)*3, (min(.99,rough+.08),)*3]), 70, 10)
    link('Relief', 'Roughness')
    node('CreviceAO', 'colorize', gradient([(.72,)*3, (1,)*3]), 70, 230)
    link('Erosion', 'CreviceAO')
    node('Normal', 'normal_map', dict(amount=strength, size=2, param0=11,
         param1=.99, param2=0, param3=0, param4=1), 300, 350)
    link('Relief', 'Normal')
    node('Material', 'material', dict(size=11, metallic=0, roughness=1, normal=1,
         depth_scale=.035, ao=1, albedo_color=dict(type='Color',r=1,g=1,b=1,a=1)), 580, -160)
    link('SurfaceColor', 'Material', 0); link('Roughness', 'Material', 2)
    link('Normal', 'Material', 4); link('CreviceAO', 'Material', 5); link('Relief', 'Material', 6)
    return dict(name=name, type='graph', label=name, node_position=dict(x=0,y=0),
                parameters={}, nodes=nodes, connections=connections)


if __name__ == '__main__':
    FOLDER.mkdir(parents=True, exist_ok=True)
    materials = {
        'StratifiedRock': ((5, 13), [(.16,.175,.16),(.31,.325,.29),(.49,.47,.39)], .87, .22),
        'WeatheredBark': ((18, 3), [(.07,.055,.035),(.18,.125,.075),(.32,.255,.17)], .91, .25),
        'ForestHumus': ((8, 8), [(.07,.065,.035),(.18,.16,.09),(.33,.29,.18)], .94, .17),
        'AlluvialSoil': ((9, 9), [(.17,.145,.10),(.32,.28,.20),(.48,.43,.32)], .89, .14),
        'NestChitin': ((16, 5), [(.12,.065,.025),(.31,.18,.065),(.48,.34,.14)], .67, .19),
        'FactoryCoating': ((7, 7), [(.12,.15,.14),(.24,.275,.25),(.37,.39,.34)], .72, .07),
    }
    for i,(name,(scale,colors,rough,strength)) in enumerate(materials.items()):
        (FOLDER/(name+'.ptex')).write_text(json.dumps(graph(name,scale,colors,rough,strength,7721+i),indent=2),encoding='utf-8')
    print('MATERIAL_MAKER_PROJECTS_READY count='+str(len(materials)))
