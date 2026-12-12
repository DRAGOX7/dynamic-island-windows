"""Renders the website's laptop. Our own model, so the pictures are ours.

    blender -b --factory-startup -P laptop.py -- <output folder> [width in pixels] [samples]

Makes body.png (the laptop in a dark studio, screen off), glow.png (only what a white screen throws on it)
and laptop.json (where the screen and every key ended up, as parts of the picture).
Metres. The hinge is at y = 0, the front edge towards the camera at y = -DEPTH, the deck's surface at z = 0."""
import bpy, bmesh, json, math, sys
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:]; out, width, samples = args + ['2400', '256'][len(args) - 1:]
width, samples = int(width), int(samples)
W, DEPTH, THICK = .312, .215, .0088
SCREEN, SIDE, TOP, CHIN, LIFT = (.300, .1875), .006, .0095, .0125, .0035  # LIFT: from the deck to the lid's lower edge
FAR, EYE, VIEW = 1.32, .195, .3900  # camera distance and height, and how much it sees at the lid
LOW, HIGH = -.0535, .2205
PITCH = .01865

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
root = scene.collection


def material(name, color, metal=0., rough=.5, grain=0., scale=2000., coat=0., emit=None, power=0.):
    m = bpy.data.materials.new(name); m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links; b = n['Principled BSDF']
    b.inputs['Base Color'].default_value = (*color, 1); b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = rough
    b.inputs['Coat Weight'].default_value = coat; b.inputs['Coat Roughness'].default_value = .04
    if emit: b.inputs['Emission Color'].default_value = (*emit, 1); b.inputs['Emission Strength'].default_value = power
    if grain:  # the fine sand-blasted surface
        t, c, bump = n.new('ShaderNodeTexNoise'), n.new('ShaderNodeTexCoord'), n.new('ShaderNodeBump')
        t.inputs['Scale'].default_value = scale; t.inputs['Detail'].default_value = 2
        bump.inputs['Strength'].default_value = grain; bump.inputs['Distance'].default_value = .00003
        l.new(c.outputs['Object'], t.inputs['Vector']); l.new(t.outputs['Fac'], bump.inputs['Height']); l.new(bump.outputs['Normal'], b.inputs['Normal'])
    return m


metal = material('metal', (.50, .51, .535), 1, .44, .3)
edge = material('cut edge', (.80, .81, .84), 1, .22)
black = material('black', (.006, .006, .007), 0, .55)
keycap = material('keycap', (.0105, .0108, .012), 0, .42, .5, 2600)
glass = material('glass', (.002, .002, .0025), 0, .06, coat=.6)
pad = material('pad', (.455, .465, .49), 1, .38, .15)
rubber = material('rubber', (.01, .01, .011), 0, .8)
legend = material('legend', (.5, .5, .52), 0, .6, emit=(.85, .9, 1), power=.55)
panel = material('panel', (.001, .001, .001), 0, .3)
lens = material('lens', (.004, .006, .015), 0, .03, coat=1)


def outline(w, d, r, steps=10, radii=None):
    """A rounded rectangle round the origin. radii: one per corner, from the right-top, anticlockwise."""
    pts = []
    for i, (sx, sy) in enumerate([(1, 1), (-1, 1), (-1, -1), (1, -1)]):
        q = radii[i] if radii else r; cx, cy = sx * (w / 2 - q), sy * (d / 2 - q)
        for k in range(steps + 1):
            a = math.pi / 2 * (i + k / steps); pts.append((cx + q * math.cos(a), cy + q * math.sin(a)))
    return pts


def slab(name, w, d, h, r, mat, at=(0, 0, 0), bevel=0., segments=3, radii=None, upright=False):
    """A plate with round corners. Its top is at z = at.z; upright plates face the camera instead."""
    bm = bmesh.new(); f = bm.faces.new([bm.verts.new((x, y, 0)) for x, y in outline(w, d, r, radii=radii)])
    for v in [e for e in bmesh.ops.extrude_face_region(bm, geom=[f])['geom'] if isinstance(e, bmesh.types.BMVert)]: v.co.z -= h
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(mat)
    o = bpy.data.objects.new(name, me); root.objects.link(o); o.location = at
    if upright: o.rotation_euler = (math.pi / 2, 0, 0)
    if bevel:
        b = o.modifiers.new('bevel', 'BEVEL'); b.width = bevel; b.segments = segments; b.limit_method = 'ANGLE'; b.angle_limit = math.radians(50); b.harden_normals = True
    for p in me.polygons: p.use_smooth = True
    me.set_sharp_from_angle(angle=math.radians(50))
    return o


def cut(o, tool):
    m = o.modifiers.new('cut', 'BOOLEAN'); m.object = tool; m.operation = 'DIFFERENCE'; m.solver = 'EXACT'; tool.hide_render = True; tool.hide_viewport = False; tool.display_type = 'WIRE'


# ---- the lower half
mid = -DEPTH / 2 + .003
body = slab('body', W, DEPTH + .006, THICK, .0105, metal, (0, mid, 0))
KW, rows_top = 15 * PITCH, -.0185
row_h = [.0118] + [PITCH] * 5
KD = sum(row_h)
cut(body, slab('well', KW + .0030, KD + .0030, .0034, .0030, black, (0, rows_top - KD / 2, .0016)))
PADW, PADD, pad_y = .128, .0735, rows_top - KD - .0075 - .0735 / 2
cut(body, slab('pad hole', PADW, PADD, .0020, .0040, black, (0, pad_y, .0012)))
cut(body, slab('thumb', .050, .0075, .0035, .0030, black, (0, -DEPTH - .0012, .0016)))
b = body.modifiers.new('bevel', 'BEVEL'); b.width = .0011; b.segments = 5; b.limit_method = 'ANGLE'; b.angle_limit = math.radians(50); b.harden_normals = True
slab('well floor', KW + .0026, KD + .0026, .0004, .0028, black, (0, rows_top - KD / 2, -.0015))
slab('pad', PADW - .0005, PADD - .0005, .0008, .0038, pad, (0, pad_y, -.00012), .00015)
for x in (-.11, .11): slab('foot', .05, .006, .0012, .0028, rubber, (x, -DEPTH + .022, -THICK))

# ---- keys
font = bpy.data.fonts.load('C:/Windows/Fonts/segoeui.ttf')
abc = lambda s: [('Key' + c, 1, c) for c in s]
rows = [
    [('Escape', 1, 'esc')] + [(f'F{i}', 1, f'F{i}') for i in range(1, 13)] + [('PrintScreen', 1, 'prt'), ('Delete', 1, 'del')],
    [('Backquote', 1, '`')] + [(f'Digit{i}', 1, str(i)) for i in [1, 2, 3, 4, 5, 6, 7, 8, 9, 0]] + [('Minus', 1, '-'), ('Equal', 1, '='), ('Backspace', 2, 'backspace')],
    [('Tab', 1.5, 'tab')] + abc('QWERTYUIOP') + [('BracketLeft', 1, '['), ('BracketRight', 1, ']'), ('Backslash', 1.5, '\\')],
    [('CapsLock', 1.8, 'caps')] + abc('ASDFGHJKL') + [('Semicolon', 1, ';'), ('Quote', 1, "'"), ('Enter', 2.2, 'enter')],
    [('ShiftLeft', 2.3, 'shift')] + abc('ZXCVBNM') + [('Comma', 1, ','), ('Period', 1, '.'), ('Slash', 1, '/'), ('ShiftRight', 2.7, 'shift')],
    [('ControlLeft', 1.25, 'ctrl'), ('Fn', 1, 'fn'), ('MetaLeft', 1, 'win'), ('AltLeft', 1.1, 'alt'), ('Space', 5.3, ''), ('AltRight', 1.1, 'alt'), ('ControlRight', 1.25, 'ctrl'), ('ArrowLeft', 1, '‹'), ('ArrowUp', 1, '⌃'), ('ArrowDown', 1, '⌄'), ('ArrowRight', 1, '›')],
]
ART = {'‹': (0, 1), '⌃': (1, 0), '⌄': (-1, 0), '›': (0, -1)}
where = lambda x, y, z=0.: [round((x * FAR / (FAR + y)) / VIEW + .5, 5), round((HIGH - (EYE + (z - EYE) * FAR / (FAR + y))) / (HIGH - LOW), 5)]
keys, y = {}, rows_top
for row, h in zip(rows, row_h):
    unit = KW / sum(k[1] for k in row); x = -KW / 2
    for code, n, text in row:
        w, gap = n * unit, .0026
        cx, cy, kw, kd = x + w / 2, y - h / 2, w - gap, h - gap
        o = slab('key ' + code, kw, kd, .0015, .0014, keycap, (cx, cy, .0003), .00032, 3)
        keys[code] = [where(cx - kw / 2, cy + kd / 2, .0003), where(cx + kw / 2, cy + kd / 2, .0003), where(cx + kw / 2, cy - kd / 2, .0003), where(cx - kw / 2, cy - kd / 2, .0003)]
        if text in ART:  # small triangles
            up, side = ART[text]; s = .0016; me = bpy.data.meshes.new('arrow')
            p = [(-s, -s * .6), (s, -s * .6), (0, s)] if up == 1 else [(s, s * .6), (-s, s * .6), (0, -s)] if up == -1 else [(s * .6, -s), (s * .6, s), (-s, 0)] if side == 1 else [(-s * .6, s), (-s * .6, -s), (s, 0)]
            me.from_pydata([(a, c, 0) for a, c in p], [], [(0, 1, 2)]); me.materials.append(legend); a = bpy.data.objects.new('arrow', me); root.objects.link(a); a.location = (cx, cy, .00034)
        elif text == 'win':
            for sx in (-1, 1):
                for sy in (-1, 1): slab('win', .0016, .0016, .0001, .0001, legend, (cx + sx * .00095, cy + sy * .00095, .00036))
        elif text:
            c = bpy.data.curves.new('legend', 'FONT'); c.body = text; c.font = font; c.size = .0062 if len(text) == 1 else .0040 if h == PITCH else .0034
            c.align_x = 'CENTER'; c.align_y = 'CENTER'; c.materials.append(legend)
            t = bpy.data.objects.new('legend', c); root.objects.link(t); t.location = (cx, cy, .00034)
        x += w
    y -= h

# ---- the lid: a metal back, a bright cut edge, black glass, and the panel behind it
LH = TOP + SCREEN[1] + CHIN
R = [.0085, .0085, .0022, .0022]
lz = LIFT + LH / 2
slab('lid back', W, LH, .0040, 0, metal, (0, .0006, lz), .0009, 4, radii=R, upright=True)
slab('lid rim', W - .0004, LH - .0004, .0012, 0, edge, (0, 0, lz), .0003, 3, radii=R, upright=True)
slab('lid glass', W - .0022, LH - .0022, .0010, 0, glass, (0, -.00012, lz), .00012, 2, radii=[r - .0009 for r in R], upright=True)
sz = LIFT + CHIN + SCREEN[1] / 2
screen = slab('screen', *SCREEN, .0001, .0018, panel, (0, -.00022, sz), upright=True)
cam_z = LIFT + CHIN + SCREEN[1] + TOP / 2
slab('camera', .0034, .0034, .0002, .0016, lens, (0, -.00024, cam_z), upright=True)
slab('hinge', W * .80, .0090, .0078, .0030, black, (0, .0035, LIFT + .0018), .0015)

# ---- the studio
def light(name, at, to, size, power, color=(1, 1, 1)):
    l = bpy.data.lights.new(name, 'AREA'); l.shape = 'RECTANGLE'; l.size, l.size_y = size; l.energy = power; l.color = color
    o = bpy.data.objects.new(name, l); root.objects.link(o); o.location = at; o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat('-Z', 'Y').to_euler(); o.visible_camera = False
    return o


studio = [
    light('above', (0, .10, .80), (0, -.12, 0), (1.1, .5), 9),
    light('front', (0, -1.3, .95), (0, -.2, 0), (1.5, .3), 6),
    light('low', (0, -1.1, -.22), (0, -.2, 0), (1.5, .05), .45),
    light('left', (-.9, -.35, .35), (0, -.1, .0), (.25, .9), 3.0, (.92, .95, 1)),
    light('right', (.9, -.35, .35), (0, -.1, .0), (.25, .9), 2.0, (1, .96, .92)),
    light('rim', (0, .5, .55), (0, 0, .2), (.9, .1), 4.0),
]
world = bpy.data.worlds.new('studio'); scene.world = world; world.use_nodes = True
world.node_tree.nodes['Background'].inputs[0].default_value = (.5, .55, .65, 1); world.node_tree.nodes['Background'].inputs[1].default_value = .06

cam = bpy.data.cameras.new('camera'); co = bpy.data.objects.new('camera', cam); root.objects.link(co); scene.camera = co
co.location = (0, -FAR, EYE); co.rotation_euler = (math.pi / 2, 0, 0); cam.sensor_width = 36; cam.lens = 36 * FAR / VIEW
cam.shift_y = ((LOW + HIGH) / 2 - EYE) / VIEW; cam.clip_start = .01

r = scene.render; r.engine = 'CYCLES'; r.film_transparent = True; r.resolution_x = width; r.resolution_y = round(width * (HIGH - LOW) / VIEW)
r.image_settings.file_format = 'PNG'; r.image_settings.color_mode = 'RGBA'; r.image_settings.color_depth = '8'
scene.view_settings.view_transform = 'AgX'; scene.view_settings.look = 'AgX - Medium High Contrast'
c = scene.cycles; c.samples = samples; c.use_denoising = True; c.denoiser = 'OPENIMAGEDENOISE'; c.max_bounces = 8; c.sample_clamp_indirect = 4
prefs = bpy.context.preferences.addons['cycles'].preferences
for kind in ('OPTIX', 'CUDA'):
    try:
        prefs.compute_device_type = kind; prefs.get_devices()
        for d in prefs.devices: d.use = d.type == kind
        if any(d.use for d in prefs.devices): c.device = 'GPU'; print('rendering on', kind); break
    except TypeError: pass

x1, y1 = where(-SCREEN[0] / 2, 0, LIFT + CHIN + SCREEN[1]); x2, y2 = where(SCREEN[0] / 2, 0, LIFT + CHIN)
l1, t1 = where(-W / 2, 0, LIFT + LH); l2, t2 = where(W / 2, 0, LIFT)
json.dump({'size': [r.resolution_x, r.resolution_y], 'screen': [x1, y1, x2, y2], 'lid': [l1, t1, l2, t2], 'keys': keys}, open(out + '/laptop.json', 'w'))

r.filepath = out + '/body.png'; bpy.ops.render.render(write_still=True)
for o in studio: o.hide_render = True
world.node_tree.nodes['Background'].inputs[1].default_value = 0
panel.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value = (1, 1, 1, 1); panel.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value = .42
legend.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value = 0
r.filepath = out + '/glow.png'; bpy.ops.render.render(write_still=True)
print('done')
