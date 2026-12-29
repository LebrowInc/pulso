# Arte das telas do Pulso, renderizada no Blender.  blender -b -P arte.py -- <cena> <saida.png> [porcentagem]
import bpy, bmesh, sys, math
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:]
CENA, SAIDA = args[0], args[1]
ESCALA = int(args[2]) if len(args) > 2 else 100

def limpar():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'
    p = bpy.context.preferences.addons['cycles'].preferences
    for t in ('HIP', 'OPTIX', 'CUDA', 'ONEAPI'):
        try:
            p.compute_device_type = t; p.get_devices()
            if [x for x in p.devices if x.type == t]:
                for x in p.devices: x.use = x.type == t
                sc.cycles.device = 'GPU'; break
        except Exception: pass
    return sc

def lin(h):
    """Cor da tela (#RRGGBB) para o espaço linear do Blender."""
    f = lambda c: c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4
    return tuple(f(int(h[i:i + 2], 16) / 255) for i in (0, 2, 4))

def mat(nome, cor, metal=0, rug=.4, emis=None, forca=0, aniso=0, trans=0, ior=1.45, coat=0, ruido=0):
    m = bpy.data.materials.new(nome); m.use_nodes = True; nt = m.node_tree
    b = nt.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*cor, 1); b.inputs['Metallic'].default_value = metal
    b.inputs['Roughness'].default_value = rug; b.inputs['Anisotropic'].default_value = aniso
    b.inputs['Transmission Weight'].default_value = trans; b.inputs['IOR'].default_value = ior
    b.inputs['Coat Weight'].default_value = coat
    if emis:
        b.inputs['Emission Color'].default_value = (*emis, 1); b.inputs['Emission Strength'].default_value = forca
    if ruido:  # rugosidade irregular: tira a cara de plástico de computador
        tc = nt.nodes.new('ShaderNodeTexCoord'); no = nt.nodes.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value = ruido
        r = nt.nodes.new('ShaderNodeMapRange'); r.inputs['From Min'].default_value = .3; r.inputs['From Max'].default_value = .7
        r.inputs['To Min'].default_value = rug * .75; r.inputs['To Max'].default_value = rug * 1.35
        nt.links.new(tc.outputs['Object'], no.inputs['Vector']); nt.links.new(no.outputs['Fac'], r.inputs['Value'])
        nt.links.new(r.outputs['Result'], b.inputs['Roughness'])
    return m

def objeto(nome, verts, faces, m, suave=True):
    me = bpy.data.meshes.new(nome); me.from_pydata(verts, [], faces); me.update()
    o = bpy.data.objects.new(nome, me); bpy.context.collection.objects.link(o)
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    o.data.materials.append(m)
    if suave:
        for p in me.polygons: p.use_smooth = True
    return o

def chanfro(o, l, s=4):
    b = o.modifiers.new('b', 'BEVEL'); b.width = l; b.segments = s; b.limit_method = 'ANGLE'
    b.angle_limit = math.radians(35); b.harden_normals = True
    return o

def caixa(cx, cy, z0, lx, ly, lz, m, borda=.02):
    x0, x1, y0, y1 = cx - lx / 2, cx + lx / 2, cy - ly / 2, cy + ly / 2
    v = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z0 + lz), (x1, y0, z0 + lz), (x1, y1, z0 + lz), (x0, y1, z0 + lz)]
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    return chanfro(objeto('c', v, f, m), borda)

def torno(perfil, m, seg=240, centro=(0, 0, 0)):
    v = []; f = []; n = len(perfil)
    for i in range(seg):
        a = 2 * math.pi * i / seg
        v += [(centro[0] + r * math.cos(a), centro[1] + r * math.sin(a), centro[2] + z) for r, z in perfil]
    for i in range(seg):
        j = (i + 1) % seg
        for k in range(n - 1): f.append((i * n + k, j * n + k, j * n + k + 1, i * n + k + 1))
    return objeto('t', v, f, m)

def olhar(o, alvo): o.rotation_euler = (Vector(alvo) - o.location).to_track_quat('-Z', 'Y').to_euler()

def luz(loc, alvo, tam, forca, cor=(1, 1, 1), tamy=None):
    d = bpy.data.lights.new('l', 'AREA'); d.energy = forca; d.color = cor; d.size = tam
    if tamy: d.shape = 'RECTANGLE'; d.size_y = tamy
    o = bpy.data.objects.new('l', d); o.location = loc; bpy.context.collection.objects.link(o); olhar(o, alvo); o.visible_camera = False
    return o

def camera(loc, alvo, lente, fstop=None, foco=None, sx=0, sy=0):
    d = bpy.data.cameras.new('c'); d.lens = lente; d.shift_x = sx; d.shift_y = sy
    o = bpy.data.objects.new('c', d); o.location = loc; bpy.context.collection.objects.link(o); olhar(o, alvo)
    if fstop:
        d.dof.use_dof = True; d.dof.aperture_fstop = fstop; d.dof.focus_distance = (Vector(foco or alvo) - o.location).length
    bpy.context.scene.camera = o
    return o

def mundo(cor, f):
    w = bpy.data.worlds.new('w'); bpy.context.scene.world = w; w.use_nodes = True
    b = w.node_tree.nodes['Background']; b.inputs[0].default_value = (*cor, 1); b.inputs[1].default_value = f

def chao(m, z=0, t=200):
    objeto('chao', [(-t, -t, z), (t, -t, z), (t, t, z), (-t, t, z)], [(0, 1, 2, 3)], m, False)

def batimento(u):
    """O desenho de um batimento, u de 0 a 1."""
    g = lambda c, l, a: a * math.exp(-((u - c) / l) ** 2)
    return g(.20, .045, .22) + g(.385, .016, -.20) + g(.44, .022, 1.0) + g(.50, .020, -.36) + g(.68, .065, .34)

# ---------- A: lâminas de metal que formam o batimento, sobre vermelho ----------
def laminas():
    vermelho = mat('v', lin('8E0C1B'), rug=.55)
    metal = mat('m', (.78, .76, .74), metal=1, rug=.23, aniso=.55, ruido=3.0)
    quente = mat('q', (.9, .5, .3), metal=1, rug=.25, emis=lin('FF7A2A'), forca=1.6)
    chao(vermelho)
    n = 96
    for i in range(n):
        u = i / (n - 1); x = -7 + 14 * u
        h = .62 + 2.5 * batimento((u - .10) / .84 if .10 < u < .94 else 0)
        h = max(.16, h)
        caixa(x, 0, 0, .075, 1.5, h, metal, .022)
        caixa(x, -.76, .05, .030, .012, max(.05, h - .12), quente if abs(batimento((u - .10) / .84)) > .12 and .10 < u < .94 else metal, .004)
    mundo(lin('3A0209'), .9)
    luz((-6, -5, 7), (0, 0, 1), 5, 900, (1, .93, .88))
    luz((7, 3, 4), (1, 0, 1), 2, 520, (1, .55, .32), 6)
    luz((-2, 6, 5), (0, 0, 0), 7, 420, (1, .22, .22))
    luz((2, -7, .6), (0, 0, .8), 8, 90, (1, .8, .75), 1)
    camera((-8.4, -12.2, 6.1), (.2, 0, 1.15), 62, fstop=1.1, foco=(-.7, -.7, 1.8), sx=-.13, sy=.04)
    return dict(exp=0.0, brilho=.35, limiar=1.1)

# ---------- B: um tubo de vidro dobrado em batimento, com um fio de luz por dentro ----------
def fio():
    preto = mat('p', lin('07090C'), rug=.16, ruido=1.4)
    vidro = mat('g', (.92, .97, 1.0), rug=.045, trans=1, ior=1.45)
    luzinha = mat('e', (0, 0, 0), emis=lin('5FE3FF'), forca=11)
    metal = mat('m', (.62, .64, .68), metal=1, rug=.2, aniso=.4)
    chao(preto)
    def caminho(raio, m, nome):
        c = bpy.data.curves.new(nome, 'CURVE'); c.dimensions = '3D'; c.bevel_depth = raio; c.bevel_resolution = 12; c.use_fill_caps = True
        s = c.splines.new('NURBS'); pts = []
        for i in range(241):
            u = i / 240; x = -6.5 + 13 * u
            pts.append((x, .55 * math.sin(u * math.pi * 1.6), 1.05 + 2.4 * batimento((u - .12) / .80 if .12 < u < .92 else 0)))
        s.points.add(len(pts) - 1)
        for i, p in enumerate(pts): s.points[i].co = (*p, 1)
        s.order_u = 4; s.use_endpoint_u = True
        o = bpy.data.objects.new(nome, c); bpy.context.collection.objects.link(o); c.materials.append(m)
        return pts
    pts = caminho(.17, vidro, 'tubo')
    caminho(.032, luzinha, 'fio')
    for i in (6, 62, 190, 234):   # presilhas de metal que seguram o tubo
        x, y, z = pts[i]
        caixa(x, y, 0, .14, .30, z - .15, metal, .03)
        caixa(x, y, z - .21, .24, .46, .09, metal, .03)
    mundo(lin('05080D'), .6)
    luz((-5, -3, 6), (0, 0, 1), 3, 190, (.75, .85, 1), 6)
    luz((6, 2, 3), (2, 0, 1), 1.2, 260, (.5, .7, 1), 7)
    luz((0, 6, 2), (0, 0, 1), 9, 120, (.25, .45, .9), 1.2)
    camera((-6.2, -12.5, 4.1), (.5, 0, 1.55), 72, fstop=.9, foco=(.3, .2, 2.6), sx=-.24, sy=.07)
    return dict(exp=0.0, brilho=.75, limiar=.8)

# ---------- C: um instrumento de precisão torneado, sobre creme ----------
def instrumento():
    creme = mat('c', lin('E4D9C4'), rug=.6)
    aco = mat('a', (.72, .70, .66), metal=1, rug=.19, aniso=.7, ruido=2.2)
    escuro = mat('d', lin('14120F'), rug=.42)
    face = mat('f', lin('1B1815'), metal=.25, rug=.34, ruido=6)
    marca = mat('k', lin('EFE6D3'), rug=.5)
    vermelho = mat('r', lin('D6331F'), rug=.28, coat=.5, emis=lin('D6331F'), forca=.25)
    vidro = mat('g', (1, 1, 1), rug=.02, trans=1, ior=1.12)
    chao(creme, -.02)
    R = 4.0
    torno([(R + .62, 0), (R + .62, .46), (R + .52, .66), (R + .30, .74), (R + .08, .66), (R, .46), (R - .04, .30)], aco)
    torno([(0, .28), (R, .28)], face)
    torno([(R * .56, .29), (R * .56 + .05, .31), (R * .56 + .10, .29)], aco)
    for i in range(160):   # serrilhado da borda
        a = 2 * math.pi * i / 160
        o = caixa(0, 0, 0, .05, .07, .40, aco, .012); o.location = ((R + .64) * math.cos(a), (R + .64) * math.sin(a), .04); o.rotation_euler[2] = a + math.pi / 2
    a0, a1 = math.radians(225), math.radians(-45)
    for i in range(61):    # escala
        a = a0 + (a1 - a0) * i / 60; grande = i % 10 == 0
        comp = .52 if grande else .26
        o = caixa(0, 0, 0, comp, .075 if grande else .032, .05, vermelho if i >= 50 else marca, .008)
        r = R - .24 - comp / 2; o.location = (r * math.cos(a), r * math.sin(a), .29); o.rotation_euler[2] = a
    ang = a0 + (a1 - a0) * .69
    ponta, lado = R - .38, .10
    c, s = math.cos(ang), math.sin(ang)
    base = [(-.9, -lado), (ponta, -.018), (ponta, .018), (-.9, lado)]
    v = [(x * c - y * s, x * s + y * c, z) for z in (.56, .64) for x, y in base]
    chanfro(objeto('ag', v, [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], vermelho, False), .012, 3)
    torno([(.52, .28), (.52, .62), (.46, .74), (.30, .80), (0, .82)], aco)
    torno([(.13, .82), (.11, .86), (0, .87)], escuro)
    mundo(lin('D9CCB4'), .55)
    luz((-7, 6, 9), (0, 0, 0), 5, 1500, (1, .95, .86))
    luz((8, -4, 5), (0, 0, 0), 2, 500, (1, .86, .70), 8)
    luz((0, 0, 11), (0, 0, 0), 12, 250, (1, .98, .95))
    camera((-2.2, -12.0, 13.5), (-.2, -.3, 0), 66, fstop=.8, foco=(.8, 1.2, .6), sx=-.28, sy=.0)
    return dict(exp=-.32, brilho=.12, limiar=1.4)

# ---------- fundo de prova para o painel: um pátio de dia, com claro e escuro, como um jogo ----------
def jogo():
    import random
    r = random.Random(7)
    mundo(lin("9CC0E8"), .9)
    chao(mat("terra", lin("9A855E"), rug=.95, ruido=1.2))
    cores = ["C9B08A", "8C6F52", "B8B2A6", "6E7A55", "A2533C", "4F5A66", "D8CDB4"]
    ms = [mat("p%d" % i, lin(c), rug=.85, ruido=2.5) for i, c in enumerate(cores)]
    vidro = mat("janela", lin("1C2630"), rug=.15)
    for lado in (-1, 1):
        y = 6.0
        while y < 60:
            lx, ly, lz = r.uniform(3, 6), r.uniform(4, 8), r.uniform(3, 9)
            x = lado * (r.uniform(6.5, 9) + lx / 2)
            caixa(x, y, 0, lx, ly, lz, r.choice(ms), .06)
            for z in range(1, int(lz) - 1, 2):
                for k in range(-1, 2):
                    caixa(x - lado * (lx / 2 + .02), y + k * ly * .28, z + .1, .08, ly * .16, .9, vidro, .01)
            y += ly + r.uniform(.4, 2.5)
    for i in range(34):
        x, y, t = r.uniform(-5.5, 5.5), r.uniform(7, 34), r.uniform(.45, 1.1)
        if abs(x) < 1.3: x += 2.2 if x > 0 else -2.2
        o = caixa(x, y, 0, t, t, t, r.choice(ms), .05); 
        if r.random() < .25: caixa(x, y, t, t * .7, t * .7, t * .7, r.choice(ms), .04)
    for x in (-3.2, 3.6):
        caixa(x, 13 + x, 0, 2.6, .5, 1.25, ms[2], .05)
    s = bpy.data.lights.new("sol", "SUN"); s.energy = 4.2; s.angle = math.radians(1); s.color = (1, .93, .82)
    o = bpy.data.objects.new("sol", s); bpy.context.collection.objects.link(o); o.rotation_euler = (math.radians(48), 0, math.radians(38))
    camera((0, 0, 1.75), (0, 20, 2.2), 22)
    return dict(exp=-.15, brilho=.05, limiar=2.0)

def render(exp, brilho, limiar):
    sc = bpy.context.scene; r = sc.render; r.resolution_x, r.resolution_y = (1920, 1080) if CENA == 'jogo' else (1860, 1230); r.resolution_percentage = ESCALA
    c = sc.cycles; c.samples = 192; c.use_adaptive_sampling = True; c.adaptive_threshold = .02
    c.use_denoising = True; c.denoiser = 'OPENIMAGEDENOISE'; c.max_bounces = 10; c.sample_clamp_indirect = 8
    sc.view_settings.view_transform = 'Standard' if CENA == 'instrumento' else 'AgX'
    sc.view_settings.look = 'None' if CENA == 'instrumento' else 'AgX - Medium High Contrast'
    sc.view_settings.exposure = exp
    sc.use_nodes = True; nt = sc.node_tree; nt.nodes.clear()
    rl = nt.nodes.new('CompositorNodeRLayers'); g = nt.nodes.new('CompositorNodeGlare'); co = nt.nodes.new('CompositorNodeComposite')
    try: g.glare_type = 'BLOOM'
    except Exception: g.glare_type = 'FOG_GLOW'
    for k, v in (('Threshold', limiar), ('Strength', brilho), ('Size', .6)):
        try: g.inputs[k].default_value = v
        except Exception: pass
    nt.links.new(rl.outputs[0], g.inputs[0]); nt.links.new(g.outputs[0], co.inputs[0])
    r.image_settings.file_format = 'JPEG' if SAIDA.endswith('.jpg') else 'PNG'; r.image_settings.quality = 93; r.filepath = SAIDA
    bpy.ops.render.render(write_still=True)

limpar()
render(**{'laminas': laminas, 'fio': fio, 'instrumento': instrumento, 'jogo': jogo}[CENA]())
