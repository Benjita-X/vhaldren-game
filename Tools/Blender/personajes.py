"""Personajes jugables de Vhaldren: uno por linaje, modelados aquí y pegados al esqueleto que ya usa el
combate (KayKit), así corren, disparan y esquivan con las animaciones que existen.
Uso: python3 Tools/Blender/personajes.py <carpeta Assets/Resources/Personajes>   (solo numpy, sin Blender)
Medidas en metros, z arriba, mirando a -y, en la pose de reposo del esqueleto."""
import sys, struct, numpy as np
HUESOS = {'hips': (0, 0, .4057), 'spine': (0, 0, .5976), 'chest': (0, 0, .9726), 'head': (0, 0, 1.2414)}
for s, l in ((1, 'l'), (-1, 'r')):
    HUESOS.update({f'upperarm.{l}': (s*.212, 0, 1.1068), f'lowerarm.{l}': (s*.4535, .0139, 1.1068), f'hand.{l}': (s*.787, 0, 1.1068),
                   f'upperleg.{l}': (s*.1709, 0, .5193), f'lowerleg.{l}': (s*.1709, -.0079, .2923), f'foot.{l}': (s*.1709, .0186, .1452)})
NOM = list(HUESOS); IX = {n: i for i, n in enumerate(NOM)}
def ss(a, b, x): t = np.clip((x-a)/(b-a), 0, 1); return t*t*(3-2*t)
def tronco(v):                       # reparte el peso entre cadera, columna y pecho según la altura
    z = v[:, 2]; a = ss(.52, .68, z); b = ss(.88, 1.02, z); lo = z < .8
    return np.where(lo, IX['hips'], IX['spine']), np.where(lo, IX['spine'], IX['chest']), np.where(lo, 1-a, 1-b)
def rigido(n): return lambda v: (np.full(len(v), IX[n]), np.full(len(v), IX[n]), np.ones(len(v)))
def cadena(h, eje, cortes):          # h: huesos de una extremidad; cortes: dónde pasa de uno a otro
    def f(v):
        t = np.abs(v[:, eje]) if eje == 0 else -v[:, 2]; a = np.full(len(v), IX[h[0]]); b = a.copy(); w = np.ones(len(v))
        for i, c in enumerate(cortes):
            m = t > c-.05; k = ss(c-.05, c+.05, t); a = np.where(m, IX[h[i]], a); b = np.where(m, IX[h[i+1]], b); w = np.where(m, 1-k, w)
        return a, b, w
    return f
class Malla:
    def __init__(s): s.b = []; s.n = 0; s.v, s.no, s.c, s.u, s.k, s.f = [], [], [], [], [], []
    def rejilla(s, P, color, peso, met=0., bri=.25, emi=0., aire=0., cierra=True):
        """P: (filas, columnas, 3). color: rgb o (filas, columnas, 3)."""
        R, C = P.shape[:2]; i, j = np.meshgrid(np.arange(R-1), np.arange(C if cierra else C-1), indexing='ij'); j2 = (j+1) % C
        q = np.stack([i*C+j, i*C+j2, (i+1)*C+j2, (i+1)*C+j], -1).reshape(-1, 4); f = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])
        v = P.reshape(-1, 3).astype(float); fn = np.cross(v[f[:, 1]]-v[f[:, 0]], v[f[:, 2]]-v[f[:, 0]]); no = np.zeros_like(v)
        for k in range(3): np.add.at(no, f[:, k], fn)
        if cierra and np.sum((v-v.mean(0))*no) < 0: f = f[:, ::-1]; no = -no
        no /= np.linalg.norm(no, axis=1, keepdims=True)+1e-9; n = len(v)
        c = np.broadcast_to(np.asarray(color, float), P.shape).reshape(-1, 3); a = np.broadcast_to(aire, (R, C)).ravel(); e = np.broadcast_to(emi, (R, C)).ravel()
        A, B, w = peso(v); s.v.append(v); s.no.append(no); s.c.append(c); s.u.append(np.stack([e, a, np.full(n, met), np.full(n, bri)], 1)); s.k.append(np.stack([A, B, w], 1)); s.f.append(f+s.n); s.n += n
    def elip(s, c, r, color, peso, nu=16, nv=10, **k):
        t, p = np.meshgrid(np.linspace(0.001, np.pi-.001, nv), np.arange(nu)/nu*2*np.pi, indexing='ij')
        s.rejilla(np.array(c)+np.stack([np.sin(t)*np.cos(p), np.sin(t)*np.sin(p), np.cos(t)], -1)*np.array(r), color, peso, **k)
    def tubo(s, pts, rad, color, peso, n=12, sub=5, **k):
        pts = np.array(pts, float); rad = np.array([np.atleast_1d(r) if np.ndim(r) else np.array([r, r]) for r in rad], float); m = len(pts); t = np.linspace(0, m-1, (m-1)*sub+1)
        def cr(a):
            i = np.clip(t.astype(int), 0, m-2); u = (t-i)[:, None]; g = lambda j: a[np.clip(j, 0, m-1)]
            return .5*((2*g(i))+(-g(i-1)+g(i+1))*u+(2*g(i-1)-5*g(i)+4*g(i+1)-g(i+2))*u**2+(-g(i-1)+3*g(i)-3*g(i+1)+g(i+2))*u**3)
        c, r = cr(pts), np.maximum(cr(rad), .001); d = np.gradient(c, axis=0); d /= np.linalg.norm(d, axis=1, keepdims=True)+1e-9
        ref = np.array([0, 1., 0]) if abs(d[:, 1]).max() < .9 else np.array([1., 0, 0]); x = np.cross(ref, d); x /= np.linalg.norm(x, axis=1, keepdims=True)+1e-9; y = np.cross(d, x)
        a = np.arange(n)/n*2*np.pi; P = c[:, None]+x[:, None]*np.cos(a)[None, :, None]*r[:, None, :1]+y[:, None]*np.sin(a)[None, :, None]*r[:, None, 1:]
        P = np.concatenate([np.repeat(c[:1, None], n, 1), P, np.repeat(c[-1:, None], n, 1)]); s.rejilla(P, color, peso, **k)
    def anillo(s, c, R, r, color, peso, nx=22, inc=0., **k):
        a, b = np.meshgrid(np.arange(nx+1)/nx*2*np.pi, np.arange(7)/7*2*np.pi, indexing='ij'); q = np.stack([np.cos(a)*(R[0]+r*np.cos(b)), np.sin(a)*(R[1]+r*np.cos(b)), r*np.sin(b)], -1)
        q[..., 2] += q[..., 1]*inc; s.rejilla(np.array(c)+q, color, peso, **k)
    def guardar(s, ruta):
        v, no, c, u, k, f = (np.concatenate(x) for x in (s.v, s.no, s.c, s.u, s.k, s.f))
        with open(ruta, 'wb') as o:
            o.write(struct.pack('<iiii', 0x31504856, len(NOM), len(v), len(f)*3))
            for n in NOM: o.write(struct.pack('<16s3f', n.encode(), *HUESOS[n]))
            o.write(np.concatenate([v, no, np.clip(c, 0, 1), u, k], 1).astype('<f4').tobytes()); o.write(f.astype('<i4').tobytes())
        return len(v), len(f)

def adulto(M, k=.84):                 # cabeza más chica: proporción de adulto, como en la imagen meta
    for i, (v, p) in enumerate(zip(M.v, M.k)):
        if np.all((p[:, 0] == IX['head']) & (p[:, 2] > .99)): c = np.array([0, 0, 1.23]); M.v[i] = c+(v-c)*[k, k, k*1.03]
def acabado(M):                      # hendiduras más oscuras, cantos gastados y manchas suaves en el color
    for i, (v, n, c, u, f) in enumerate(zip(M.v, M.no, M.c, M.u, M.f)):
        f = f-f.min(); a = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]); a = np.concatenate([a, a[:, ::-1]]); d = v[a[:, 1]]-v[a[:, 0]]
        l = np.linalg.norm(d, axis=1)+1e-6; h = np.sum(d*n[a[:, 0]], 1)/l; s = np.zeros(len(v)); m = np.zeros(len(v)); np.add.at(s, a[:, 0], h); np.add.at(m, a[:, 0], 1.); s /= m+1e-6   # >0 hueco, <0 canto
        g = np.sin(v[:, 0]*23+np.sin(v[:, 2]*17)*1.7)*np.sin(v[:, 2]*19+v[:, 1]*13)*.06; suelo = ss(.42, .05, v[:, 2])*.28
        q = np.clip(1-np.clip(s, 0, .5)*1.5+np.clip(-s-.12, 0, .4)*.55+g-suelo, .45, 1.30)
        M.c[i] = np.where((u[:, 0] > .3)[:, None], c, c*q[:, None])

def personaje(piel=(.78, .56, .42), tela=(.13, .24, .26), cuero=(.27, .16, .10), metal=(.62, .38, .20), ribete=(.50, .17, .10), capa=(.07, .31, .33), largo=.10, capucha=True,
              bufanda=(.95, .36, .08), pelo=None, melena=0., ojos=(.12, .09, .07), brillo=0., hombreras=1., cuernos=None, orejas=None, hocico=False, cola=None, halo=None, alas=None, huesos=False,
              tunica=.30, cuello=0., ancho=1., garras=False, runas=None, barba=None, corona=None):
    M = Malla(); osc = lambda c, k: tuple(np.array(c)*k); an = ancho; H = rigido('head'); PE = rigido('chest')
    # tronco y faldón
    z = np.array([.44, .52, .60, .70, .82, .94, 1.04, 1.12, 1.18, 1.22]); rx = np.array([.20, .225, .21, .185, .205, .245, .262, .235, .15, .09])*an; ry = np.array([.15, .17, .16, .15, .165, .185, .185, .165, .115, .085])*an
    if huesos: rx[3:5] *= .72; ry[3:5] *= .72
    M.tubo([(0, .01, q) for q in z], list(zip(rx, ry)), tela, tronco, n=20, sub=3, bri=.15)
    a, t = np.meshgrid(np.arange(28)/28*2*np.pi, np.linspace(0, 1, 8), indexing='xy'); pl = 1+.05*np.cos(a*9)*t; base = .64-(.64-tunica)*t
    fx, fy = (.205+.13*t)*an*pl, (.165+.12*t)*an*pl; P = np.stack([np.cos(a)*fx, .01+np.sin(a)*fy, base], -1); C = np.where((t > .84)[..., None], ribete, osc(tela, .9)); M.rejilla(P, C, rigido('hips'), bri=.15, aire=t*.10)
    M.anillo((0, .01, .635), (.212*an, .172*an), .026, cuero, rigido('hips'), bri=.35); M.elip((0, -.175*an, .635), (.045, .022, .04), metal, rigido('hips'), met=.9, bri=.6)
    M.tubo([(-.20*an, -.10, 1.12), (0, -.20*an, .90), (.17*an, -.13, .66)], [(.03, .014)]*3, cuero, tronco, bri=.3); M.elip((.20*an, -.02, .56), (.06, .055, .07), osc(cuero, 1.2), rigido('hips'), bri=.3)
    if huesos:
        for i in range(4): M.anillo((0, -.01, .80+i*.075), (.20+.012*i, .175), .017, piel, tronco, inc=.12, bri=.2)
    if runas is not None:
        for i in range(3): M.elip((0, -.185*an-.004, .98-i*.10), (.016, .012, .030), runas, tronco, emi=1.)
    # piernas y botas
    for s, l in ((1, 'l'), (-1, 'r')):
        w = cadena([f'upperleg.{l}', f'lowerleg.{l}', f'foot.{l}'], 2, [-.2923, -.1452]); x = s*.1709
        M.tubo([(s*.13, 0, .56), (x, -.004, .44), (x, -.008, .30), (x, .006, .20)], [.115*an, .105*an, .085*an, .078*an], osc(tela, .88) if not huesos else piel, w, bri=.12)
        M.tubo([(x, 0, .29), (x, .008, .20), (x, .012, .10), (x, .0, .03)], [.098, .088, .082, .085], cuero, w, bri=.35); M.anillo((x, -.004, .285), (.098, .098), .017, osc(cuero, 1.5), rigido(f'lowerleg.{l}'), nx=14, bri=.3)
        M.elip((x, -.085, .045), (.075, .15, .05), osc(cuero, .85), rigido(f'foot.{l}'), bri=.35)
        # brazos
        w = cadena([f'upperarm.{l}', f'lowerarm.{l}', f'hand.{l}'], 0, [.4535, .787]); y = 1.1068
        M.tubo([(s*.14, 0, y-.01), (s*.24, 0, y), (s*.36, .006, y), (s*.4535, .012, y), (s*.58, .008, y), (s*.72, 0, y), (s*.80, 0, y)], [.07*an, .088*an, .078*an, .068, .064, .052, .047], tela if not huesos else piel, w, bri=.12)
        M.tubo([(s*.52, .010, y), (s*.60, .008, y), (s*.71, .002, y), (s*.755, 0, y)], [.078, .074, .066, .072], cuero, rigido(f'lowerarm.{l}'), bri=.35)
        for q in (.545, .735): M.anillo((0, 0, 0), (.001, .001), .0005, metal, rigido(f'lowerarm.{l}'), nx=3); M.tubo([(s*(q-.012), .004, y), (s*(q+.012), .004, y)], [.081 if q < .6 else .074]*2, metal, rigido(f'lowerarm.{l}'), met=.9, bri=.6, sub=1)
        m = osc(cuero, .8) if not (garras or huesos) else piel; M.elip((s*.845, 0, y-.006), (.072, .055, .040), m, rigido(f'hand.{l}'), nu=12, nv=8, bri=.3); M.tubo([(s*.815, -.035, y), (s*.832, -.066, y-.030), (s*.862, -.066, y-.080)], [.022, .021, .014], m, rigido(f'hand.{l}'), n=8, sub=2)
        for d in range(3):             # dedos cerrados alrededor del mango (handslot: x .883, z 1.049)
            yy = (d-1)*.036; M.tubo([(s*.885, yy, y+.004), (s*.938, yy, y-.010), (s*.952, yy, y-.058), (s*.915, yy, y-.098), (s*.872, yy, y-.094)], [.021, .021, .020, .018, .013], m, rigido(f'hand.{l}'), n=8, sub=2)
            if garras: M.tubo([(s*.945, yy, y-.030), (s*.985, yy, y-.075), (s*.975, yy, y-.125)], [.014, .010, .001], (.12, .10, .10), rigido(f'hand.{l}'), n=6, sub=2, bri=.6)
        if hombreras > 0:
            for i in range(3):
                r = (.150-.018*i)*hombreras; t, p = np.meshgrid(np.linspace(.001, 1.65, 7), np.arange(16)/16*2*np.pi, indexing='ij')
                q = np.stack([np.sin(t)*np.cos(p)*r*1.05, np.sin(t)*np.sin(p)*r*1.08, np.cos(t)*r*.86], -1); g = s*(.30+.42*i); X = q[..., 0]*np.cos(g)+q[..., 2]*np.sin(g); Z = -q[..., 0]*np.sin(g)+q[..., 2]*np.cos(g)
                M.rejilla(np.stack([s*(.235+.055*i)+X, q[..., 1], y+.025-.028*i+Z], -1), np.where((t > 1.42)[..., None], osc(metal, .5), osc(metal, 1-.08*i)), rigido(f'upperarm.{l}'), met=.85, bri=.55)
        # detalle: rodillera, hebillas de la bota y puño de la manga
        if not huesos and tunica > .12: M.elip((x, -.085, .315), (.058, .030, .062), metal, rigido(f'lowerleg.{l}'), nu=12, nv=8, met=.85, bri=.55)
        for q in ((.235, .135) if tunica > .12 else ()): M.anillo((x, .004, q), (.090, .090), .010, osc(cuero, .55), rigido(f'lowerleg.{l}'), nx=14, bri=.35); M.elip((x+s*.090, -.012, q), (.014, .020, .018), metal, rigido(f'lowerleg.{l}'), nu=8, nv=6, met=.9, bri=.6)
        for q in (.60, .665): M.tubo([(s*(q-.009), .004, y), (s*(q+.009), .004, y)], [.080]*2, osc(cuero, .5), rigido(f'lowerarm.{l}'), bri=.35, sub=1)
        if not huesos: M.tubo([(s*.475, .012, y), (s*.500, .012, y), (s*.525, .010, y)], [.074, .088, .080], osc(tela, 1.25), w, n=14, sub=2, bri=.12)
    # detalle: paño delantero con ribete, segundo cinto, bolsos y hebilla
    u, t = np.meshgrid(np.linspace(-1, 1, 9), np.linspace(0, 1, 9), indexing='xy'); X = u*(.075+.028*t)*an; Y = -(.182*an+.155*t*an)-.012*(1-u*u); Z = .615-(.60-max(tunica-.05, .06))*t-.03*(1-np.abs(u))*t
    M.rejilla(np.stack([X, Y, Z], -1), np.where(((np.abs(u) > .8) | (t > .9))[..., None], ribete, osc(capa if capa is not None else tela, 1.0)), rigido('hips'), cierra=False, bri=.12, aire=t*.08)
    M.anillo((0, .01, .585), (.226*an, .184*an), .015, osc(cuero, .7), rigido('hips'), inc=.10, bri=.35); M.anillo((0, -.198*an, .635), (.050, .010), .010, osc(metal, 1.15), rigido('hips'), nx=12, met=.9, bri=.7)
    for s, r in ((-1, .050), (1, .040)):
        M.elip((s*.225*an, -.075, .555), (r, r*.85, r*1.15), osc(cuero, 1.1), rigido('hips'), nu=12, nv=8, bri=.3); M.elip((s*.225*an, -.080, .585), (r*1.08, r*.95, r*.55), osc(cuero, .75), rigido('hips'), nu=12, nv=7, bri=.35); M.elip((s*.228*an, -.080-r*.95, .565), (.010, .008, .012), metal, rigido('hips'), nu=8, nv=5, met=.9, bri=.7)
    if not huesos: M.anillo((0, .005, 1.185), (.135*an, .105*an), .020, ribete, PE, inc=.10, bri=.15)
    # cabeza
    c = np.array([0, -.01, 1.50]); M.tubo([(0, .005, 1.17), (0, .0, 1.27), (0, -.005, 1.38)], [.085, .068, .07], piel, H)
    M.elip(c, (.180, .200, .225), piel, H, nu=22, nv=14); M.elip(c+[0, -.045, -.12], (.115, .125, .10), piel, H); M.elip(c+[0, -.205, -.03], (.022, .035, .036), osc(piel, .95), H, nu=8, nv=6)
    for s in (1, -1):
        M.elip(c+[s*.072, -.172, .025], (.034, .022, .022), (.92, .90, .86) if not huesos else (.03, .02, .03), H, nu=10, nv=7, bri=.6); M.elip(c+[s*.072, -.190, .024], (.017, .012, .018), ojos, H, nu=8, nv=6, emi=brillo, bri=.8)
        if not huesos: M.tubo([c+[s*.035, -.196, .060], c+[s*.075, -.190, .070], c+[s*.112, -.165, .056]], [.008, .010, .006], osc(pelo or cuero, .8), H, n=6, sub=2)
    if huesos: M.elip(c+[0, -.19, -.035], (.018, .02, .025), (.03, .02, .03), H, nu=8, nv=6); [M.elip(c+[x*.022, -.158, -.135], (.010, .014, .020), (.86, .82, .70), H, nu=6, nv=5) for x in range(-3, 4)]
    else: M.elip(c+[0, -.163, -.098], (.040, .014, .009), osc(piel, .68), H, nu=8, nv=5)
    if hocico:
        M.tubo([c+[0, -.13, -.05], c+[0, -.25, -.065], c+[0, -.33, -.075]], [(.10, .085), (.075, .062), (.050, .042)], osc(piel, 1.15), H); M.elip(c+[0, -.355, -.052], (.032, .026, .024), (.05, .04, .05), H, nu=10, nv=7, bri=.7)
        for s in (1, -1): M.tubo([c+[s*.030, -.325, -.10], c+[s*.030, -.33, -.145]], [.010, .001], (.93, .90, .82), H, n=6, sub=1)
    if pelo is not None:
        t, p = np.meshgrid(np.linspace(.001, 1.9, 10), np.arange(26)/26*2*np.pi, indexing='ij'); q = np.stack([np.sin(t)*np.cos(p), np.sin(t)*np.sin(p), np.cos(t)], -1); fr = np.clip(-q[..., 1], 0, 1); tt = t*(1-.52*fr**1.5)
        on = 1+.045*np.cos(p*8+t*2); M.rejilla(c+[0, .012, .014]+np.stack([np.sin(tt)*np.cos(p)*.198*on, np.sin(tt)*np.sin(p)*.220*on, np.cos(tt)*.248*on], -1), pelo, H, bri=.35)
        if melena > 0:
            for i in range(9):
                g = np.pi*(.02+.96*i/8); o = np.array([np.cos(g)*.175, np.sin(g)*.19, 0]); M.tubo([c+o+[0, 0, .03], c+o*1.18+[0, .02, -.18*melena], c+o*1.12+[0, .035, -.42*melena]], [.055, .058, .008], osc(pelo, .85+.06*(i % 3)), H, n=8, sub=3, bri=.35, aire=.12)
    if barba is not None: M.tubo([c+[0, -.10, -.10], c+[0, -.165, -.20], c+[0, -.16, -.33]], [(.12, .075), (.09, .06), (.012, .012)], barba, H)
    if orejas:
        for s in (1, -1):
            if orejas == 'lobo': M.tubo([c+[s*.11, .02, .16], c+[s*.145, .015, .27], c+[s*.15, .02, .36]], [(.060, .034), (.045, .024), (.002, .002)], pelo or piel, H, n=8)
            else: M.tubo([c+[s*.165, 0, .0], c+[s*.23, .03, .045], c+[s*.31, .07, .11]], [(.030, .045), (.020, .032), (.002, .002)], piel, H, n=8)
    if cuernos is not None:
        for s in (1, -1): M.tubo([c+[s*.10, -.09, .17], c+[s*.19, -.10, .28], c+[s*.235, -.03, .40], c+[s*.19, .06, .49]], [.044, .038, .026, .002], cuernos, H, n=10, bri=.6)
    if corona is not None:
        M.anillo(c+[0, 0, .135], (.198, .215), .016, corona, H, inc=-.18, met=.95, bri=.7)
        for i in range(5): g = -np.pi/2+(i-2)*.42; o = np.array([np.cos(g)*.198, np.sin(g)*.215, .135-np.sin(g)*.215*.18]); M.tubo([c+o, c+o*[1.05, 1.05, 1]+[0, 0, .07+.035*(i == 2)]], [.018, .001], corona, H, n=6, sub=1, met=.95, bri=.7)
    if capucha:                      # capucha con el borde del color del ribete, abierta por delante
        t, p = np.meshgrid(np.linspace(0, 1, 15), np.linspace(-np.pi*.5, np.pi*1.5, 33), indexing='ij'); k = .84*(1-t)+.002
        cp = (.86-.86*t)*np.pi*.82; X = np.sin(cp)*np.cos(p)*.262; Z = np.sin(cp)*np.sin(p)*.305; Y = -np.cos(cp)*.0+(-.165+.46*np.sin(t*np.pi/2)); X = X*np.where(t < .5, 1, 1); col = np.where((t < .07)[..., None], ribete, osc(capa, 1.12))
        rr = np.sqrt(np.clip(1-t**2.4, 0, 1)); X = np.cos(p)*(.225+.05*np.sin(np.clip(t*2, 0, 1)*np.pi/2))*rr; Z = np.sin(p)*(.262+.05*np.sin(np.clip(t*2, 0, 1)*np.pi/2))*rr+t*.03; M.rejilla(c+np.stack([X, Y, Z+.02], -1), col, H, bri=.12)
        M.tubo([(0, .19, 1.62), (0, .29, 1.52), (0, .30, 1.36)], [(.13, .10), (.12, .07), (.02, .02)], capa, H, bri=.12)
        a, t = np.meshgrid(np.arange(30)/30*2*np.pi, np.linspace(0, 1, 7), indexing='xy'); M.rejilla(np.stack([np.cos(a)*(.13+.20*t+.012*np.cos(a*7)*t), .015+np.sin(a)*(.125+.13*t+.012*np.cos(a*7)*t), 1.335-.21*t-.04*t*np.abs(np.sin(a))], -1), np.where((t > .85)[..., None], ribete, capa), PE, bri=.12)
    if cuello > 0:
        p, t = np.meshgrid(np.linspace(-.25, np.pi+.25, 22), np.linspace(0, 1, 6), indexing='xy'); M.rejilla(np.stack([np.cos(p)*(.13+.14*t), .01+np.sin(p)*(.12+.15*t), 1.18+cuello*t*(.72+.28*np.sin(np.clip(p, 0, np.pi)))], -1), np.where((t > .8)[..., None], ribete, osc(capa, 1.25)), PE, cierra=False, bri=.2)
    if capa is not None:
        u, t = np.meshgrid(np.linspace(-1, 1, 37), np.linspace(0, 1, 20), indexing='xy'); an2 = (.225+.20*t**.8)*(1 if largo < .3 else .92); pli = np.cos(u*13)*.030*t+np.cos(u*5+1)*.018*t; lado = np.abs(u)**2.6
        X = u*an2; Y = .175+.115*np.sin(np.minimum(t*1.5, 1)*np.pi/2)+.07*t+pli-lado*(.13+.10*t); Z = 1.205-(1.205-largo)*t-lado*.03*(1-t); bor = (t > .93) | (np.abs(u) > .955)
        def pc(v):
            f = ss(1.0, .45, v[:, 2])*0+np.clip((1.05-v[:, 2])/.6, 0, 1); return np.full(len(v), IX['chest']), np.full(len(v), IX['hips']), 1-.8*f
        M.rejilla(np.stack([X, Y, Z], -1), np.where(bor[..., None], ribete, np.array(capa)*(.88+.16*np.cos(u*13)[..., None])), pc, cierra=False, bri=.10, aire=t**1.6*.55)
        for s in (1, -1): M.elip((s*.165, -.145, 1.135), (.035, .02, .035), metal, PE, nu=10, nv=6, met=.9, bri=.6)
        M.tubo([(-.165, -.155, 1.13), (0, -.205, 1.09), (.165, -.155, 1.13)], [.010]*3, metal, PE, n=6, met=.9, bri=.6)
    if bufanda is not None:
        M.anillo((0, .0, 1.265), (.150, .150), .052, bufanda, PE, inc=.10, bri=.1); M.anillo((0, -.005, 1.315), (.130, .135), .040, osc(bufanda, .88), PE, inc=-.12, bri=.1)
        for i, (dx, dz, an3) in enumerate(((.78, .10, .095), (.60, -.10, .08))):
            t, u = np.meshgrid(np.linspace(0, 1, 18), np.linspace(-1, 1, 7), indexing='ij'); X = -(.06+dx*t); Y = .15+.16*t+.05*np.sin(t*7+i)*t; Z = 1.29+dz*t+.06*np.sin(t*6+i*2)*t+u*an3*(.55+.45*t)
            M.rejilla(np.stack([X, Y+u*.02, Z], -1), np.where((t > .9)[..., None], osc(bufanda, .6), bufanda), PE, cierra=False, bri=.1, aire=t*1.1)
    if cola is not None: M.tubo([(0, .13, .56), (0, .30, .50), (.05, .44, .36), (.08, .50, .20)], cola[1], cola[0], rigido('hips'), aire=.25)
    if halo is not None: M.anillo(c+[0, .03, .36], (.19, .19), .014, halo, H, nx=30, inc=.12, emi=1.)
    if alas is not None:
        col, piel_ = alas
        for s in (1, -1):
            if piel_:                # membrana
                pts = [(.10, .24, 1.10), (.34, .34, 1.42), (.74, .42, 1.38), (.98, .46, 1.02)]; M.tubo([(s*x, y, q) for x, y, q in pts], [.030, .024, .016, .004], osc(col, 1.5), PE, n=8)
                t, u = np.meshgrid(np.linspace(0, 1, 14), np.linspace(0, 1, 7), indexing='ij'); xx = np.interp(t, [0, .3, .7, 1], [.10, .34, .74, .98]); zz = np.interp(t, [0, .3, .7, 1], [1.10, 1.42, 1.38, 1.02]); yy = np.interp(t, [0, .3, .7, 1], [.24, .34, .42, .46]); caida = (.55-.40*t)*(1-.28*np.abs(np.sin(t*np.pi*3)))
                M.rejilla(np.stack([s*xx, yy+.03*np.sin(u*3), zz-caida*u], -1), col, PE, cierra=False, aire=t*.12)
            else:                    # plumas
                for f in range(3):
                    for i in range(9-f):
                        t = i/8; o = np.array([.10+.58*t, .25+.12*t+.012*f, 1.16+.26*np.sin(t*2.2)-.05*f]); L = (.30+.34*t)*(1-.24*f); g = .25+.95*t; d = np.array([np.sin(g)*.75, .10, -np.cos(g)]); p = [o, o+d*L*.5, o+d*L]
                        M.tubo([(s*q[0], q[1], q[2]) for q in p], [(.034, .010), (.046, .010), (.006, .004)], osc(col, 1-.07*f-.05*(i % 2)), PE, n=6, sub=3, bri=.2, aire=.05+.1*t)
    adulto(M); acabado(M)
    return M
LINAJES = dict(
    lucifer=dict(),                                                                       # el de la imagen meta
    humano=dict(capucha=False, pelo=(.30, .17, .09), capa=(.45, .09, .08), ribete=(.80, .60, .25), tela=(.36, .33, .30), metal=(.66, .68, .72), bufanda=None, cuello=.10, largo=.22, hombreras=1.1),
    magia=dict(capa=(.20, .13, .46), ribete=(.42, .75, .95), tela=(.22, .18, .40), metal=(.75, .78, .88), bufanda=None, tunica=.09, ojos=(.40, .85, 1.), brillo=1., hombreras=.7, runas=(.35, .8, 1.), largo=.12, piel=(.70, .62, .72)),
    vampiro=dict(capucha=False, pelo=(.07, .06, .08), melena=.55, piel=(.80, .76, .78), tela=(.10, .08, .10), capa=(.10, .07, .09), ribete=(.66, .04, .08), metal=(.60, .14, .14), cuello=.30, bufanda=None, ojos=(1., .12, .08), brillo=1., orejas='punta', hombreras=.75, largo=.06),
    licantropo=dict(capucha=False, piel=(.33, .26, .22), pelo=(.24, .18, .15), melena=.8, orejas='lobo', hocico=True, garras=True, cola=((.24, .18, .15), [.05, .085, .075, .005]), ojos=(1., .72, .12), brillo=1., capa=None, bufanda=(.42, .30, .18), tela=(.30, .24, .18), ancho=1.13, hombreras=1.05, metal=(.40, .36, .32)),
    nomuerto=dict(capucha=True, piel=(.80, .77, .64), huesos=True, capa=(.16, .20, .16), ribete=(.28, .34, .22), tela=(.17, .18, .16), metal=(.34, .38, .32), bufanda=None, ojos=(.35, 1., .55), brillo=1., largo=.24, corona=None),
    semidemonio=dict(capucha=False, piel=(.60, .17, .13), pelo=(.09, .05, .06), cuernos=(.12, .09, .10), orejas='punta', ojos=(1., .62, .10), brillo=1., capa=None, alas=((.36, .07, .08), True), cola=((.52, .14, .11), [.034, .026, .018, .004]), garras=True, tela=(.15, .10, .11), metal=(.30, .22, .22), ribete=(.80, .30, .08), bufanda=None, runas=(1., .42, .10), hombreras=1.05),
    semicelestial=dict(capucha=False, piel=(.86, .70, .58), pelo=(.93, .86, .66), melena=.7, halo=(1., .86, .45), alas=((.93, .93, .97), False), capa=None, tela=(.86, .86, .88), ribete=(.90, .70, .28), metal=(.92, .74, .34), cuero=(.52, .40, .26), bufanda=None, ojos=(.45, .8, 1.), brillo=1., tunica=.16),
    hibrido=dict(capucha=False, piel=(.56, .52, .60), pelo=(.80, .80, .86), melena=.6, orejas='lobo', cuernos=(.20, .17, .22), garras=True, ojos=(.78, .35, 1.), brillo=1., capa=(.17, .12, .24), ribete=(.55, .32, .75), tela=(.18, .16, .22), metal=(.50, .48, .58), bufanda=(.42, .16, .55), largo=.30, runas=(.75, .4, 1.)))
def alas_lucifer(ruta):
    """Ala izquierda en ejes de Unity (x derecha, y arriba, z adelante), con dos poses por vértice: plegada y abierta."""
    A = []; F = []; n0 = 0; rng = np.random.default_rng(4)
    pl = np.array([[0, 0, 0], [-.10, .19, -.09], [-.20, .30, -.13], [-.27, .16, -.15]]); ab = np.array([[0, 0, 0], [-.34, .30, -.10], [-.74, .40, -.13], [-1.12, .30, -.10]])
    brazo = lambda P, t: np.array([np.interp(t, [0, .33, .66, 1], P[:, k]) for k in range(3)])
    def pieza(P0, P1, col, emi, raiz0, raiz1, rota):
        nonlocal n0
        R, C = P0.shape[:2]; i, j = np.meshgrid(np.arange(R-1), np.arange(C), indexing='ij'); j2 = (j+1) % C; q = np.stack([i*C+j, i*C+j2, (i+1)*C+j2, (i+1)*C+j], -1).reshape(-1, 4); f = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]]); N = []
        for P in (P0, P1):
            v = P.reshape(-1, 3); fn = np.cross(v[f[:, 1]]-v[f[:, 0]], v[f[:, 2]]-v[f[:, 0]]); no = np.zeros_like(v)
            for k in range(3): np.add.at(no, f[:, k], fn)
            N.append(no/(np.linalg.norm(no, axis=1, keepdims=True)+1e-9))
        fuera = np.sum((P0.reshape(-1, 3)-np.repeat(P0.mean(1), C, 0))*N[0]) > 0
        if not fuera: f = f[:, ::-1]; N = [-x for x in N]
        m = R*C; col = np.broadcast_to(col, (R, C, 3)).reshape(-1, 3); e = np.broadcast_to(emi, (R, C)).reshape(-1, 1)
        A.append(np.concatenate([P0.reshape(-1, 3), N[0], P1.reshape(-1, 3), N[1], col, e, np.tile([*raiz0, *raiz1, rota], (m, 1))], 1)); F.append(f+n0); n0 += m
    def pluma(o0, d0, o1, d1, L, w, col, brasa, rota=0., cara=(0, 0, 1.)):
        t = np.array([0, .08, .3, .55, .8, .93, 1.]); an = np.array([.25, .7, 1, 1, .8, .45, .02])*w; g = np.arange(6)/6*2*np.pi; Ps = []
        for o, d in ((o0, d0), (o1, d1)):
            d = np.array(d, float); d /= np.linalg.norm(d); x = np.cross(d, cara); x /= np.linalg.norm(x); y = np.cross(x, d); c = np.array(o)+d*(t[:, None]*L)+y*(-.10*L*t[:, None]**2)
            Ps.append(c[:, None]+x*(np.cos(g)[None, :, None]*an[:, None, None])+y*(np.sin(g)[None, :, None]*.010*(1.1-t[:, None, None])))
        b = ss(.72, 1., t)*brasa; C = np.array(col)*(1-b[:, None])+np.array([1., .42, .10])*b[:, None]; pieza(Ps[0], Ps[1], np.repeat((C*(.75+.35*t[:, None]))[:, None], 6, 1), np.repeat((b*.55)[:, None], 6, 1), o0, o1, rota)
    # hueso del ala
    tt = np.linspace(0, 1, 13); g = np.arange(8)/8*2*np.pi; rr = .042*(1-.62*tt); T = []
    for P in (pl, ab):
        c = np.array([brazo(P, q) for q in tt]); d = np.gradient(c, axis=0); d /= np.linalg.norm(d, axis=1, keepdims=True); x = np.cross(d, [0, 0, 1.]); x /= np.linalg.norm(x, axis=1, keepdims=True); y = np.cross(x, d); T.append(c[:, None]+x[:, None]*(np.cos(g)[None, :, None]*rr[:, None, None])+y[:, None]*(np.sin(g)[None, :, None]*rr[:, None, None]))
    pieza(T[0], T[1], (.10, .075, .085), 0., pl[0], ab[0], 0.)
    negro, gris = (.085, .070, .090), (.17, .14, .17)
    for capa_, (n, a, b, L0, L1, w, z) in enumerate(((10, .62, 1., .74, .92, .062, 0.), (10, .06, .64, .46, .72, .068, .012), (12, .05, .97, .27, .36, .056, .030), (13, .03, .95, .15, .19, .044, .046))):
        for i in range(n):
            q = i/(n-1); t = a+(b-a)*q; L = L0+(L1-L0)*np.sin(q*2.2 if capa_ == 0 else q*np.pi/2); L *= 1+rng.uniform(-.05, .05); o0 = brazo(pl, t)+[0, 0, -z]; o1 = brazo(ab, t)+[0, 0, -z]
            ang = (.55+1.02*q if capa_ == 0 else .06+.52*q); d1 = [-np.sin(ang), -np.cos(ang), -.05]; d0 = [.10-.16*q, -1, -.16-.05*q]
            rota = 1. if (capa_ == 0 and i in (3, 6)) or (capa_ == 1 and i in (2, 7)) else 0.
            col = np.array(negro)*(1-.3*capa_/3)+np.array(gris)*(.3*capa_/3); pluma(o0, d0, o1, d1, L, w, col*(1+.25*(i % 2)), (.9 if capa_ == 0 else .45 if capa_ == 1 else .0), rota)
    v = np.concatenate(A).astype('<f4'); f = np.concatenate(F).astype('<i4')
    with open(ruta, 'wb') as o: o.write(struct.pack('<iii', 0x31414856, len(v), len(f)*3)); o.write(v.tobytes()); o.write(f.tobytes())
    return v, f

if __name__ == '__main__':
    d = sys.argv[1]
    for n, p in LINAJES.items(): print(n, *personaje(**p).guardar(f'{d}/{n}.bytes'))
    print('alas', *(len(x) for x in alas_lucifer(f'{d}/alas_lucifer.bytes')))
