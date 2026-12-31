"""Modele samochodów i autobusu dla osiedle.py, zbudowane z przekrojów nadwozia.

Układ modelu: u wzdłuż auta (przód dodatni), x w bok, z w górę. Do siatek trafia (x, -u, z), bo przód w Unity to +Z.
Alfa wierzchołka mówi shaderowi, co to za powierzchnia: 255 lakier (kolor daje gra), 128 błyszcząca, 0 matowa.
"""
import math
from collections import defaultdict

LAKIER = (255, 255, 255, 255)
SZKLO = (26, 32, 38, 128)
CZARNY = (22, 22, 24, 0)
PLASTIK = (38, 39, 42, 0)
SPOD = (12, 12, 13, 0)
OPONA = (26, 26, 28, 0)
FELGA = (186, 190, 196, 128)
CHROM = (205, 208, 214, 128)
SWIATLO = (236, 242, 250, 128)
CZERWONE = (188, 16, 14, 128)
POMARANCZ = (240, 130, 20, 128)
TABLICA = (236, 236, 230, 0)
EURO = (24, 60, 160, 0)


def gladko(t):
    t = min(1, max(0, t)); return t * t * (3 - 2 * t)


def z_listy(l, u):
    """Wygładzona interpolacja wysokości z listy (u, z)."""
    if u <= l[0][0]: return l[0][1]
    for (a, p), (b, q) in zip(l, l[1:]):
        if u <= b: return p + (q - p) * (u - a) / (b - a)
    return l[-1][1]


class Model:
    """Zbiera ściany i nadaje im gładkie normalne tam, gdzie kąt między ścianami jest mały."""

    def __init__(self): self.f = []

    def sciana(self, p, kol, przod=None):
        """Wielokąt; przod to przybliżony kierunek na zewnątrz, który ustala kolejność wierzchołków."""
        q = [p[0]]
        for a in p[1:]:
            if math.dist(a, q[-1]) > 1e-5: q.append(a)
        if len(q) > 1 and math.dist(q[0], q[-1]) < 1e-5: q.pop()
        if len(q) < 3: return
        n = [0, 0, 0]                                   # normalna Newella, odporna na wielokąty nieco wygięte
        for a, b in zip(q, q[1:] + q[:1]):
            for i in range(3): j, k = (i + 1) % 3, (i + 2) % 3; n[i] += (a[j] - b[j]) * (a[k] + b[k])
        l = math.sqrt(sum(v * v for v in n))
        if l < 1e-9: return
        n = [v / l for v in n]
        if przod and sum(a * b for a, b in zip(n, przod)) < 0: q.reverse(); n = [-v for v in n]
        self.f.append((q, n, l, kol))

    def siatka(self, w, kol, przod):
        """Siatka punktów w[i][j]; kol(i, j) daje kolor pola albo None, przod(środek) kierunek na zewnątrz."""
        for i in range(len(w) - 1):
            for j in range(len(w[0]) - 1):
                k = kol(i, j) if callable(kol) else kol
                if k is None: continue
                p = [w[i][j], w[i + 1][j], w[i + 1][j + 1], w[i][j + 1]]
                self.sciana(p, k, przod([sum(a[c] for a in p) / 4 for c in range(3)]))

    def pudlo(self, sr, wym, kol, scina=1.0):
        """Prostopadłościan, górą zwężony razy scina."""
        x, u, z = sr; a, b, h = wym[0] / 2, wym[1] / 2, wym[2]
        d = [(x + i * a, u + j * b, z) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; g = [(x + i * a * scina, u + j * b * scina, z + h) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        s = (x, u, z + h / 2)
        for p in [d, g] + [[d[i], d[(i + 1) % 4], g[(i + 1) % 4], g[i]] for i in range(4)]:
            c = [sum(q[i] for q in p) / 4 - s[i] for i in range(3)]; self.sciana(p, kol, c)

    def do_siatki(self, S, klucz):
        q = lambda p: tuple(round(v * 500) for v in p); wsp = defaultdict(list)
        for p, n, l, k in self.f:
            for a in p: wsp[q(a)].append((n, l))
        w_, n_, u_, k_, i_ = S.d[klucz]; mapa = {}
        for p, n, l, k in self.f:
            nr = []
            for a in p:
                s = [0, 0, 0]
                for m, waga in wsp[q(a)]:
                    if sum(x * y for x, y in zip(m, n)) > .74:
                        for i in range(3): s[i] += m[i] * waga
                d = math.sqrt(sum(v * v for v in s)) or 1; s = tuple(round(v / d, 2) for v in s); kl = (q(a), s, k)
                if kl not in mapa:
                    mapa[kl] = len(w_); w_.append((a[0], -a[1], a[2])); n_.append((s[0], -s[1], s[2])); u_.append((0, 0)); k_.append(k)
                nr.append(mapa[kl])
            # Zmiana znaku u odwraca kolejność wierzchołków
            for j in range(1, len(nr) - 1): i_ += (nr[0], nr[j + 1], nr[j])


def kolo(m, x, u, z, r, sz, lod, strona):
    """Koło: opona o zaokrąglonym barku i felga z pięcioma ramionami; strona to zwrot na zewnątrz."""
    n = (20, 10, 6)[lod]; o = [(math.cos(math.tau * i / n), math.sin(math.tau * i / n)) for i in range(n + 1)]
    P = lambda w, a, b: (x + strona * w, u + a[0] * b, z + a[1] * b)
    prof = [(-sz / 2, .70 * r), (-sz / 2, .94 * r), (-sz * .36, r), (sz * .36, r), (sz / 2, .94 * r), (sz / 2, .70 * r)] if lod == 0 else [(-sz / 2, .3 * r), (-sz / 2, r), (sz / 2, r), (sz / 2, .70 * r)]
    m.siatka([[P(w, a, b) for w, b in prof] for a in o], OPONA, lambda c: (strona * (0.01 if abs(c[0] - x) < sz * .45 else (1 if (c[0] - x) * strona > 0 else -1)), c[1] - u, c[2] - z) if lod == 0 else ((c[0] - x) * 3, c[1] - u, c[2] - z))
    if lod:
        m.sciana([P(sz * .46, a, .70 * r) for a in o[:-1]], FELGA, (strona, 0, 0)); return
    m.siatka([[P(sz / 2, a, .70 * r), P(sz * .40, a, .64 * r)] for a in o], FELGA, lambda c: (strona, u - c[1], z - c[2]))
    m.sciana([P(sz * .12, a, .66 * r) for a in o[:-1]], CZARNY, (strona, 0, 0))
    for i in range(5):
        a = math.tau * (i + .25) / 5; d, b = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a)); p = lambda w, l, s: (x + strona * w, u + d[0] * l + b[0] * s, z + d[1] * l + b[1] * s)
        g = [p(sz * .44, .06 * r, -.10 * r), p(sz * .40, .65 * r, -.075 * r), p(sz * .40, .65 * r, .075 * r), p(sz * .44, .06 * r, .10 * r)]; m.sciana(g, FELGA, (strona, 0, 0))
        for s in (0, 2): e, f = g[s], g[s + 1]; m.sciana([e, f, (x + strona * sz * .14, *f[1:]), (x + strona * sz * .14, *e[1:])], PLASTIK, (0, b[0] * (s - 1), b[1] * (s - 1)))
    m.sciana([P(sz * .455, a, .13 * r) for a in o[:-1:2]], CHROM, (strona, 0, 0))


# Wymiary: długość, szerokość, wysokość; linia maski i bagażnika (ułamek połowy długości, wysokość); szyby boczne: dół i góra krawędzi, rodzaj pola za krawędzią
TYPY = {
    "hatchback": dict(l=4.05, w=1.77, h=1.46, r=.31, osie=(1.24, -1.30), gora=[(-1, .90), (-.80, .95), (-.3, .93), (.36, .90), (.75, .82), (1, .70)],
                      ws=(.98, .22), rw=(-1.90, -1.42), okna=[(.98, .22, "l"), (.80, .14, "s"), (-.18, -.20, "c"), (-.27, -.29, "s"), (-1.05, -.98, "c"), (-1.12, -1.05, "s"), (-1.42, -1.12, "l")]),
    "sedan": dict(l=4.62, w=1.81, h=1.44, r=.32, osie=(1.42, -1.36), gora=[(-1, .93), (-.78, .98), (-.3, .93), (.30, .90), (.72, .82), (1, .68)],
                  ws=(1.02, .22), rw=(-1.62, -.98), okna=[(1.02, .22, "l"), (.84, .14, "s"), (-.18, -.20, "c"), (-.27, -.29, "s"), (-1.00, -.80, "c"), (-1.06, -.84, "s"), (-1.32, -.88, "l")]),
    "kombi": dict(l=4.66, w=1.81, h=1.47, r=.32, osie=(1.42, -1.38), gora=[(-1, .92), (-.8, .95), (-.3, .93), (.30, .90), (.72, .82), (1, .68)],
                  ws=(1.02, .22), rw=(-2.20, -1.86), okna=[(1.02, .22, "l"), (.84, .14, "s"), (-.18, -.20, "c"), (-.27, -.29, "s"), (-1.02, -1.00, "c"), (-1.10, -1.08, "s"), (-1.98, -1.72, "l")]),
    "suv": dict(l=4.42, w=1.85, h=1.66, r=.36, osie=(1.32, -1.32), gora=[(-1, 1.02), (-.8, 1.07), (-.3, 1.05), (.36, 1.03), (.76, .98), (1, .86)], prog=.34,
                ws=(1.00, .34), rw=(-2.04, -1.66), okna=[(1.00, .34, "l"), (.84, .25, "s"), (-.14, -.16, "c"), (-.24, -.26, "s"), (-1.06, -1.04, "c"), (-1.14, -1.12, "s"), (-1.74, -1.50, "l")]),
    "dostawczy": dict(l=4.95, w=1.92, h=1.95, r=.33, osie=(1.56, -1.44), gora=[(-1, 1.08), (-.8, 1.10), (-.3, 1.10), (.50, 1.08), (.80, .98), (1, .82)], prog=.30,
                      ws=(1.66, .86), rw=(-2.42, -2.36), okna=[(1.66, .86, "l"), (1.46, .76, "s"), (.52, .50, "l"), (-2.42, -2.36, "l")]),
}


def samochod(S, klucz, typ, lod, z_kolami):
    """Nadwozie z przekrojów. lod 0: z bliska, 1: z daleka, 2: sylwetka."""
    t = TYPY[typ]; m = Model(); h, W, H, r = t["l"] / 2, t["w"] / 2, t["h"], t["r"]; prog = t.get("prog", .24); osie = t["osie"]; ra = r + .055; tyl_pionowy = typ != "sedan"
    gora = [(a * h, b) for a, b in t["gora"]]

    def szer(u): return W * (1 - (.15 if u > 0 else .09) * abs(u / h) ** 6)

    def ksztalt(x, u, z):
        """Wypukły zderzak i pochylony przód oraz tył, wspólne dla blach i wszystkiego, co na nich leży."""
        s = 1 if u > 0 else -1; k = gladko((abs(u) / h - .62) / .38); q = min(1, abs(x) / W); wysoko = max(0, z - .52)
        return x, u + s * k * (.17 * (1 - q * q) - .11 - (.34 if s > 0 else .16 if tyl_pionowy else .10) * wysoko ** 1.3), z

    def blacha(u, z):
        """Połowa szerokości boku na wysokości z."""
        zs = z_listy(gora, u) - .05; q = min(1, max(0, (z - prog) / (zs - prog))); return szer(u) * (.93 + .07 * math.sin(math.pi * (.12 + .72 * q)) - .035 * max(0, q - .75) * 4)

    def dol(u):
        z = prog - (.04 if abs(u) > h * .9 else 0)
        for o in osie:
            if abs(u - o) < ra: z = max(z, r + math.sqrt(max(0, ra * ra - (u - o) ** 2)))
        return z

    # Stacje wzdłuż auta, gęściej przy nadkolach
    st = {-h, h, *[u / 6 * h for u in range(-5, 6)]} if lod == 0 else {-h, h, -h * .8, 0, h * .4, h * .8}
    for o in osie:
        n = (8, 4, 2)[lod]; st -= {u for u in st if abs(u - o) < ra + .06 and abs(u) < h}
        st |= {o + ra * math.cos(math.pi * i / n) for i in range(n + 1)} | {o - ra - .004, o + ra + .004}
    st = sorted(u for u in st if -h <= u <= h)
    rz = (6, 3, 2)[lod]; gr = [0, .10, .35, .7, 1] if lod == 0 else [0, .3, 1]

    def przekroj(u):
        a, zg = dol(u), z_listy(gora, u); zs = zg - .05; p = [(blacha(u, a + (zs - a) * i / rz), a + (zs - a) * i / rz) for i in range(rz + 1)]; xs = p[-1][0]
        return p + [(xs * (1 - b), zs + .05 * (1 - (1 - b) ** 4) + .02 * b) for b in gr[1:]]

    for zn in (-1, 1):
        w = [[ksztalt(zn * x, u, z) for x, z in przekroj(u)] for u in st]
        # Ciemny plastik progu na dole boku
        m.siatka(w, lambda i, j: PLASTIK if j == 0 and lod == 0 and dol((st[i] + st[i + 1]) / 2) < prog + .01 else LAKIER, lambda c: (c[0], 0, max(0, c[2] - .6) * 3))
        if lod < 2:
            for o in osie:                              # wnętrze nadkola
                l = [u for u in st if abs(u - o) <= ra + .001]
                m.siatka([[ksztalt(zn * blacha(u, dol(u)), u, dol(u)), ksztalt(zn * (W - .34), u, dol(u))] for u in l], SPOD, lambda c, o=o: (0, o - c[1], r - c[2]))
                m.sciana([ksztalt(zn * (W - .30), u, dol(u)) for u in l], SPOD, (zn, 0, 0))
    m.sciana([ksztalt(zn * (W - .06), u, prog) for zn, u in ((-1, -h), (1, -h), (1, h), (-1, h))], SPOD, (0, 0, -1))

    # Przód i tył: zderzaki, światła, atrapa, tablice
    kol_c = [-1, -.85, -.55, -.2, .2, .55, .85, 1] if lod == 0 else [-1, -.5, .5, 1]
    for s in (1, -1):
        p = przekroj(s * h); bok, wierzch = p[:rz + 1], p[rz:]; xs = bok[-1][0]
        def szczyt(c): b = 1 - abs(c); return wierzch[0][1] + .05 * (1 - (1 - b) ** 4) + .02 * b
        w = [[ksztalt(c * x, s * h, z) for x, z in bok] + [ksztalt(c * xs, s * h, szczyt(c))] for c in kol_c]
        m.siatka(w, lambda i, j: PLASTIK if j == 0 and lod < 2 else LAKIER, lambda c, s=s: (0, s, 0))

        def naklejka(c0, c1, z0, z1, kol, wys=.006, zaw=0.0, z0b=None, z1b=None):
            """Element na masce lub klapie; zaw to długość zawinięcia na bok auta."""
            n = max(1, round(abs(c1 - c0) / .25)) if lod == 0 else 1; x = lambda c, z: c * blacha(s * h, z); zb = lambda i, a, b: a + (b - a) * i / n
            d, g = (z0, z0 if z0b is None else z0b), (z1, z1 if z1b is None else z1b)
            w = [[ksztalt(x(c, z), s * (h + wys), z) for z in (zb(i, *d), zb(i, *g))] for i in range(n + 1) for c in [c0 + (c1 - c0) * i / n]]
            m.siatka(w, kol, lambda c: (0, s, 0))
            if zaw:
                zn = 1 if c1 > 0 else -1; za, zc = d[1], g[1]
                w = [[ksztalt(zn * (blacha(u, z) + wys), u + s * wys, z) for z in (za + (zc - za) * .5 * i / 2, zc)] for i in range(3) for u in [s * (h - zaw * i / 2)]]; m.siatka(w, kol, lambda c: (zn, 0, 0))

        zt = wierzch[0][1]
        if s > 0:
            for zn in (-1, 1):
                naklejka(zn * .58, zn, zt - .155, zt - .03, CZARNY, .005, 0, zt - .175, zt - .015); naklejka(zn * .63, zn, zt - .135, zt - .05, SWIATLO, .012, .30, zt - .155, zt - .03)
                if lod == 0: naklejka(zn * .70, zn * .90, prog + .10, prog + .17, SWIATLO, .010); naklejka(zn * .62, zn * .94, prog + .06, prog + .21, CZARNY, .006)
            if lod < 2:
                naklejka(-.56, .56, zt - .15, zt - .055, CZARNY); naklejka(-.52, .52, prog + .04, prog + .19, CZARNY)
            if lod == 0:
                for i in range(3): naklejka(-.55, .55, zt - .135 + i * .028, zt - .127 + i * .028, CHROM, .011)
                naklejka(-.055, .055, zt - .14, zt - .065, CHROM, .016)
        else:
            for zn in (-1, 1): naklejka(zn * .62, zn, zt - .24, zt - .05, CZERWONE, .010, .22)
            if lod == 0:
                for zn in (-1, 1): naklejka(zn * .66, zn * .80, zt - .175, zt - .125, SWIATLO, .014); naklejka(zn * .82, zn * .97, zt - .175, zt - .125, POMARANCZ, .014); naklejka(zn * .70, zn * .92, prog + .12, prog + .15, CZERWONE, .010)
                naklejka(-.60, .60, zt - .075, zt - .055, CHROM, .008); naklejka(-.045, .045, zt - .14, zt - .085, CHROM, .012); naklejka(-.95, .95, prog + .02, prog + .20, PLASTIK, .005)
        if lod < 2:
            zp = prog + .06 if s > 0 else zt - .30; b = .26 / blacha(h, zp); naklejka(-b, b, zp, zp + .11, TABLICA, .014)
            if lod == 0: naklejka(-b, -b * .86, zp, zp + .11, EURO, .017)

    # Kabina: boki z szybami i słupkami, dach, szyba przednia i tylna
    xd, xg = .905, .70 if typ != "dostawczy" else .86; ok = t["okna"]; ws, rw = t["ws"], t["rw"]
    def zd(u): return z_listy(gora, u) - .015
    def zdach(u): a, b = rw[1], ws[1]; return H - .045 * (2 * (u - a) / (b - a) - 1) ** 2 * (1.6 if u > (a + b) / 2 else 1)
    v = [0, .05, .45, .87, .96, 1] if lod == 0 else [0, .87, 1]
    def bok(ub, ut, q):
        z0, z1 = zd(ub), zdach(ut) - .035; x = W * (xd + (xg - xd) * q ** 1.25 + (.02 * math.sin(math.pi * q))); return x, ub + (ut - ub) * q, z0 + (z1 - z0) * q
    kol_b = {"l": LAKIER, "c": CZARNY, "s": SZKLO}
    for zn in (-1, 1):
        kr = [bok(a, b, 0) for a, b, _ in ok]
        w = [[(zn * p[0], p[1], p[2]) for p in (bok(a, b, q) for q in v)] for a, b, _ in ok] + [[(zn * p[0], p[1], p[2]) for p in (bok(rw[0], rw[1], q) for q in v)]]
        def pole(i, j):
            if i >= len(ok): return LAKIER
            k = ok[i][2]
            if k == "s": return SZKLO if lod and j == 0 or not lod and 0 < j < 3 else CZARNY if not lod and j == 0 else LAKIER
            return (CZARNY if j < (3 if lod == 0 else 1) else LAKIER) if k == "c" else LAKIER
        m.siatka(w, pole, lambda c, zn=zn: (zn, 0, .2))
        # Dach od krawędzi do osi auta
        gr_d = [0, .10, .3, .65, 1] if lod == 0 else [0, .2, 1]; us = [ws[1], *[ws[1] + (rw[1] - ws[1]) * i / 6 for i in range(1, 6)], rw[1]] if lod == 0 else [ws[1], (ws[1] + rw[1]) / 2, rw[1]]
        def dach(u, b): return zn * W * xg * (1 - b), u + (.05 if u > (ws[1] + rw[1]) / 2 else -.03) * b * (2 - b) * abs(2 * (u - rw[1]) / (ws[1] - rw[1]) - 1), zdach(u) - .035 * (1 - b) ** 5 + .02 * b
        m.siatka([[dach(u, b) for b in gr_d] for u in us], lambda i, j: PLASTIK if typ in ("kombi", "suv") and j == 0 and lod == 0 else LAKIER, lambda c: (0, 0, 1))
    n = 6 if lod == 0 else 2; vs = [0, .06, .5, .94, 1] if lod == 0 else [0, 1]
    for (ub, ut), s, wyp in ((ws, 1, .10), (rw, -1, .05)):
        def szyba(c, q):
            z0, z1 = zd(ub), zdach(ut) - .035 * abs(c) ** 5 + .02 * (1 - abs(c)); x = W * (xd + (xg - xd) * q ** 1.25 + .02 * math.sin(math.pi * q))
            b = (1 - c * c); return c * x, ub + (ut - ub) * q + s * b * (wyp * (1 - q) + (.05 if s > 0 else .03) * q), z0 + (z1 - z0) * q
        cs = [-1, -.93, -.5, 0, .5, .93, 1] if lod == 0 else [-1, 0, 1]
        pelna = typ == "dostawczy" and s < 0
        m.siatka([[szyba(c, q) for q in vs] for c in cs], lambda i, j: SZKLO if lod else CZARNY if i in (0, 5) or j in (0, 3) else LAKIER if pelna and j < 1 else SZKLO, lambda c, s=s: (0, s, .3))
        if lod == 0:                                    # wycieraczki
            for c in ((-.62, .02), (.05, .66)) if s > 0 else ((-.3, .25),):
                p, q = szyba(c[0], .05), szyba(c[1], .16); m.sciana([(p[0], p[1] + s * .012, p[2]), (q[0], q[1] + s * .012, q[2]), (q[0], q[1] + s * .012, q[2] + .018), (p[0], p[1] + s * .012, p[2] + .018)], CZARNY, (0, s, .5))

    if lod < 2:                                         # lusterka
        for zn in (-1, 1):
            u = ws[0] - .24; x, _, z = bok(u, u, 0); m.pudlo((zn * (x + .10), u, z + .04), (.20, .10, .13), LAKIER if lod == 0 else CZARNY, .85)
            if lod == 0: m.pudlo((zn * (x + .02), u + .01, z + .01), (.12, .05, .05), CZARNY); m.sciana([(zn * (x + .10 + a), u - .053, z + b) for a, b in ((-.08, .055), (.08, .055), (.075, .15), (-.075, .15))], SZKLO, (0, -1, 0))
    if lod == 0:                                        # szczeliny drzwi, klamki, kierunkowskaz
        drzwi = [ok[0][0] - .16, ok[2][0] - .04] + ([ok[4][0] - .05] if len(ok) > 5 else [-1.0])
        for zn in (-1, 1):
            for u in drzwi:
                a = max(dol(u), prog + .06); zs = z_listy(gora, u) - .05; n = 5
                m.siatka([[ksztalt(zn * (blacha(u, z) + .003), u + d, z) for d in (-.006, .006)] for i in range(n + 1) for z in [a + (zs - a) * i / n]], CZARNY, lambda c, zn=zn: (zn, 0, 0))
            for u in drzwi[1:]: z = z_listy(gora, u) - .16; m.pudlo((zn * (blacha(u, z) + .012), u + .16, z), (.03, .17, .028), LAKIER, .9)
            u = osie[0] - ra - .12; z = z_listy(gora, u) - .22; m.pudlo((zn * (blacha(u, z) + .002), u, z), (.012, .07, .025), POMARANCZ)
        if typ in ("kombi", "suv"):
            for zn in (-1, 1): m.pudlo((zn * W * (xg - .06), (ws[1] + rw[1]) / 2 - .05, H - .02), (.03, (ws[1] - rw[1]) * .8, .035), CHROM, .97)
        m.pudlo((0, rw[1] + .18, H - .01), (.05, .10, .045), CZARNY, .5)
        if typ in ("sedan", "kombi"): m.pudlo((-.5, -h + .10, prog - .06), (.07, .14, .045), CHROM)
    if z_kolami:
        for o in osie:
            for zn in (-1, 1): kolo(m, zn * (W - .115), o, r, r, .20, lod, zn)
    m.do_siatki(S, klucz)
    return dict(nazwa=typ, l=t["l"], w=t["w"], h=t["h"], r=r, osie=list(osie), kx=W - .115)


def autobus(S, klucz, lod, z_kolami):
    """Niskopodłogowy autobus miejski: lakier na dole, wielkie szyby, trzecie drzwi i wyświetlacz."""
    m = Model(); h, W, H, r = 6.0, 1.275, 2.95, .48; osie = (3.3, -2.75); BIALY = (232, 234, 236, 128); prog, zs, zo, zg = .34, 1.12, 2.42, 2.95; ra = r + .07
    R = .28; nr = 4 if lod == 0 else 2
    # Obrys z góry: zaokrąglone narożniki
    ob = [(W - R + R * math.sin(a), h - R + R * math.cos(a), 0) for a in [math.pi / 2 * i / nr for i in range(nr + 1)]]
    st = {-h + R, h - R, *[-4.9 + 1.4 * i for i in range(8)]}
    for o in osie: st = {u for u in st if abs(u - o) > ra + .05} | {o + ra * math.cos(math.pi * i / (8 if lod == 0 else 4)) for i in range((8 if lod == 0 else 4) + 1)}
    st = sorted(st, reverse=True)
    def dol(u):
        for o in osie:
            if abs(u - o) <= ra: return max(prog, r + math.sqrt(max(0, ra * ra - (u - o) ** 2)))
        return prog
    poz = [.0, .12, zs, zs + .05, zo - .05, zo, zo + .30]
    for zn in (-1, 1):
        def slup(x, u):
            a = dol(u); l = [(zn * x, u, max(a, z) if z > .2 else a + z * .8) for z in poz]; l[0] = (zn * x, u, a); l[1] = (zn * x, u, max(a + .01, prog + .12)); l[2] = (zn * x, u, max(l[1][2] + .01, zs))
            k = W - .16; return l + [(zn * (x - .07), u * (1 - .06 / h), zg - .06), (zn * max(0, x - .30), u * (1 - .24 / h), zg)]
        w = [slup(W, u) for u in st]
        def pole(i, j):
            if j == 0: return PLASTIK
            if j in (1,): return LAKIER
            if j in (2, 4): return CZARNY
            if j == 3: return SZKLO
            return BIALY
        m.siatka(w, pole, lambda c, zn=zn: (zn, 0, max(0, c[2] - 2.6) * 6))
        for s in (1, -1):
            w = [slup(x, s * u) for x, u, _ in ob]; m.siatka(w, pole if s > 0 else lambda i, j: LAKIER if j in (1, 2, 3, 4) else pole(i, j), lambda c, zn=zn, s=s: (zn * .5, s * .5, max(0, c[2] - 2.6) * 6))
        if lod == 0:
            for u in [-4.9 + 1.4 * i for i in range(8)]: m.pudlo((zn * (W + .001), u, zs + .05), (.012, .05, zo - zs - .1), CZARNY)     # słupki okien
        for o in osie:
            l = [u for u in st if abs(u - o) <= ra + .001]; m.siatka([[(zn * W, u, dol(u)), (zn * (W - .45), u, dol(u))] for u in l], SPOD, lambda c, o=o: (0, o - c[1], r - c[2])); m.sciana([(zn * (W - .4), u, dol(u)) for u in l], SPOD, (zn, 0, 0))
    x = W - R; fr = lambda x0, x1, z0, z1, s, kol, wys=.0: m.sciana([(a, s * (h + wys), b) for a, b in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))], kol, (0, s, 0))
    fr(-x, x, prog, prog + .12, 1, PLASTIK); fr(-x, x, prog + .12, 1.0, 1, LAKIER); fr(-x, x, 1.0, 2.42, 1, SZKLO); fr(-x, x, 2.42, 2.72, 1, CZARNY)
    fr(-x, x, prog, prog + .12, -1, PLASTIK); fr(-x, x, prog + .12, 1.55, -1, LAKIER); fr(-x, x, 1.55, 2.40, -1, SZKLO); fr(-x, x, 2.40, 2.72, -1, LAKIER)
    for s in (1, -1): m.siatka([[(c * x, s * h, 2.72), (c * (x), s * (h - .06), zg - .06), (c * x, s * (h - .24), zg)] for c in (-1, 1)], BIALY, lambda c, s=s: (0, s, .5))
    m.sciana([(a * (W - .30), b * (h - .24), zg) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], BIALY, (0, 0, 1)); m.sciana([(a * W, b * h, prog) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], SPOD, (0, 0, -1))
    fr(-.72, .72, 2.47, 2.67, 1, POMARANCZ, .006); fr(-.34, .34, 2.45, 2.63, -1, POMARANCZ, .006)
    for zn in (-1, 1):
        fr(zn * .58, zn * .96, .62, .80, 1, SWIATLO, .010); fr(zn * .54, zn * .99, .58, .84, 1, CZARNY, .005); fr(zn * .80, zn * .97, .70, 1.30, -1, CZERWONE, .010); fr(zn * .80, zn * .97, 1.00, 1.14, -1, POMARANCZ, .014)
    for s in (1, -1): fr(-.26, .26, .46, .57, s, TABLICA, .012)
    if lod == 0:
        fr(-.60, .60, .74, 1.36, -1, PLASTIK, .008)
        for i in range(6): fr(-.57, .57, .79 + i * .095, .81 + i * .095, -1, CZARNY, .014)
        for a in (-.55, .1): m.sciana([(a, h + .012, 1.05), (a + .62, h + .012, 1.42), (a + .62, h + .012, 1.45), (a, h + .012, 1.08)], CZARNY, (0, 1, 0))
        m.pudlo((0, -.8, zg), (1.7, 2.4, .22), BIALY, .94)
    # W tym układzie prawa strona auta (drzwi) to x ujemne: po zapisie do Unity oś X zmienia znak
    for u in (4.75, .55, -4.45):
        m.sciana([(-W - .006, u + a, b) for a, b in ((-.62, .40), (.62, .40), (.62, 2.40), (-.62, 2.40))], CZARNY, (-1, 0, 0))
        for d in (-.31, .31): m.sciana([(-W - .012, u + d + a, b) for a, b in ((-.25, .52), (.25, .52), (.25, 2.32), (-.25, 2.32))], SZKLO, (-1, 0, 0))
    if lod < 2:
        for zn in (-1, 1): m.pudlo((zn * (W + .17), h - .10, 1.72), (.16, .10, .42), CZARNY, .95); m.pudlo((zn * (W + .06), h - .16, 2.16), (.30, .05, .05), CZARNY)
    if z_kolami:
        for o in osie:
            for zn in (-1, 1): kolo(m, zn * (W - .16), o, r, r, .28, lod, zn)
    m.do_siatki(S, klucz)
    return dict(nazwa="autobus", l=2 * h, w=2 * W, h=H, r=r, osie=list(osie), kx=W - .16)


def zbuduj(S):
    """Auta zaparkowane (z kołami, trzy poziomy), jadące (bez kół) i osobno koła."""
    opis = []
    for typ in TYPY:
        for lod in range(3): d = samochod(S, (f"Auto_{typ}_{lod}", 0, 0), typ, lod, True)
        samochod(S, (f"Auto_{typ}_jazda", 0, 0), typ, 0, False); opis.append(d)
    opis.append(autobus(S, ("Auto_autobus_jazda", 0, 0), 0, False))
    for d in opis:
        m = Model(); kolo(m, 0, 0, 0, d["r"], .28 if d["nazwa"] == "autobus" else .20, 0, 1); m.do_siatki(S, (f"Auto_{d['nazwa']}_kolo", 0, 0))
    return opis
