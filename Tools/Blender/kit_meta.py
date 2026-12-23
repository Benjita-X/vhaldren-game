"""Kit del mundo segun la imagen meta: genera los FBX y sus fichas del manifiesto.
Uso: python3 kit_meta.py -- <carpeta Assets/Art/Mundo> [nombre ...]   (o blender -b -P)
Convenciones del kit: metros, base en z=0, frente = -Y de Blender (+Z de Unity), materiales por nombre."""
import bpy, bmesh, json, math, os, random, sys
from mathutils import Vector, Matrix, Euler, noise

ARG = sys.argv[sys.argv.index('--') + 1:]
RAIZ, SOLO = ARG[0], set(ARG[1:])
R = random.Random(21)
V = Vector


def azar(a, b): return R.uniform(a, b)


class Pieza:
    """Malla que se va armando; cada cara lleva material y, en plantas, color de vertice."""
    def __init__(s): s.v, s.f, s.m, s.c, s.suave = [], [], [], [], []

    def pon(s, vs, fs, mat, cols=None, suave=False):
        n = len(s.v)
        s.v += [V(p) for p in vs]
        s.c += list(cols) if cols else [(1, 1, 1, 0)] * len(vs)
        for f in fs:
            s.f.append([n + i for i in f]); s.m.append(mat); s.suave.append(suave)

    def une(s, o, M=Matrix(), mat=None):
        n = len(s.v)
        s.v += [M @ p for p in o.v]; s.c += o.c
        inv = M.determinant() < 0
        for f, m, k in zip(o.f, o.m, o.suave):
            f = [n + i for i in f]
            s.f.append(f[::-1] if inv else f); s.m.append(mat or m); s.suave.append(k)
        return s


def de_bmesh(bm, mat, suave=False):
    p = Pieza(); bm.verts.ensure_lookup_table(); bm.verts.index_update()
    p.pon([v.co.copy() for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces], mat, None, suave)
    bm.free(); return p


def T(x=0, y=0, z=0, rz=0, rx=0, ry=0, s=1):
    e = V(s) if isinstance(s, (tuple, list)) else V((s, s, s))
    return Matrix.Translation((x, y, z)) @ Euler((rx, ry, rz)).to_matrix().to_4x4() @ Matrix.Diagonal((*e, 1))


def bloque(sx, sy, sz, mat, desg=.03, bisel=.06, semilla=None):
    """Sillar gastado: caja con cantos comidos y vertices movidos. Base en z=0."""
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts: v.co = V((v.co.x * sx, v.co.y * sy, (v.co.z + .5) * sz))
    if bisel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=min(bisel, .3 * min(sx, sy, sz)), segments=1, affect='EDGES')
    for v in bm.verts: v.co += V((azar(-1, 1), azar(-1, 1), azar(-1, 1))) * desg
    return de_bmesh(bm, mat)


def torno(perfil, lados, mat, suave=True, giro=0):
    """Revoluciona [(radio, z), ...]."""
    p = Pieza(); vs = []; fs = []
    for r, z in perfil:
        for i in range(lados):
            a = giro + 2 * math.pi * i / lados
            vs.append((r * math.cos(a), r * math.sin(a), z))
    for j in range(len(perfil) - 1):
        for i in range(lados):
            k = (i + 1) % lados
            fs.append([j * lados + i, j * lados + k, (j + 1) * lados + k, (j + 1) * lados + i])
    if perfil[0][0] > 1e-3: fs.append(list(range(lados))[::-1])
    if perfil[-1][0] > 1e-3: fs.append([(len(perfil) - 1) * lados + i for i in range(lados)])
    p.pon(vs, fs, mat, None, suave); return p


def barra(a, b, r, mat, lados=6):
    a, b = V(a), V(b); d = b - a
    M = Matrix.Translation(a) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
    return Pieza().une(torno([(r, 0), (r, d.length)], lados, mat), M)


def roca(rx, ry, rz, mat, sub=2, fuerza=.28, sem=0, plano=.35):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1)
    o = V((sem * 3.7, sem * 1.9, sem * 5.3))
    for v in bm.verts:
        n = v.co.normalized()
        k = 1 + fuerza * noise.noise(n * 1.3 + o) + fuerza * .5 * noise.noise(n * 3.1 + o)
        # facetas grandes: se recorta contra unos planos al azar
        q = n * k
        for i in range(7):
            pn = V((noise.noise(o + V((i, 0, 0)) * 1.7), noise.noise(o + V((0, i, 0)) * 1.7), noise.noise(o + V((0, 0, i)) * 1.7) + .1))
            if pn.length < 1e-3: continue
            pn.normalize(); d = q.dot(pn) - .78
            if d > 0: q -= pn * d * .85
        q.z = max(q.z, -plano)
        v.co = V((q.x * rx, q.y * ry, (q.z + plano) * rz))
    return de_bmesh(bm, mat, True)


# ---------------------------------------------------------------- plantas
def mezcla(a, b, t): return tuple(x + (y - x) * t for x, y in zip(a, b))


def hoja(largo, ancho, curva, a, b, seg=3, viento=1., nervio=.12):
    """Hoja arqueada desde el origen hacia +X; a = color del pie, b = color de la punta."""
    p = Pieza(); vs = []; cs = []; fs = []
    for i in range(seg + 1):
        t = i / seg
        w = ancho * math.sin(math.pi * min(1, .12 + t * .88)) ** .8 * (1 if i < seg else 0)
        x = largo * (t - .12 * t * t * curva); z = largo * (.75 * t - curva * t * t)
        k = mezcla(a, b, t ** .8)
        if i == seg: vs.append((x, 0, z)); cs.append((*k, viento * t))
        else:
            vs += [(x, -w, z + nervio * w), (x, 0, z), (x, w, z + nervio * w)]
            cs += [(*mezcla(k, b, .15), viento * t), (*mezcla(k, a, .35), viento * t), (*mezcla(k, b, .15), viento * t)]
    for i in range(seg - 1):
        q = i * 3
        fs += [[q, q + 1, q + 4, q + 3], [q + 1, q + 2, q + 5, q + 4]]
    q = (seg - 1) * 3; e = seg * 3
    fs += [[q, q + 1, e], [q + 1, q + 2, e]]
    p.pon(vs, fs, 'Planta', cs, True); return p


def brizna(alto, ancho, cae, a, b, viento=1.):
    p = Pieza(); m = (cae * .35, 0, alto * .6); t = (cae, 0, alto)
    k = mezcla(a, b, .55)
    p.pon([(0, -ancho, 0), (0, ancho, 0), (m[0], ancho * .7, m[2]), (m[0], -ancho * .7, m[2]), t],
          [[0, 1, 2, 3], [3, 2, 4]], 'Planta', [(*a, 0), (*a, 0), (*k, viento * .4), (*k, viento * .4), (*b, viento)], True)
    return p


VERDE_O, VERDE_M, VERDE_C = (.035, .105, .075), (.09, .25, .15), (.22, .42, .21)


def hojon(n=11, r=1.05):
    p = Pieza()
    for i in range(n):
        dentro = i >= n * .6
        L = r * azar(.8, 1.1) * (.72 if dentro else 1)
        t = azar(.7, 1.15)
        h = hoja(L, L * azar(.17, .24), azar(.25, .4) if dentro else azar(.5, .68), VERDE_O, tuple(x * t for x in (.12, .33, .22)))
        p.une(h, T(rz=2 * math.pi * i / n * 1.62 + azar(-.2, .2), z=.02, ry=-azar(.3, .5) if dentro else 0))
    return p


def helecho(n=9, r=1.15):
    p = Pieza()
    for i in range(n):
        L = r * azar(.75, 1.05); a = 2 * math.pi * i / n + azar(-.25, .25); curva = azar(.55, .75)
        for j in range(1, 8):
            t = j / 8; x = L * (t - .12 * t * t * curva); z = L * (.8 * t - curva * t * t)
            w = L * .30 * math.sin(math.pi * (t * .85 + .12))
            c0 = mezcla(VERDE_O, (.10, .30, .12), t); c1 = (.17, .42, .17)
            for s in (-1, 1):
                vs = [(x - L * .035, 0, z), (x + L * .055, 0, z + .01), (x + L * .10, s * w, z - w * .25)]
                p.pon(vs, [[0, 1, 2] if s > 0 else [1, 0, 2]], 'Planta', [(*c0, t * .7), (*c0, t * .7), (*c1, t)], True)
                for k in (-1,):
                    f = p.f.pop(); m = p.m.pop(); q = p.suave.pop()
                    p.f.append([len(p.v) - 3 + (g - (len(p.v) - 3)) for g in f]); p.m.append(m); p.suave.append(q)
                p.v[-3:] = [M_rot(a) @ v for v in p.v[-3:]]
    return p


def M_rot(a): return Matrix.Rotation(a, 3, 'Z')


def mata(n, alto, radio, a, b, ancho=.028):
    p = Pieza()
    for i in range(n):
        h = alto * azar(.6, 1.1); d = radio * math.sqrt(R.random()); g = azar(0, 6.28)
        t = azar(.8, 1.2)
        p.une(brizna(h, ancho * azar(.8, 1.3), h * azar(.2, .6), a, tuple(min(1, x * t) for x in b)),
              T(d * math.cos(g), d * math.sin(g), 0, rz=g + azar(-.9, .9)))
    return p


def flores(n, petalo, centro, radio=.42, alto=.42):
    p = mata(int(n * 1.0), alto * .75, radio, VERDE_O, (.16, .36, .17), .022)
    for i in range(n):
        d = radio * math.sqrt(R.random()); g = azar(0, 6.28); h = alto * azar(.65, 1.1); r = azar(.055, .085)
        x, y = d * math.cos(g), d * math.sin(g)
        p.une(brizna(h, .008, .02, VERDE_O, (.15, .34, .15), .7), T(x, y, 0, rz=g))
        k = 5; vs = [(0, 0, 0)]; cs = [(*centro, .7)]
        for j in range(k):
            for da, rr in ((-.42, .75), (.0, 1.05), (.42, .75)):
                q = 2 * math.pi * j / k + da; vs.append((r * rr * math.cos(q), r * rr * math.sin(q), r * .28)); cs.append((*petalo, .7))
        fs = [[0, 1 + 3 * j, 2 + 3 * j, 3 + 3 * j] for j in range(k)]
        f = Pieza(); f.pon(vs, fs, 'Planta', cs)
        p.une(f, T(x + .02 * math.cos(g), y + .02 * math.sin(g), h, rx=azar(-.5, .5), ry=azar(-.5, .5), rz=azar(0, 6)))
    return p


def copa(p, c, r, n, a, b, tam=.34):
    """Nube de hojas sueltas: esfera con hojas grandes mirando hacia fuera y nucleo oscuro."""
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=1, radius=r * .70)
    for v in bm.verts: v.co *= azar(.86, 1.12); v.co.z *= .8
    nuc = de_bmesh(bm, 'Planta', True); nuc.c = [(*tuple(x * .8 for x in a), .15)] * len(nuc.v)
    p.une(nuc, T(*c)); n = int(n * 1.9); tam *= 1.18
    for i in range(n):
        z = 1 - 2 * (i + .5) / n; g = i * 2.39996 + azar(-.2, .2); q = math.sqrt(max(0, 1 - z * z))
        d = V((q * math.cos(g), q * math.sin(g), z)); o = V(c) + V((d.x * r, d.y * r, d.z * r * .82)) * azar(.82, 1.03)
        L = tam * azar(.75, 1.3)
        luz = .5 + .5 * d.z; k0 = mezcla(a, b, luz * .7); k1 = tuple(min(1, x * azar(.85, 1.2)) for x in mezcla(a, b, .25 + luz * .75))
        # la hoja se acuesta como escama sobre la copa, con la punta algo levantada y caida
        lado = V((azar(-1, 1), azar(-1, 1), azar(-1.3, .4))); lado -= d * lado.dot(d)
        eje = (lado.normalized() + d * azar(.15, .8)).normalized(); y = d.cross(eje).normalized(); zz = eje.cross(y)
        M = Matrix.Translation(o) @ Matrix((eje, y, zz)).transposed().to_4x4()
        h = Pieza(); h.pon([(-L * .3, 0, 0), (L * .3, -L * .42, .06), (L, 0, -.05), (L * .3, L * .42, .06)], [[0, 1, 2, 3]], 'Planta',
                           [(*k0, .4), (*k1, .5), (*k1, .6), (*k1, .5)], True)
        p.une(h, M)


def arbol(a, b, alto=7.5, sem=1, copas=8, tronco='Corteza'):
    p = Pieza(); ejes = [V((0, 0, -.3))]; d = V((azar(-.1, .1), azar(-.1, .1), 1))
    for i in range(5):
        ejes.append(ejes[-1] + d.normalized() * alto * .13); d += V((azar(-.28, .28), azar(-.28, .28), 0))
    for i in range(5):
        r0, r1 = .36 * (1 - i * .15) + (.22 if i == 0 else 0), .36 * (1 - (i + 1) * .15)
        q = (ejes[i + 1] - ejes[i]); M = Matrix.Translation(ejes[i]) @ q.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        p.une(torno([(r0, 0), (r1, q.length * 1.05)], 7, tronco), M)
    top = ejes[-1]
    for i in range(5):
        g = i * 2.4 + azar(-.3, .3); f = ejes[2 + i % 3]
        t = f + V((math.cos(g), math.sin(g), .85)) * alto * azar(.2, .27)
        p.une(barra(f, t, .09, tronco, 5))
        copa(p, t, alto * azar(.145, .19), 40, a, b, alto * .055)
    copa(p, top + V((0, 0, alto * .13)), alto * .23, 60, a, b, alto * .055)
    copa(p, top + V((alto * .1, -alto * .06, -.1)), alto * .17, 40, a, b, alto * .055)
    return p


# ---------------------------------------------------------------- piedra, fuego y caminos
def lampara(p, x, y, z, e=1.):
    """Farol colgante con cristal encendido, colgado desde z."""
    p.une(barra((x, y, z), (x, y, z - .18 * e), .018, 'Hierro', 4))
    p.une(torno([(.02, .62), (.24, .46), (.20, .44)], 6, 'Hierro', False), T(x, y, z - .78 * e, s=e))
    p.une(torno([(.13, 0), (.17, .22), (.15, .44)], 6, 'Luz_calida', False), T(x, y, z - .78 * e, s=e))
    p.une(torno([(.10, -.08), (.17, -.02), (.15, .02)], 6, 'Hierro', False), T(x, y, z - .78 * e, s=e))
    for i in range(6):
        a = i * math.pi / 3
        p.une(barra((x + .165 * e * math.cos(a), y + .165 * e * math.sin(a), z - .80 * e), (x + .185 * e * math.cos(a), y + .185 * e * math.sin(a), z - .32 * e), .013, 'Hierro', 3))


def tela(p, ancho, largo, x, y, z, mat='Tela_teal'):
    vs = []; n = 6
    for i in range(n + 1):
        t = i / n; w = ancho * (1 - .1 * t) / 2; o = .06 * math.sin(t * 5)
        for s in (-1, 0, 1): vs.append((x + s * w, y - .03 + o * (.4 if s else 1), z - largo * t - (.0 if s == 0 or i < n else -.35)))
    fs = []
    for i in range(n):
        q = i * 3; fs += [[q, q + 3, q + 4, q + 1], [q + 1, q + 4, q + 5, q + 2]]
    p.pon(vs, fs, mat, None, True); p.pon([(a, b + .035, c) for a, b, c in vs], [f[::-1] for f in fs], mat, None, True)


def aro(p, r, x, y, z, mat='Cobre', g=.045):
    n = 14; vs = []; fs = []
    for i in range(n):
        a = 2 * math.pi * i / n
        for rr, yy in ((r - g, 0), (r, -g), (r + g, 0), (r, g)): vs.append((x + rr * math.cos(a), y + yy, z + rr * math.sin(a)))
    for i in range(n):
        for k in range(4):
            j = (i + 1) % n; fs.append([i * 4 + k, i * 4 + (k + 1) % 4, j * 4 + (k + 1) % 4, j * 4 + k])
    p.pon(vs, fs, mat, None, True)


def aguja(p, x, y, z, r, h, mat='Piedra_musgo'):
    p.une(torno([(r * 1.35, 0), (r * 1.35, .18), (r, .22), (r * .55, h * .5), (.03, h)], 4, mat, False, math.pi / 4), T(x, y, z))


def pilar(p, x, y, lado, alto, h=.72, mat='Piedra_musgo'):
    z = -.4
    while z < alto - .05:
        k = min(h * azar(.85, 1.1), alto - z)
        p.une(bloque(lado * azar(.95, 1.05), lado * azar(.95, 1.05), k, mat, .025, .07), T(x, y, z, rz=azar(-.03, .03))); z += k


def puerta_luna():
    p = Pieza(); a, z0, lado = 3.4, 5.2, 1.7            # medio vano, arranque del arco, grosor
    for s in (-1, 1):
        x = s * (a + lado / 2)
        p.une(bloque(lado * 1.5, lado * 1.5, .9, 'Piedra_musgo', .04, .1), T(x, 0, -.4))
        p.une(bloque(lado * 1.22, lado * 1.22, .45, 'Piedra_musgo', .03, .08), T(x, 0, .5))
        pilar(p, x, 0, lado, z0 + 2.6)
        p.une(bloque(lado * 1.28, lado * 1.28, .4, 'Piedra_musgo', .02, .08), T(x, 0, z0 + 2.6))
        aguja(p, x, 0, z0 + 3.0, .72, 3.4)
        for q in (-1, 1): aguja(p, x + q * .72, -.72, z0 + 3.0, .2, 1.3); aguja(p, x + q * .72, .72, z0 + 3.0, .2, 1.3)
        for q in (-1, 1): p.une(torno([(.2, 0), (.2, .2), (.13, .3), (.12, 4.4), (.2, 4.55), (.2, 4.8)], 8, 'Piedra_musgo'), T(s * (a - .05), q * .62, .5))
        tela(p, 1.05, 4.0, x, -lado / 2 - .1, z0 + 1.6); aro(p, .30, x, -lado / 2 - .2, z0 + .35)
        p.une(barra((x - .7, -lado / 2 - .1, z0 + 1.62), (x + .7, -lado / 2 - .1, z0 + 1.62), .045, 'Hierro'))
        # contrafuerte bajo que muere en el terreno
        for k in range(4): p.une(bloque(1.5, 1.15, 2.9 - k * .62, 'Piedra_musgo', .05, .1), T(s * (a + lado + .75 + k * 1.45), 0, -.6, rz=azar(-.05, .05)))
    # arco apuntado: dos arcos de circulo con centro en el arranque contrario
    n = 9; rad = 2 * a * 1.0
    for s in (-1, 1):
        cx = -s * a
        g1 = math.acos(a / rad)
        for i in range(n):
            g = g1 * (i + .5) / n; rr = rad + .42
            w = rad * g1 / n * 1.12
            p.une(bloque(.95, 1.35, w, 'Piedra_musgo', .02, .06), T(cx + s * rr * math.cos(g), 0, z0 + rr * math.sin(g)) @ Matrix.Rotation(-s * g, 4, 'Y') @ T(z=-w / 2))
            rr = rad + 1.15
            if i > 1: p.une(bloque(.75, 1.05, w * 1.1, 'Piedra_musgo', .03, .06), T(cx + s * rr * math.cos(g), 0, z0 + rr * math.sin(g)) @ Matrix.Rotation(-s * g, 4, 'Y') @ T(z=-w / 2))
    p.une(bloque(1.0, 1.5, 1.2, 'Piedra_musgo', .02, .08), T(0, 0, z0 + rad * math.sin(math.acos(a / rad)) + .1)); aguja(p, 0, 0, z0 + rad * .866 + 1.2, .42, 2.0)
    return p


def murete(largo=6.4):
    p = Pieza(); x = -largo / 2
    while x < largo / 2 - .3:
        w = min(azar(.8, 1.3), largo / 2 - x); p.une(bloque(w * .98, .85, azar(.75, .95) + .4, 'Piedra_musgo', .035, .08), T(x + w / 2, azar(-.05, .05), -.4))
        if R.random() < .7: p.une(bloque(w * .8, .7, azar(.3, .45), 'Piedra_musgo', .035, .08), T(x + w / 2, azar(-.05, .05), .5, rz=azar(-.1, .1)))
        x += w
    for i in range(5): p.une(roca(azar(.2, .4), azar(.2, .35), azar(.2, .3), 'Piedra_musgo', 1, .2, i + 40), T(azar(-largo / 2, largo / 2), azar(-.9, -.6), -.05))
    return p


def brasero():
    p = Pieza()
    p.une(bloque(1.15, 1.15, .75, 'Piedra_musgo', .03, .08), T(0, 0, -.4)); p.une(bloque(.86, .86, .62, 'Piedra_musgo', .025, .07), T(0, 0, .35, rz=.05))
    p.une(bloque(1.05, 1.05, .2, 'Piedra_musgo', .02, .05), T(0, 0, .97))
    p.une(torno([(.16, 1.15), (.22, 1.22), (.50, 1.40), (.60, 1.62), (.52, 1.62), (.42, 1.46)], 10, 'Hierro'))
    p.une(torno([(.0, 1.52), (.45, 1.50)], 10, 'Brasa'))
    for i in range(5):
        a = i * 1.257; p.une(barra((.55 * math.cos(a), .55 * math.sin(a), 1.5), (.68 * math.cos(a), .68 * math.sin(a), 1.86), .03, 'Hierro', 4))
    for i in range(6): p.une(roca(.13, .13, .11, 'Brasa' if i % 2 else 'Carbon', 1, .3, i + 9), T(.25 * math.cos(i), .25 * math.sin(i), 1.5))
    return p


def llama(alto=1.0):
    """Fuego macizo de tres lenguas; pivote en la base. El juego la estira y la gira."""
    p = Pieza()
    for i, (dx, dy, e, mat) in enumerate(((0, 0, 1, 'Fuego_llama'), (.16, .06, .68, 'Fuego_llama'), (-.13, .1, .6, 'Fuego_llama'), (.02, -.02, .62, 'Fuego_nucleo'))):
        f = torno([(.02, 0), (.24, .14), (.27, .32), (.17, .6), (.08, .85), (.0, 1.1)], 7, mat)
        for v in f.v: v.x += .09 * math.sin(v.z * 5 + i * 2); v.y += .07 * math.cos(v.z * 4 + i)
        p.une(f, T(dx, dy, -.02 * i, rz=i * 1.3, s=(e * 1.05 if i < 3 else .75, e if i < 3 else .75, alto * e)))
    return p


def farol_alto():
    p = Pieza()
    p.une(bloque(.8, .8, .6, 'Piedra_musgo', .025, .07), T(0, 0, -.3)); p.une(bloque(.56, .56, .5, 'Piedra_musgo', .02, .06), T(0, 0, .3))
    p.une(torno([(.12, .8), (.075, 1.0), (.06, 3.6), (.1, 3.7), (.05, 3.8), (.01, 4.25)], 8, 'Hierro'))
    for s in (-1, 1):
        q = [(0, 3.15), (.35, 3.45), (.72, 3.55), (.92, 3.42)]
        for a, b in zip(q, q[1:]): p.une(barra((s * a[0], 0, a[1]), (s * b[0], 0, b[1]), .032, 'Hierro', 5))
        lampara(p, s * .88, 0, 3.44, 1.05)
    tela(p, .5, 1.25, 0, -.08, 2.75); aro(p, .14, 0, -.14, 2.35, g=.026)
    return p


def farol_muro():
    p = Pieza(); p.une(barra((0, .1, 0), (0, -.6, .1), .035, 'Hierro', 5)); p.une(barra((0, .05, -.45), (0, -.5, .05), .025, 'Hierro', 4))
    p.une(bloque(.22, .08, .7, 'Hierro', .0, .02), T(0, .08, -.55)); lampara(p, 0, -.55, .08); return p


def pilar_camino():
    p = Pieza(); p.une(bloque(1.15, 1.15, .7, 'Piedra_musgo', .03, .09), T(0, 0, -.4)); pilar(p, 0, 0, .78, 3.0, .62)
    p.une(bloque(1.06, 1.06, .28, 'Piedra_musgo', .02, .06), T(0, 0, 3.0)); aguja(p, 0, 0, 3.28, .4, 1.1)
    tela(p, .62, 1.9, 0, -.44, 2.75); aro(p, .18, 0, -.5, 2.2, g=.03); return p


def losas(n, w, sem):
    """Piedras irregulares de camino, casi a ras del suelo, en un parche de 3 x w metros."""
    p = Pieza(); q = []
    for k in range(600):
        if len(q) >= n: break
        r = azar(.28, .58); x, y = azar(-w / 2, w / 2), azar(-1.5, 1.5)
        if all((x - a) ** 2 + (y - b) ** 2 > (r + c) ** 2 * .82 for a, b, c in q): q.append((x, y, r))
    for i, (x, y, r) in enumerate(q):
        m = R.randint(6, 8); g0 = azar(0, 6); vs = []; h = azar(.05, .11)
        pol = [(r * azar(.82, 1.12) * math.cos(g0 + 2 * math.pi * j / m), r * azar(.72, 1.0) * math.sin(g0 + 2 * math.pi * j / m)) for j in range(m)]
        vs += [(a * 1.02, b * 1.02, -.16) for a, b in pol] + [(a, b, h * .55) for a, b in pol] + [(a * .86, b * .86, h + azar(-.012, .012)) for a, b in pol]
        fs = [[j, (j + 1) % m, m + (j + 1) % m, m + j] for j in range(m)] + [[m + j, m + (j + 1) % m, 2 * m + (j + 1) % m, 2 * m + j] for j in range(m)] + [[2 * m + j for j in range(m)]]
        s = Pieza(); s.pon(vs, fs, 'Losa'); p.une(s, T(x, y, 0, rx=azar(-.04, .04), ry=azar(-.04, .04)))
    return p


def risco(ancho, alto, fondo, sem):
    """Pared de roca en repisas redondeadas, con musgo arriba de cada una (lo pone el sombreador)."""
    p = Pieza(); pisos = 4
    for k in range(pisos):
        t = k / (pisos - 1); n = max(3, round((5 - k * .6) * ancho / 14))
        for i in range(n):
            u = (i + .5) / n - .5
            rx = ancho / n * azar(.62, .85); rz = alto / pisos * azar(.75, 1.0); ry = fondo * azar(.30, .42)
            x = u * ancho * (1 - .22 * t) + azar(-.5, .5); y = fondo * (-.18 + .42 * t) + azar(-.5, .5)
            z = alto * t * .74 - alto * .12 + azar(-.4, .4)
            p.une(roca(rx, ry, rz * 1.15, 'Roca_musgo', 3, .34, sem * 31 + k * 7 + i, .9), T(x, y, z, rz=azar(-.35, .35)))
    return p


def puente_arco():
    """Puente de piedra de 20 m con arco, pretiles, cuatro faroles y pilas hondas para gargantas."""
    p = Pieza(); L, W = 20., 5.2; n = 16
    def zc(x): return .62 * (1 - (2 * x / L) ** 2)            # lomo suave
    for i in range(n):                                        # tablero (sin huecos) por dovelas
        x0, x1 = -L / 2 + L * i / n, -L / 2 + L * (i + 1) / n
        a = lambda x: zc(x); b = lambda x: min(a(x) - .55, -3.4 + 3.1 * math.sqrt(max(0, 1 - (x / 7.4) ** 2))) if abs(x) < 7.4 else -4.6
        vs = [(x0, -W / 2, a(x0)), (x1, -W / 2, a(x1)), (x1, W / 2, a(x1)), (x0, W / 2, a(x0)), (x0, -W / 2, b(x0)), (x1, -W / 2, b(x1)), (x1, W / 2, b(x1)), (x0, W / 2, b(x0))]
        p.pon(vs, [[0, 1, 2, 3], [7, 6, 5, 4], [4, 5, 1, 0], [6, 7, 3, 2]], 'Piedra_musgo')
    for i in range(20):                                       # losas del paso
        for j in range(5): p.une(bloque(L / 20 * .95, W / 5 * .84, .1, 'Losa', .012, .03), T(-L / 2 + L * (i + .5) / 20, (j - 2) * W / 5 * .86, zc(-L / 2 + L * (i + .5) / 20) - .02, ry=0))
    for s in (-1, 1):
        for i in range(14):
            x = -L / 2 + L * (i + .5) / 14; p.une(bloque(L / 14 * .98, .5, .85, 'Piedra_musgo', .02, .07), T(x, s * (W / 2 - .12), zc(x) - .1))
            if i % 2: p.une(bloque(L / 14 * .6, .6, .2, 'Piedra_musgo', .02, .05), T(x, s * (W / 2 - .12), zc(x) + .75))
        for x in (-L / 2 + .5, L / 2 - .5):
            pilar(p, x, s * (W / 2 - .05), .85, 1.75); p.une(bloque(1.05, 1.05, .2, 'Piedra_musgo', .02, .05), T(x, s * (W / 2 - .05), 1.75))
            p.une(barra((x, s * (W / 2 - .05), 1.9), (x, s * (W / 2 - .05), 3.3), .05, 'Hierro')); lampara(p, x, s * (W / 2 - .05), 3.45, 1.25)
        for x in (-8.7, 8.7): p.une(bloque(2.8, .9, 22, 'Piedra_musgo', .05, .12), T(x, s * (W / 2 - .3), -25))
    for x in (-8.7, 8.7): p.une(bloque(2.5, W - .6, 22, 'Piedra_musgo', .05, .1), T(x, 0, -25))
    return p


def cristal_lunar():
    p = Pieza()
    for i in range(7):
        h = azar(.6, 1.9) * (1.5 if i == 0 else 1); r = h * .13; a = i * .9; d = 0 if i == 0 else azar(.25, .55)
        p.une(torno([(r * .8, -.2), (r, h * .55), (r * .85, h * .78), (.0, h)], 6, 'Cristal_lunar', False), T(d * math.cos(a), d * math.sin(a), 0, rx=azar(-.35, .35), ry=azar(-.35, .35)))
    p.une(roca(.7, .6, .3, 'Roca_musgo', 1, .3, 77)); return p


def cartel():
    p = Pieza(); p.une(barra((0, 0, -.3), (0, 0, 2.7), .085, 'Madera_oscura', 6)); p.une(roca(.35, .33, .2, 'Piedra_musgo', 1, .2, 5))
    for i, (z, g) in enumerate(((2.3, .0), (1.85, 2.2))):
        b = bloque(1.25, .07, .3, 'Madera', .012, .0)
        b.pon([(.62, -.035, 0), (.9, 0, .15), (.62, -.035, .3), (.62, .035, 0), (.62, .035, .3)], [[0, 1, 2], [4, 1, 3], [3, 1, 0], [2, 1, 4]], 'Madera')
        p.une(b, T(0, 0, z, rz=g) @ T(.5, -.1, 0))
    p.une(barra((0, 0, 2.55), (-.5, 0, 2.62), .025, 'Hierro', 4)); lampara(p, -.48, 0, 2.62, .8); return p


def borde():
    """Grupo ya armado para orillas de camino: hojon + helecho + hierba + flores + piedra."""
    p = Pieza(); p.une(hojon(9, .95), T(-.5, .25)); p.une(helecho(7, .95), T(.6, .35)); p.une(mata(14, .5, .5, VERDE_O, (.24, .42, .2)), T(.1, -.45))
    p.une(flores(7, (.93, .94, .98), (.95, .75, .25), .3, .36), T(-.25, -.6)); p.une(roca(.32, .27, .26, 'Piedra_musgo', 1, .3, 12), T(.85, -.35)); return p


VEG, DEC, ROC, ACA, POB, RUI, ARB = 'vegetacion_suelo', 'decoracion', 'roca', 'acantilado', 'poblado', 'ruina', 'arbol'
KIT = {
    'planta_hojon_a': (lambda: hojon(11), VEG, 'ninguno'), 'planta_hojon_b': (lambda: hojon(8, .8), VEG, 'ninguno'),
    'helecho_denso': (lambda: helecho(), VEG, 'ninguno'),
    'mata_verde': (lambda: mata(15, .55, .42, VERDE_O, (.24, .43, .22)), VEG, 'ninguno'),
    'mata_dorada': (lambda: mata(15, .6, .42, (.12, .10, .045), (.62, .50, .22)), VEG, 'ninguno'),
    'mata_lunar': (lambda: mata(15, .6, .42, (.03, .09, .13), (.25, .62, .66)), VEG, 'ninguno'),
    'mata_otono': (lambda: mata(15, .5, .42, (.12, .05, .03), (.66, .27, .10)), VEG, 'ninguno'),
    'flores_blancas': (lambda: flores(9, (.93, .94, .98), (.95, .75, .25)), VEG, 'ninguno'),
    'flores_amarillas': (lambda: flores(9, (.98, .72, .16), (.80, .38, .06)), VEG, 'ninguno'),
    'flores_lunares': (lambda: flores(9, (.45, .85, 1.0), (.9, .97, 1.0)), VEG, 'ninguno'),
    'borde_denso': (borde, VEG, 'ninguno'),
    'arbol_teal': (lambda: arbol((.035, .13, .10), (.16, .42, .27), 7.5, 1), ARB, 'capsula'),
    'arbol_rojizo': (lambda: arbol((.17, .05, .035), (.66, .23, .10), 7.0, 2), ARB, 'capsula'),
    'arbol_ambar': (lambda: arbol((.20, .09, .03), (.85, .48, .12), 7.6, 3), ARB, 'capsula'),
    'arbol_lunar': (lambda: arbol((.06, .14, .25), (.50, .78, .95), 7.2, 4, tronco='Corteza_palida'), ARB, 'capsula'),
    'brasero_piedra': (brasero, DEC, 'capsula'), 'llama_grande': (lambda: llama(1.15), DEC, 'ninguno'),
    'farol_alto': (farol_alto, POB, 'capsula'), 'farol_muro': (farol_muro, DEC, 'ninguno'),
    'pilar_camino': (pilar_camino, RUI, 'capsula'), 'puerta_luna': (puerta_luna, RUI, 'malla'),
    'murete_musgo': (murete, RUI, 'caja'), 'cartel_farol': (cartel, DEC, 'capsula'),
    'losas_a': (lambda: losas(9, 3.4, 1), DEC, 'ninguno'), 'losas_b': (lambda: losas(9, 3.4, 2), DEC, 'ninguno'), 'losas_c': (lambda: losas(7, 3.4, 3), DEC, 'ninguno'),
    'piedra_musgo_a': (lambda: roca(1.1, .9, .85, 'Roca_musgo', 3, .3, 3), ROC, 'malla'), 'piedra_musgo_b': (lambda: roca(1.7, 1.3, 1.2, 'Roca_musgo', 3, .32, 8), ROC, 'malla'),
    'piedra_musgo_c': (lambda: roca(.6, .5, .42, 'Roca_musgo', 1, .3, 5).une(roca(.35, .4, .3, 'Roca_musgo', 1, .3, 6), T(.75, .25)), ROC, 'ninguno'),
    'risco_musgo_a': (lambda: risco(15, 11, 8, 1), ACA, 'malla'), 'risco_musgo_b': (lambda: risco(11, 14, 7, 2), ACA, 'malla'), 'risco_musgo_c': (lambda: risco(18, 7.5, 8, 3), ACA, 'malla'),
    'puente_arco': (puente_arco, POB, 'malla'), 'cristal_lunar': (cristal_lunar, DEC, 'ninguno'),
}
COLOR = {'Planta': (.2, .4, .2), 'Piedra_musgo': (.42, .39, .32), 'Roca_musgo': (.36, .34, .30), 'Losa': (.55, .48, .36), 'Hierro': (.09, .09, .10), 'Cobre': (.62, .33, .16),
         'Tela_teal': (.05, .23, .24), 'Fuego_llama': (1, .55, .15), 'Fuego_nucleo': (1, .85, .5), 'Brasa': (1, .3, .04), 'Carbon': (.05, .045, .04), 'Luz_calida': (1, .7, .35),
         'Cristal_lunar': (.45, .8, 1), 'Corteza': (.25, .18, .13), 'Corteza_palida': (.55, .55, .6), 'Madera': (.4, .28, .18), 'Madera_oscura': (.2, .14, .1)}


def exporta(nombre, p, cat, col):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    me = bpy.data.meshes.new(nombre); me.from_pydata(p.v, [], p.f)
    mats = sorted(set(p.m), key=p.m.index)
    for m in mats:
        x = bpy.data.materials.new(m); x.diffuse_color = (*COLOR[m], 1); me.materials.append(x)
    me.polygons.foreach_set('material_index', [mats.index(m) for m in p.m]); me.polygons.foreach_set('use_smooth', p.suave)
    if 'Planta' in mats:
        a = me.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
        for l in me.loops: a.data[l.index].color_srgb = p.c[l.vertex_index]
    me.update(); me.validate()
    o = bpy.data.objects.new(nombre, me); bpy.context.scene.collection.objects.link(o)
    if cat == ACA or cat == ROC:                                 # facetas marcadas en las rocas
        bm = bmesh.new(); bm.from_mesh(me)
        for e in bm.edges: e.smooth = not (len(e.link_faces) == 2 and e.calc_face_angle(0) > .62)
        bm.to_mesh(me); bm.free()
    bpy.ops.export_scene.fbx(filepath=f'{RAIZ}/Modelos/{nombre}.fbx', use_selection=False, object_types={'MESH'}, bake_space_transform=True, axis_forward='-Z', axis_up='Y',
                             add_leaf_bones=False, bake_anim=False, colors_type='SRGB', mesh_smooth_type='OFF' if 'Planta' in mats else 'EDGE', apply_scale_options='FBX_SCALE_ALL')
    mn = [min(v[i] for v in p.v) for i in range(3)]; mx = [max(v[i] for v in p.v) for i in range(3)]
    d = [round(mx[0] - mn[0], 2), round(mx[2] - mn[2], 2), round(mx[1] - mn[1], 2)]
    radio = {'arbol': .45, DEC: .5, POB: .45, RUI: .6}.get(cat, .5) if col == 'capsula' else 0
    return dict(nombre=nombre, archivo=f'Modelos/{nombre}.fbx', categoria=cat, dims=d, tris=sum(len(f) - 2 for f in p.f), materiales=mats, colisor=col, radio=radio,
                tamano=[d[0], d[1] - .4, d[2]] if col == 'caja' else [0, 0, 0], base_y=round(mn[2], 2), notas='Kit de la imagen meta (Tools/Blender/kit_meta.py)', jerarquia=[], orientacion='')


man = json.load(open(f'{RAIZ}/manifest.json', encoding='utf-8')); fichas = {m['nombre']: m for m in man['modelos']}
for i, (nombre, (fn, cat, col)) in enumerate(KIT.items()):
    if SOLO and nombre not in SOLO: continue
    R.seed(1000 + i); f = exporta(nombre, fn(), cat, col); fichas[nombre] = f; print('KIT', nombre, f['tris'], f['dims'])
man['modelos'] = list(fichas.values())
open(f'{RAIZ}/manifest.json', 'w', encoding='utf-8', newline='\n').write(json.dumps(man, ensure_ascii=False, indent=1))
