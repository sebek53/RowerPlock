"""Stare Miasto: dołącza dane z dane/opis_miasto.json do opisu osiedla i buduje kamienice, zabytki, molo i Wisłę.

Bez importu Blendera na górze, bo korzysta z niego też zycie.py. Układ: x wschód, y północ, z w górę.
"""
import json
import math
import random
from collections import defaultdict
from pathlib import Path

TU = Path(__file__).resolve().parent
RATUSZ, FARA, DZWONNICA, KATEDRA, ZAMEK, AMFITEATR, KAWIARNIA, KRZYWOUSTY = 230960703, 201172647, 238232070, 238335336, 238132192, 201172646, 424828932, 1015843109
WIEZE = {238132190: (23, (176, 104, 84)), 238077877: (24, (226, 214, 196))}      # wieża zamkowa i dzwonnica św. Dominika
FONTANNA = (-176.9, -905)                               # Afrodyta na Starym Rynku
RATUSZ_XY = (-220, -879)
RYNEK = (-158, -918)                                    # środek Starego Rynku
MUR, MIEDZ, CEGLA, KREM = (196, 190, 178), (132, 168, 150), (172, 100, 82), (244, 238, 222)
ELEWACJE = [(240, 214, 150), (232, 184, 128), (226, 168, 146), (244, 238, 224), (216, 198, 162), (240, 226, 192), (202, 208, 192), (228, 200, 194), (246, 228, 182), (208, 178, 150), (196, 204, 212), (236, 208, 176)]


def wewn(p, w):
    t = False
    for i in range(len(w)):
        a, b = w[i], w[i - 1]
        if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1]) + a[0]: t = not t
    return t


def srodek(p): return sum(q[0] for q in p) / len(p), sum(q[1] for q in p) / len(p)


def dolacz(D):
    """Dokłada Stare Miasto do opisu osiedla. Stare elementy zostają na początku list, więc osiedle się nie zmienia."""
    M = json.loads((TU / "dane" / "opis_miasto.json").read_text(encoding="utf-8")); zast = {b["id"] for b in D["budynki"] if b["blisko"]}
    nowe = [{**b, "miasto": True} for b in M["budynki"] if b["id"] not in zast]; ids = {b["id"] for b in nowe}
    D["budynki"] = [b for b in D["budynki"] if b["id"] not in ids] + nowe
    D["sciany"] += [[k, p[:-1] if p[0] == p[-1] else p] for k, l in (("rynek", M["place"]), ("plaza", M["plaze"])) for p in l] + M["sciany"]
    for k in ("linie", "przejscia", "ploty", "zywoploty", "auta", "trasy"): D[k] += M[k]
    # Drobne krzaki na skarpie przerzedzone: zostaje co trzeci
    D["drzewa"] += [t for i, t in enumerate(M["drzewa"]) if t[2] > 1.9 or i % 3 == 0]
    for k, v in M["slupy"].items(): D["slupy"][k] = D["slupy"].get(k, []) + v
    D["barwy"].update(M["barwy"]); D["teren"] = {k: M["teren"][k] for k in ("x0", "y0", "krok", "nx", "ny", "z")}
    # Ze zdjęcia trafiają się „auta” i „drzewa” w rzece (łódki) i na płycie rynku (parasole)
    t = D["teren"]; woda = M["woda"] + .5; sucho = lambda p: t["z"][min(t["ny"] - 1, max(0, round((p[1] - t["y0"]) / t["krok"]))) * t["nx"] + min(t["nx"] - 1, max(0, round((p[0] - t["x0"]) / t["krok"])))] > woda
    def wys(x, y):
        u, v = (x - t["x0"]) / t["krok"], (y - t["y0"]) / t["krok"]; i, j = min(t["nx"] - 2, max(0, int(u))), min(t["ny"] - 2, max(0, int(v))); u -= i; v -= j; w = lambda q, r: t["z"][(j + r) * t["nx"] + i + q]
        return (w(0, 0) * (1 - u) + w(1, 0) * u) * (1 - v) + (w(0, 1) * (1 - u) + w(1, 1) * u) * v
    spad = lambda a: abs(wys(a[0] + math.cos(a[2]) * 1.3, a[1] + math.sin(a[2]) * 1.3) - wys(a[0] - math.cos(a[2]) * 1.3, a[1] - math.sin(a[2]) * 1.3))      # na skarpie nikt nie parkuje
    D["drzewa"] = [q for q in D["drzewa"] if sucho(q)]; D["auta"] = [a for a in D["auta"] if sucho(a) and not any(wewn(a[:2], p) for p in M["place"] + M["plaze"]) and spad(a) < .6]
    D["miasto"] = {k: M[k] for k in ("obszar", "woda", "mola", "place")} | {"fontanna": FONTANNA}


def w_miescie(p, D): return wewn(p, D["miasto"]["obszar"])


def zabytkowe(p): return -420 < p[0] < 330 and -1130 < p[1] < -780


# ------------------------------------------------------------------ geometria obrysów

def uporzadkuj(p):
    """Obrys przeciwnie do wskazówek zegara, bez punktów leżących na prostej i bez krótkich boków."""
    if sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(p, p[1:] + p[:1])) < 0: p = p[::-1]
    p = [tuple(q) for q in p]; zmiana = True
    while zmiana and len(p) > 3:
        zmiana = False
        for i in range(len(p)):
            a, b, c = p[i - 1], p[i], p[(i + 1) % len(p)]; l = math.dist(a, c)
            if math.dist(a, b) < .3 or l < .05 or abs((c[0] - a[0]) * (b[1] - a[1]) - (c[1] - a[1]) * (b[0] - a[0])) / l < .16: del p[i]; zmiana = True; break
    return p


def odsun(p, d):
    """Obrys przesunięty do środka o d[i] przy boku i; None, gdy boki zaczynają się krzyżować."""
    n = len(p); w = []
    t = [((b[0] - a[0]) / math.dist(a, b), (b[1] - a[1]) / math.dist(a, b)) for a, b in zip(p, p[1:] + p[:1])]
    for i in range(n):
        u, v = t[i - 1], t[i]; du, dv = d[i - 1], d[i]; il = u[0] * v[1] - u[1] * v[0]; q = p[i]
        if abs(il) < .09: s = (du + dv) / 2; w.append((q[0] - v[1] * s, q[1] + v[0] * s)); continue
        # Punkt wspólny dwóch przesuniętych prostych: q + u*a + v*b, gdzie odległości od boków to du i dv
        w.append((q[0] + (v[0] * du - u[0] * dv) / il, q[1] + (v[1] * du - u[1] * dv) / il))
    for i in range(n):
        a, b = w[i], w[(i + 1) % n]
        if (b[0] - a[0]) * t[i][0] + (b[1] - a[1]) * t[i][1] < -.02: return None
    return w


def osie(p):
    """Najmniejszy prostokąt na obrysie: środek, kierunek dłuższej osi, długość i szerokość."""
    naj = None
    for a, b in zip(p, p[1:] + p[:1]):
        l = math.dist(a, b)
        if l < .5: continue
        t = ((b[0] - a[0]) / l, (b[1] - a[1]) / l); u = [q[0] * t[0] + q[1] * t[1] for q in p]; w = [-q[0] * t[1] + q[1] * t[0] for q in p]
        du, dw = max(u) - min(u), max(w) - min(w); su, sw = (max(u) + min(u)) / 2, (max(w) + min(w)) / 2
        if naj is None or du * dw < naj[0]:
            c = (su * t[0] - sw * t[1], su * t[1] + sw * t[0]); naj = (du * dw, c, t, du, dw) if du >= dw else (du * dw, c, (-t[1], t[0]), dw, du)
    return naj[1:]


class Budowniczy:
    """Trzyma narzędzia z osiedle.py (siatki, ściany, teren) i dane, żeby nie przekazywać ich w każdej funkcji."""

    def __init__(self, D, S, K, n):
        self.D, self.S, self.K = D, S, K; self.__dict__.update(n); self.kosz = defaultdict(list)
        for b in D["budynki"]:
            if b["blisko"]:
                p = b["p"]
                for i in range(int(min(q[0] for q in p) // 20), int(max(q[0] for q in p) // 20) + 1):
                    for j in range(int(min(q[1] for q in p) // 20), int(max(q[1] for q in p) // 20) + 1): self.kosz[i, j].append(b)
        self.drogi = defaultdict(list)
        for l in D["linie"]:
            if l["schody"]: continue
            for a, b in zip(l["p"], l["p"][1:]):
                ile = max(1, int(math.dist(a, b) // 4))
                for i in range(ile + 1): q = (a[0] + (b[0] - a[0]) * i / ile, a[1] + (b[1] - a[1]) * i / ile); self.drogi[int(q[0] // 10), int(q[1] // 10)].append(q)

    # ---- bryły pomocnicze

    def klucz(self, mat, x, y): return mat, int(x // self.KAWALEK), int(y // self.KAWALEK)

    def mury(self, p, dol, h, kolor, mat="Elewacja", z0=None):
        """Ściany obrysu z cieniem przy ziemi i pod okapem oraz kolizja."""
        z0 = dol + .6 if z0 is None else z0; k = self.klucz(mat, *p[0]); c = self.ciemniej
        for a, b in zip(p, p[1:] + p[:1]):
            # Cień przy ziemi idzie za terenem, bo na stoku jeden róg stoi dużo niżej od drugiego
            za, zb = (max(dol + .1, min(self.z_terenu(*q) + self.PODN, h - 2.6)) for q in (a, b))
            for (a1, b1), (a2, b2), k1, k2 in (((dol, dol), (za, zb), c(kolor, .7), c(kolor, .7)), ((za, zb), (za + 1.4, zb + 1.4), c(kolor, .7), kolor), ((za + 1.4, zb + 1.4), (h - 1, h - 1), kolor, kolor), ((h - 1, h - 1), (h, h), kolor, c(kolor, .84))):
                self.S.wielokat(mat, [(*a, a1), (*b, b1), (*b, b2), (*a, a2)], [k1, k1, k2, k2], klucz=k)
            self.K.wielokat("Kolizja", [(*a, dol), (*b, dol), (*b, h), (*a, h)], (0, 0, 0))

    def plasko(self, p, z, kolor, mat="Dach", kolizja=False):
        from mathutils import Vector as V
        from mathutils.geometry import tessellate_polygon
        for t in tessellate_polygon([[V((*q, 0)) for q in p]]):
            f = [(*p[i], z) for i in t]
            if (f[1][0] - f[0][0]) * (f[2][1] - f[0][1]) - (f[1][1] - f[0][1]) * (f[2][0] - f[0][0]) < 0: f = f[::-1]
            self.S.wielokat(mat, f, kolor, (0, 0, 1), self.klucz(mat, *p[0]))
            if kolizja: self.K.wielokat("Kolizja", f, (0, 0, 0))

    def obrot(self, x, y, profil, kolor, mat="Elewacja", n=16, kat=0.0):
        """Bryła obrotowa: profil to lista (promień, wysokość) z dołu do góry. Mała liczba boków daje graniastosłup."""
        k = self.klucz(mat, x, y); o = [(math.cos(kat + math.tau * i / n), math.sin(kat + math.tau * i / n)) for i in range(n + 1)]
        for (r1, z1), (r2, z2) in zip(profil, profil[1:]):
            for (c1, s1), (c2, s2) in zip(o, o[1:]):
                f = [(x + c1 * r1, y + s1 * r1, z1), (x + c2 * r1, y + s2 * r1, z1), (x + c2 * r2, y + s2 * r2, z2), (x + c1 * r2, y + s1 * r2, z2)]
                if r1 < .01: f = [f[0], f[2], f[3]]
                elif r2 < .01: f = f[:3]
                self.S.wielokat(mat, f, kolor, klucz=k)

    def dwuspadowy(self, c, t, dl, sz, z, wys, kolor, mat="Dach", okap=.5, szczyt=None):
        """Dach dwuspadowy z kalenicą wzdłuż t; szczyty zamknięte ścianą w kolorze szczyt."""
        n = (-t[1], t[0]); P = lambda u, w, h: (c[0] + t[0] * u + n[0] * w, c[1] + t[1] * u + n[1] * w, h); a, b = dl / 2 + okap, sz / 2 + okap; d = wys * okap / (sz / 2); k = self.klucz(mat, *c)
        self.S.wielokat(mat, [P(-a, -b, z - d), P(a, -b, z - d), P(a, 0, z + wys), P(-a, 0, z + wys)], kolor, klucz=k); self.S.wielokat(mat, [P(a, b, z - d), P(-a, b, z - d), P(-a, 0, z + wys), P(a, 0, z + wys)], kolor, klucz=k)
        self.S.wielokat("Beton", [P(-a, 0, z + wys - .05), P(a, 0, z + wys - .05), P(a, -b, z - d - .05), P(-a, -b, z - d - .05)], (150, 146, 140), klucz=self.klucz("Beton", *c)); self.S.wielokat("Beton", [P(a, 0, z + wys - .05), P(-a, 0, z + wys - .05), P(-a, b, z - d - .05), P(a, b, z - d - .05)], (150, 146, 140), klucz=self.klucz("Beton", *c))
        if szczyt:
            e = self.klucz("Elewacja", *c)
            self.S.wielokat("Elewacja", [P(dl / 2, -sz / 2, z), P(dl / 2, sz / 2, z), P(dl / 2, 0, z + wys)], szczyt, klucz=e); self.S.wielokat("Elewacja", [P(-dl / 2, sz / 2, z), P(-dl / 2, -sz / 2, z), P(-dl / 2, 0, z + wys)], szczyt, klucz=e)

    def luk(self, pl, s, z, sz, wy, od, kolor, mat="Szyba"):
        """Okno albo wnęka z półkolistą górą: prostokąt i trzy węższe pasy."""
        r = sz / 2; pl(mat, s, z + (wy - r) / 2, sz, wy - r, od, kolor)
        for i, (w, h) in enumerate(((.94, .34), (.76, .31), (.44, .22))): pl(mat, s, z + wy - r + r * (.17 + i * .32), sz * w, r * h, od, kolor)

    def okna_wysokie(self, a, b, z, co, sz, wy, rama=None, brzeg=1.5):
        """Rząd wysokich okien z łukiem na ścianie a-b."""
        l = math.dist(a, b)
        if l < 2.4: return
        pl, _, l, _ = self.sciana(a, b); ile = max(1, int((l - brzeg) // co))
        for i in range(ile):
            s = l * (i + .5) / ile
            if rama: self.luk(pl, s, z - .15, sz + .36, wy + .33, .03, rama, "Elewacja")
            self.luk(pl, s, z, sz, wy, .05, (70, 84, 98))

    # ---- kamienice

    def sasiad(self, x, y, ja):
        for b in self.kosz[int(x // 20), int(y // 20)]:
            if b["id"] != ja and wewn((x, y), b["p"]): return b

    def do_ulicy(self, x, y):
        i, j = int(x // 10), int(y // 10)
        return min((math.dist((x, y), q) for a in (-1, 0, 1) for b in (-1, 0, 1) for q in self.drogi.get((i + a, j + b), ())), default=99)

    def dach(self, p, wolne, h, kolor, czerwony, maks):
        """Połacie nad prawdziwym obrysem: spadek od wolnych ścian, przy sąsiadach pionowy szczyt. Zwraca odsunięcie i wysokość."""
        d = maks; wn = None
        while d > 1.1:
            wn = odsun(p, [d if w else 0 for w in wolne])
            if wn and all(wewn(((q[0] * .98 + o[0] * .02), (q[1] * .98 + o[1] * .02)), p) or min(math.dist(q, e) for e in p) < .1 for q, o in zip(wn, [srodek(p)] * len(p))): break
            wn = None; d *= .84
        mat = "Dachowka" if czerwony else "Dach"
        if wn is None: self.plasko(p, h, kolor); return 0, 0
        wys = d * (.78 if czerwony else .42); ok = odsun(p, [-.4 if w else 0 for w in wolne]) or p; kl = self.klucz(mat, *p[0]); n = len(p)
        for i in range(n):
            j = (i + 1) % n
            f = [(*ok[i], h - .12), (*ok[j], h - .12), (*wn[j], h + wys), (*wn[i], h + wys)]
            if wolne[i]: self.S.wielokat(mat, f, self.ciemniej(kolor, 1.06), klucz=kl)
            else: self.S.wielokat("Elewacja", f, (206, 190, 170), klucz=self.klucz("Elewacja", *p[0]))
        if abs(sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(wn, wn[1:] + wn[:1]))) > 1: self.plasko(wn, h + wys, self.ciemniej(kolor, .96), mat)
        return d, wys

    def kamienica(self, b):
        p = uporzadkuj(b["p"])
        if len(p) < 3: return
        r = random.Random(b["id"]); n = len(p); zt = [self.z_terenu(*q) for q in p]; dol, z0 = min(zt) - .9, sum(zt) / n + self.PODN; pi = b["pietra"]
        if b["id"] != RATUSZ: z0 = max(z0, max(zt) - .6)               # na stoku parter jest na wysokości górnej ulicy, a od dołu widać wyższy cokół
        pole = abs(sum(a[0] * c[1] - c[0] * a[1] for a, c in zip(p, p[1:] + p[:1]))) / 2; c_, t_, dl_, sz_ = osie(p); gosp = b["typ"] in ("garage", "garages", "service", "outbuilding", "farm_auxiliary", "warehouse") or pole < 28
        stare = not gosp and pole < 1100; dach = tuple(b["dach"]); czerwony = dach[0] > dach[2] + 24; nowy = pole > 1100 or pi >= 5
        kolor = (206, 208, 206) if nowy and not stare else r.choice(ELEWACJE) if not gosp else r.choice(((190, 182, 168), (204, 192, 170), (176, 168, 158)))
        if b["id"] == ZAMEK or b["nazwa"].startswith("Muzeum Diec"): kolor = (206, 138, 112)
        if b["id"] == RATUSZ or b["nazwa"] in ("Aula Ratusza", "Odwach"): kolor, pi = KREM, 1 if b["nazwa"] == "Odwach" else 3
        pw = 3.5 if not gosp else 2.9; h = z0 + .5 + pi * pw; b["h"] = h; self.mury(p, dol, h, kolor, z0=z0); boki = list(zip(p, p[1:] + p[:1]))
        wolne, ulica = [], []
        for a, c in boki:
            l = math.dist(a, c); nx, ny = (c[1] - a[1]) / l, (a[0] - c[0]) / l; ob = [self.sasiad(a[0] + (c[0] - a[0]) * f + nx * .55, a[1] + (c[1] - a[1]) * f + ny * .55, b["id"]) for f in (.15, .38, .62, .85)]
            wolne.append(sum(o is not None and (o.get("pietra", 1) >= min(pi, 2)) for o in ob) < 3); m = ((a[0] + c[0]) / 2 + nx * 5, (a[1] + c[1]) / 2 + ny * 5); ulica.append(wolne[-1] and self.do_ulicy(*m) < 11 and self.sasiad(*m, b["id"]) is None)
        if not any(wolne): wolne[max(range(n), key=lambda i: math.dist(*boki[i]))] = True
        d = wys = 0
        if (czerwony or stare and pi >= 2 or b["id"] == RATUSZ) and sz_ < 34: d, wys = self.dach(p, wolne, h, dach, czerwony, min(6.5, sz_ / 2 * .97) if pole > 30 else sz_ / 2 * .9)
        else: self.plasko(p, h, dach)
        if not b["blisko"]: return
        gzyms = self.ciemniej(kolor, 1.14)
        for i, (a, c) in enumerate(boki):
            l = math.dist(a, c)
            if not wolne[i] or l < 2.2 or gosp:
                if gosp and l > 3.4 and wolne[i]: pl, _, _, _ = self.sciana(a, c); pl("Drzwi", l / 2, self.przy_scianie(a, c, l / 2, z0) + 1.1, min(2.4, l * .6), 2.1, .03, r.choice(((112, 84, 62), (96, 104, 100), (128, 124, 118))))
                continue
            pl, bl, _, _ = self.sciana(a, c); ul = ulica[i]; co = 2.7 if stare else 3.3; m = max(1, int((l - .5) // co)); od = l / m; szo, wyo = (1.05, 1.75) if stare else (1.8, 1.55)
            if ul:
                bl("Beton", l / 2, h - .42, l + .2, .42, .38, gzyms, -.04); bl("Beton", l / 2, z0 + .5 + pw - .1, l, .2, .14, gzyms, -.02)
                nx, ny = (c[1] - a[1]) / l * .02, (a[0] - c[0]) / l * .02; za, zc = (self.przy_scianie(a, c, s, z0) for s in (0, l))
                self.S.wielokat("Elewacja", [(a[0] + nx, a[1] + ny, za - .5), (c[0] + nx, c[1] + ny, zc - .5), (c[0] + nx, c[1] + ny, zc + .6), (a[0] + nx, a[1] + ny, za + .6)], self.ciemniej(MUR, .74))
            brama = m // 2 if ul else -1; sklep = ul and stare and kolor != KREM and (zabytkowe(a) and r.random() < .62 or r.random() < .25)
            for k in range(pi):
                for j in range(m):
                    s = (j + .5) * od; z = z0 + .5 + k * pw + 1.75; zs = self.przy_scianie(a, c, s, z0)
                    if k == 0 and j == brama: self.drzwi(pl, bl, s, zs, r)
                    elif k == 0 and sklep: self.witryna(pl, bl, s, zs, od, r)
                    elif k == 0 and ul and z0 - zs > 1.3: pl("Elewacja", s, zs + 1.05, 1.1, .75, .03, gzyms); pl("Szyba", s, zs + 1.05, .9, .55, .05, (58, 68, 78))      # okienko piwnicy
                    if k == 0 and (j == brama or sklep) and z0 - zs < 2.2: continue
                    if not ul and r.random() < .25: continue
                    szkl = self.ciemniej((92, 112, 128), r.uniform(.7, 1.15))
                    if ul:
                        pl("Elewacja", s, z, szo + .38, wyo + .42, .025, gzyms); pl("Elewacja", s, z, szo, wyo, .04, (240, 238, 232))
                        for zn in (-1, 1): pl("Szyba", s + zn * szo / 4, z - .16, szo / 2 - .1, wyo * .68, .055, self.wneka(szkl)); pl("Szyba", s + zn * szo / 4, z + wyo * .37, szo / 2 - .1, wyo * .18, .055, self.ciemniej(szkl, .6))
                        bl("Beton", s, z - wyo / 2 - .16, szo + .44, .1, .16, gzyms)
                        if k and r.random() < .05: bl("Zywoplot", s, z - wyo / 2 - .04, szo, .22, .18, (92, 130, 62)); bl("Lakier", s, z - wyo / 2 + .14, szo * .9, .08, .14, r.choice(((210, 60, 70), (236, 130, 160), (246, 210, 90))), .02)
                    else: pl("Elewacja", s, z, szo, wyo, .02, (226, 224, 216)); pl("Szyba", s, z, szo - .16, wyo - .16, .035, self.wneka(szkl))
            # Lukarny na połaci od ulicy i kominy
            if ul and czerwony and d > 3 and l > 7 and pi > 1:
                t = ((c[0] - a[0]) / l, (c[1] - a[1]) / l); kat = math.atan2(t[1], t[0]); ile = int(l // 5.4)
                for j in range(ile):
                    s = l * (j + .5) / ile; q = (a[0] + t[0] * s - t[1] * 1.9, a[1] + t[1] * s + t[0] * 1.9); zz = h + 1.9 * wys / d - .75
                    self.S.pudlo("Elewacja", (*q, zz), (1.3, 1.9, 1.35), kolor, kat); self.S.pudlo("Dachowka", (*q, zz + 1.35), (1.6, 2.2, .14), dach, kat)
                    f = (q[0] + t[1] * .97, q[1] - t[0] * .97); self.S.pudlo("Szyba", (*f, zz + .35), (.85, .04, .85), (74, 92, 108), kat)
        if wys > 1:
            for _ in range(1 + int(pole > 160)):
                q = (c_[0] + t_[0] * r.uniform(-.34, .34) * dl_ - t_[1] * r.uniform(-.12, .12) * sz_, c_[1] + t_[1] * r.uniform(-.34, .34) * dl_ + t_[0] * r.uniform(-.12, .12) * sz_)
                if wewn(q, p): self.S.pudlo("Beton", (*q, h + wys * .45), (1.3, .6, wys * .55 + 1.1), (176, 112, 92), math.atan2(t_[1], t_[0]))
        if b["nazwa"] and not b["nazwa"].startswith("Muzeum Diec"):
            i = max(range(n), key=lambda q: math.dist(*boki[q]) * (2 if ulica[q] else 1)); self.tabliczka(*boki[i], b["nazwa"], min(h - .7, z0 + 4.35), 8)
        return p, z0, h, d, wys, boki

    def przy_scianie(self, a, c, s, z0):
        """Wysokość chodnika pod ścianą a-c w odległości s od jej początku; najwyżej trochę ponad parterem."""
        l = math.dist(a, c); tx, ty = (c[0] - a[0]) / l, (c[1] - a[1]) / l; return min(z0 + .7, self.z_terenu(a[0] + tx * s + ty * .5, a[1] + ty * s - tx * .5) + self.PODN)

    def tabliczka(self, a, c, tekst, z, szer):
        l = math.dist(a, c); nn = ((c[1] - a[1]) / l, (a[0] - c[0]) / l)
        self.napisy.append(dict(t=tekst.replace(" ***", "").replace(" w Płocku", ""), t2="", p=[(a[0] + c[0]) / 2 + nn[0] * .2, (a[1] + c[1]) / 2 + nn[1] * .2, z], n=list(nn), typ=1, s=min(l * .7, szer)))

    def drzwi(self, pl, bl, s, z0, r):
        kol = r.choice(((96, 62, 40), (70, 84, 62), (110, 74, 46), (62, 54, 50), (84, 46, 38)))
        self.luk(pl, s, z0, 1.75, 2.95, .03, (226, 218, 202), "Elewacja"); self.luk(pl, s, z0, 1.4, 2.72, .05, kol, "Drzwi"); pl("Drzwi", s, z0 + 1.05, .03, 2.1, .06, self.ciemniej(kol, .5))
        for zn in (-1, 1): pl("Szyba", s + zn * .34, z0 + 1.55, .4, .8, .06, (64, 76, 86)); pl("Drzwi", s + zn * .34, z0 + .6, .44, .7, .06, self.ciemniej(kol, .8))
        bl("Beton", s, z0 - .25, 1.9, .33, .42, (176, 172, 164)); bl("Metal", s + .1, z0 + 1.05, .04, .18, .05, (196, 176, 110), .06)

    def witryna(self, pl, bl, s, z0, od, r):
        kol = r.choice(((60, 70, 66), (106, 66, 46), (52, 58, 72), (120, 42, 40), (226, 222, 212))); w = od - .5
        pl("Elewacja", s, z0 + 1.55, w, 2.7, .03, kol); pl("Szyba", s, z0 + 1.5, w - .24, 1.9, .05, self.wneka((118, 136, 146)))
        if r.random() < .35:                            # markiza
            bl("Lakier", s, z0 + 2.75, w + .1, .16, 1.1, r.choice(((170, 52, 46), (60, 110, 80), (226, 214, 190), (70, 90, 130))))

    # ---- zabytki

    def ratusz(self, b):
        """Klasycystyczny ratusz: ryzalit z frontonem, balkon z kwiatami i ciemna wieżyczka z zegarem."""
        p, z0, h, d, wys, boki = self.kamienica(b)
        def ocena(e): l = math.dist(*e); m = ((e[0][0] + e[1][0]) / 2, (e[0][1] + e[1][1]) / 2); nn = ((e[1][1] - e[0][1]) / l, (e[0][0] - e[1][0]) / l); o = math.dist(m, RYNEK); return l * max(0, (nn[0] * (RYNEK[0] - m[0]) + nn[1] * (RYNEK[1] - m[1])) / o)
        a, c = max(boki, key=ocena); pl, bl, l, nn = self.sciana(a, c); t = ((c[0] - a[0]) / l, (c[1] - a[1]) / l); kat = math.atan2(t[1], t[0]); s = l / 2; sz = min(11, l * .5); g = .9
        P = lambda u, w: (a[0] + t[0] * u + nn.x * w, a[1] + t[1] * u + nn.y * w)
        self.bryla("Elewacja", (*P(s, g / 2), z0 - .5), (sz, g, h - z0 + .5), KREM, kat); e0, e1 = P(s - sz / 2, g), P(s + sz / 2, g); pl, bl, _, _ = self.sciana(e0, e1); q = sz / 2
        self.dwuspadowy(P(s, -1), (nn.x, nn.y), 4.0, sz + .6, h, 2.5, (150, 158, 160), okap=.3, szczyt=KREM); bl("Beton", q, h - .35, sz + .5, .35, .35, (252, 248, 236), -.05)
        self.luk(pl, q, z0, 2.5, 3.6, .04, (252, 248, 236), "Elewacja"); self.luk(pl, q, z0, 2.0, 3.3, .06, (98, 62, 40), "Drzwi"); bl("Beton", q, z0 + 3.9, 4.6, .2, 1.3, (214, 208, 196))
        for u in (-2.2, 2.2): bl("Beton", q + u, z0 - .3, .45, 4.2, .45, (232, 226, 212), .75)
        for i in range(19): bl("Metal", q - 2.2 + i * .245, z0 + 4.1, .03, .95, .03, (40, 42, 44), 1.24)
        bl("Metal", q, z0 + 5.03, 4.5, .05, .06, (40, 42, 44), 1.22); bl("Zywoplot", q, z0 + 4.85, 4.3, .26, .24, (84, 126, 60), 1.3)
        for i in range(16): bl("Lakier", q - 2 + i * .27, z0 + 5.02, .14, .14, .14, (206, 44, 50), 1.38)
        for u in (-3.6, 0, 3.6):
            for k in (1, 2): z = z0 + .5 + 3.5 * k + .8; pl("Elewacja", q + u, z + 1, 1.5, 2.3, .03, (252, 248, 236)); self.luk(pl, q + u, z, 1.15, 2.05, .05, (74, 90, 104))
        for u in (-sz / 2 + .4, -1.85, 1.85, sz / 2 - .4): bl("Elewacja", q + u, z0 + 4.2, .5, h - z0 - 4.6, .14, (252, 248, 236))
        x, y = P(s, -6.0); zw = h + wys * .55; w8 = math.pi / 8; cz = (52, 50, 50)
        self.S.pudlo("Elewacja", (x, y, zw - 1), (4.6, 4.6, 3.2), (236, 230, 214), kat); self.S.pudlo("Dach", (x, y, zw + 2.2), (5.1, 5.1, .3), cz, kat)
        self.obrot(x, y, [(2.1, zw + 2.5), (2.1, zw + 6.6)], cz, "Drewno", 8, kat + w8); self.obrot(x, y, [(2.6, zw + 6.5), (2.2, zw + 7.3), (1.3, zw + 8.3), (.9, zw + 8.7), (.9, zw + 9.9), (1.15, zw + 9.9), (.5, zw + 11), (.08, zw + 12.4), (.05, zw + 14.6)], (64, 62, 62), "Dach", 8, kat + w8)
        for i in range(4):
            f = kat + i * math.pi / 2; o = (math.cos(f), math.sin(f)); e = (x + o[0] * 2.0, y + o[1] * 2.0); pz, _, _, _ = self.sciana((e[0] - -o[1] * .9, e[1] - o[0] * .9), (e[0] + -o[1] * .9, e[1] + o[0] * .9))
            pz("Elewacja", .9, zw + 4.9, 1.5, 1.5, .03, (246, 244, 236)); pz("Metal", .9, zw + 5.15, .07, .6, .05, (30, 30, 30)); pz("Metal", 1.05, zw + 4.9, .42, .07, .05, (30, 30, 30))
        self.S.pudlo("Metal", (x, y, zw + 14.2), (1.1, .05, .5), (190, 160, 70), kat)

    def fara(self, b):
        """Kościół św. Bartłomieja: białe mury, wysoki zielony dach."""
        p = uporzadkuj(b["p"]); z0 = self.z_terenu(*srodek(p)) + self.PODN; dol = min(self.z_terenu(*q) for q in p) - .6; h = z0 + 11; kol = (240, 236, 226); self.mury(p, dol, h, kol, z0=z0); c, t, dl, sz = osie(p)
        for a, e in zip(p, p[1:] + p[:1]):
            self.okna_wysokie(a, e, z0 + 4.2, 5.2, 1.5, 4.4, (214, 206, 190))
            if math.dist(a, e) > 1: _, bl, l, _ = self.sciana(a, e); bl("Beton", l / 2, h - .5, l, .5, .35, (250, 246, 238)); bl("Beton", l / 2, z0 - .3, l, 1.1, .12, (186, 180, 168))
        self.dach(p, [True] * len(p), h, MIEDZ, False, sz * .34); d = sz * .3; self.dwuspadowy(c, t, dl * .6, sz * .46, h + d * .36, sz * .25, MIEDZ, okap=.3, szczyt=kol); a, e = max(zip(p, p[1:] + p[:1]), key=lambda q: math.dist(*q)); self.tabliczka(a, e, "Fara św. Bartłomieja", z0 + 3, 7)

    def dzwonnica(self, b):
        """Biała dzwonnica z ciemnym baniastym hełmem."""
        x, y = srodek(b["p"]); c, t, _, _ = osie(uporzadkuj(b["p"])); kat = math.atan2(t[1], t[0]); z0 = self.z_terenu(x, y); bok = 7.6; kol = (244, 240, 230); pol = bok / math.sqrt(2)
        for w, z1, z2 in ((bok + .8, -.6, 4), (bok, 4, 12), (bok - .6, 12, 19)):
            self.bryla("Elewacja", (x, y, z0 + z1), (w, w, z2 - z1), kol, kat); self.S.pudlo("Beton", (x, y, z0 + z2 - .2), (w + .7, w + .7, .4), (226, 220, 206), kat)
        for i in range(4):
            f = kat + i * math.pi / 2; o = (math.cos(f), math.sin(f)); w = (bok - .6) / 2; e = (x + o[0] * w, y + o[1] * w); pl, _, _, _ = self.sciana((e[0] + o[1] * 2, e[1] - o[0] * 2), (e[0] - o[1] * 2, e[1] + o[0] * 2))
            self.luk(pl, 2, z0 + 13.2, 1.9, 4.2, .05, (58, 58, 62), "Drewno"); self.luk(pl, 2, z0 + 6, 1.2, 3.2, .35, (74, 88, 100))
        self.obrot(x, y, [(pol * 1.02, z0 + 19.1), (pol * .8, z0 + 20.4), (pol * .86, z0 + 21.6), (pol * .9, z0 + 22.6), (pol * .72, z0 + 24), (pol * .3, z0 + 25.2), (pol * .24, z0 + 26.8), (pol * .34, z0 + 27.4), (pol * .2, z0 + 28.6), (.06, z0 + 30)], (70, 66, 66), "Dach", 8, kat + math.pi / 8); self.krzyz(x, y, z0 + 30, kat)

    def krzyz(self, x, y, z, kat, w=1.0): self.S.pudlo("Metal", (x, y, z - .3), (.09, .09, 1.9 * w), (214, 180, 90), kat); self.S.pudlo("Metal", (x, y, z + .95 * w), (1.0 * w, .09, .09), (214, 180, 90), kat)

    def katedra(self, b):
        """Ceglana katedra: dwie wieże od zachodu, nawa z transeptem i zielona żebrowana kopuła."""
        p = uporzadkuj(b["p"]); c, t, dl, sz = osie(p); n_ = lambda: (-t[1], t[0])
        if t[0] < 0: t = (-t[0], -t[1])
        n = n_(); kat = math.atan2(t[1], t[0]); P = lambda u, w: (c[0] + t[0] * u + n[0] * w, c[1] + t[1] * u + n[1] * w); z0 = max(self.z_terenu(*q) for q in p) + self.PODN; dol = min(self.z_terenu(*q) for q in p) - .8; zielen, kamien = (126, 166, 146), (206, 196, 178)
        h = z0 + 9; self.mury(p, dol, h, CEGLA, z0=z0); self.dach(p, [True] * len(p), h, zielen, False, 3.2)
        for a, e in zip(p, p[1:] + p[:1]):
            self.okna_wysokie(a, e, z0 + 3, 4.6, 1.3, 4.4, kamien)
            if math.dist(a, e) > 1: _, bl, l, _ = self.sciana(a, e); bl("Beton", l / 2, z0 - .8, l, 2.1, .1, kamien); bl("Beton", l / 2, h - .4, l, .4, .25, kamien)
        skrz = dl * .1; hn = z0 + 17
        for u, w, du, dw in ((-1, 0, dl - 12, 11.5), (skrz, 0, 11.5, min(sz - 3, 34))):           # nawa i transept
            q = P(u, w); self.S.pudlo("Elewacja", (*q, h - .5), (du, dw, hn - h + .5), CEGLA, kat); dluga = du > dw; os_ = t if dluga else n; self.dwuspadowy(q, os_, max(du, dw), min(du, dw), hn, 5.6, zielen, okap=.45, szczyt=CEGLA)
            for zn in (-1, 1):
                A = (P(u - zn * -du / 2, w - zn * dw / 2), P(u - zn * du / 2, w - zn * dw / 2)) if dluga else (P(u + zn * du / 2, w - zn * dw / 2), P(u + zn * du / 2, w + zn * dw / 2)); A = A if zn > 0 or not dluga else A
                a, e = A; m = ((a[0] + e[0]) / 2 - q[0], (a[1] + e[1]) / 2 - q[1])
                if (e[1] - a[1]) * m[0] - (e[0] - a[0]) * m[1] < 0: a, e = e, a
                self.okna_wysokie(a, e, h + 2.6, 4.6, 1.3, 3.6, kamien)
        x, y = P(skrz, 0); w8 = math.pi / 8
        self.obrot(x, y, [(6.6, hn - 1), (6.6, hn + 7.4)], CEGLA, "Elewacja", 8, kat + w8); self.obrot(x, y, [(7.1, hn + 7.3), (7.1, hn + 7.9), (6.5, hn + 8)], kamien, "Beton", 8, kat + w8)
        self.obrot(x, y, [(6.7 * math.cos(a), hn + 7.9 + 7.4 * math.sin(a)) for a in (0, .22, .45, .7, .95, 1.2, 1.38)], zielen, "Dach", 16, kat); self.obrot(x, y, [(1.5, hn + 14.9), (1.5, hn + 17.8), (1.8, hn + 17.8), (1.2, hn + 19), (.1, hn + 20.4)], (150, 176, 160), "Dach", 8, kat); self.krzyz(x, y, hn + 20.4, kat)
        for i in range(8):
            f = kat + math.tau * i / 8 + math.pi / 4; o = (math.cos(f), math.sin(f)); e = (x + o[0] * 6.12, y + o[1] * 6.12); pl, _, _, _ = self.sciana((e[0] + o[1] * 1.5, e[1] - o[0] * 1.5), (e[0] - o[1] * 1.5, e[1] + o[0] * 1.5)); self.luk(pl, 1.5, hn + 1.8, 1.4, 4.2, .06, (66, 80, 94))
            for j in range(6): a, e_ = [(6.75 * math.cos(q), hn + 7.95 + 7.45 * math.sin(q)) for q in (j * .23, (j + 1) * .23)]; self.S.rura("Dach", (x + o[0] * a[0], y + o[1] * a[0], a[1]), (x + o[0] * e_[0], y + o[1] * e_[0], e_[1]), .14, .14, (160, 190, 172), 3)
        zach = -dl / 2 + 4.2
        for zn in (-1, 1):                              # wieże
            x, y = P(zach, zn * 9.6); bok = 7.2
            for w, z1, z2 in ((bok + .7, -3, 9), (bok, 9, 22), (bok - .3, 22, 35)): self.bryla("Elewacja", (x, y, z0 + z1), (w, w, z2 - z1), CEGLA, kat); self.S.pudlo("Beton", (x, y, z0 + z2 - .35), (w + .6, w + .6, .6), kamien, kat)
            for i in range(4):
                f = kat + i * math.pi / 2; o = (math.cos(f), math.sin(f)); w = bok / 2; e = (x + o[0] * w, y + o[1] * w); pl, _, _, _ = self.sciana((e[0] + o[1] * 3, e[1] - o[0] * 3), (e[0] - o[1] * 3, e[1] + o[0] * 3))
                for u in (1.7, 4.3): self.luk(pl, u, z0 + 26, 1.3, 5.6, .05, (48, 46, 48)); self.luk(pl, u, z0 + 13, 1.0, 5, .05, (60, 64, 72))
            self.obrot(x, y, [(4.7, z0 + 35.2), (3.4, z0 + 38.4), (2.6, z0 + 39.4), (1.5, z0 + 46), (.1, z0 + 54)], (122, 92, 74), "Dach", 8, kat + w8); self.krzyz(x, y, z0 + 54, kat, 1.3)
        a, e = P(-dl / 2 - .2, 6), P(-dl / 2 - .2, -6); self.bryla("Elewacja", (*P(-dl / 2 + 1.3, 0), z0 - 3), (3, 12, 20), CEGLA, kat); pl, bl, l, _ = self.sciana(a, e)        # fasada między wieżami
        for i in range(5): self.S.pudlo("Elewacja", (*P(-dl / 2 + 1.3, 0), z0 + 17 + i * 1.25), (1.1, 12 - i * 2.4, 1.25), CEGLA, kat); self.S.pudlo("Beton", (*P(-dl / 2 + 1.3, 0), z0 + 18.15 + i * 1.25), (1.3, 12.2 - i * 2.4, .16), kamien, kat)
        k = self.klucz("Szyba", *a)
        for r_, kol, od in ((2.5, kamien, .05), (2.1, (62, 76, 96), .08)):
            o = (-t[0], -t[1]); q = ((a[0] + e[0]) / 2 + o[0] * od, (a[1] + e[1]) / 2 + o[1] * od); d = ((e[0] - a[0]) / l, (e[1] - a[1]) / l); self.S.wielokat("Szyba", [(q[0] + d[0] * r_ * math.cos(math.tau * i / 20), q[1] + d[1] * r_ * math.cos(math.tau * i / 20), z0 + 12 + r_ * math.sin(math.tau * i / 20)) for i in range(20)], kol, klucz=k)
        for i in range(6): f = math.tau * i / 12; q = ((a[0] + e[0]) / 2 - t[0] * .1, (a[1] + e[1]) / 2 - t[1] * .1); d = ((e[0] - a[0]) / l, (e[1] - a[1]) / l); self.S.rura("Beton", (q[0] - d[0] * 2.1 * math.cos(f), q[1] - d[1] * 2.1 * math.cos(f), z0 + 12 - 2.1 * math.sin(f)), (q[0] + d[0] * 2.1 * math.cos(f), q[1] + d[1] * 2.1 * math.cos(f), z0 + 12 + 2.1 * math.sin(f)), .07, .07, kamien, 4)
        self.luk(pl, l / 2, z0 - .2, 4.4, 6.6, .06, kamien, "Beton"); self.luk(pl, l / 2, z0 - .2, 3.2, 5.6, .1, (88, 54, 40), "Drzwi"); self.napisy.append(dict(t="Katedra Płocka", t2="", p=[(a[0] + e[0]) / 2 - t[0] * .4, (a[1] + e[1]) / 2 - t[1] * .4, z0 + 7.4], n=[-t[0], -t[1]], typ=1, s=6))

    def wieza(self, b, wys, kolor):
        c, t, dl, sz = osie(uporzadkuj(b["p"])); kat = math.atan2(t[1], t[0]); z0 = self.z_terenu(*c); self.bryla("Elewacja", (*c, z0 - 1.5), (dl, sz, wys + 1.5), kolor, kat)
        self.S.pudlo("Beton", (*c, z0 + wys - .4), (dl + .6, sz + .6, .5), (206, 196, 178), kat); self.obrot(*c, [(max(dl, sz) * .72, z0 + wys), (.1, z0 + wys * 1.38)], (150, 82, 62), "Dachowka", 4, kat + math.pi / 4); self.krzyz(*c, z0 + wys * 1.38, kat)
        for i in range(4):
            f = kat + i * math.pi / 2; o = (math.cos(f), math.sin(f)); w = (dl if i % 2 == 0 else sz) / 2; e = (c[0] + o[0] * w, c[1] + o[1] * w); pl, _, _, _ = self.sciana((e[0] + o[1] * 2.5, e[1] - o[0] * 2.5), (e[0] - o[1] * 2.5, e[1] + o[0] * 2.5))
            for z in range(3, int(wys) - 3, 6): self.luk(pl, 2.5, z0 + z, 1.1, 2.4, .05, (60, 68, 78))

    def amfiteatr(self, b):
        """Biała membrana na masztach, pod nią scena i łuki ławek."""
        p = uporzadkuj(b["p"]); c = srodek(p); rz = (c[0] - 4, c[1] - 60); u = (rz[0] - c[0], rz[1] - c[1]); l = math.hypot(*u); u = (u[0] / l, u[1] / l); q = (c[0] + u[0] * 15, c[1] + u[1] * 15); z = max(self.z_terenu(*c), self.z_terenu(*q)); n = len(p); k = self.klucz("Lakier", *c)
        brzeg = lambda e, i: max(z + 7.5 + (1.6 if i % 2 else 0), self.z_terenu(*e) + 3.4)
        for s in range(4):                              # cztery pierścienie dają łagodny, naprężony kształt
            f1, f2 = s / 4, (s + 1) / 4; g = lambda f, e, i: (e[0] + (q[0] - e[0]) * f, e[1] + (q[1] - e[1]) * f, brzeg(e, i) + (z + 21 - brzeg(e, i)) * f ** 1.9)
            for i in range(n):
                a, e = p[i], p[(i + 1) % n]; w = [g(f1, a, i), g(f1, e, i + 1), g(f2, e, i + 1), g(f2, a, i)]; w = w if f2 < 1 else w[:3]; self.S.wielokat("Elewacja", w, (246, 246, 246), klucz=k); self.S.wielokat("Elewacja", [(v[0], v[1], v[2] - .06) for v in w[::-1]], (214, 216, 220), klucz=k)
        for i in range(0, n, 3): e = p[i]; zt = self.z_terenu(*e); self.S.rura("Metal", (*e, zt - .3), (*e, brzeg(e, i)), .16, .12, (214, 216, 218), 7); self.K.pudlo("Kolizja", (*e, zt - .3), (.35, .35, 4), (0, 0, 0))
        zs = self.z_terenu(*q); kat = math.atan2(u[1], u[0]); self.S.rura("Metal", (*q, zs), (*q, z + 21.5), .3, .2, (214, 216, 218), 8); self.bryla("Drewno", (q[0] - u[0] * 2, q[1] - u[1] * 2, zs - .5), (9, 20, 1.4), (150, 112, 74), kat)
        for r in range(7):                              # ławki schodzą po skarpie w stronę sceny
            for j in range(-6, 7):
                f = math.pi + kat + j * .13; e = (q[0] + math.cos(f) * (15 + r * 2.6), q[1] + math.sin(f) * (15 + r * 2.6))
                if wewn(e, p): self.bryla("Drewno", (*e, self.z_terenu(*e) + .1), (.5, (15 + r * 2.6) * .115, .45), (196, 164, 116), f)

    # ---- Wisła i molo

    def wisla(self):
        """Tafla wody, molo z barierkami, kawiarnia na końcu, pomosty i łódki."""
        zw = self.D["miasto"]["woda"]
        r = random.Random(5); b = 50; odcien = {}        # lekko różne odcienie w rogach zamiast jednolitej plamy
        def kolor(x, y): return odcien.setdefault((x, y), self.ciemniej((96, 124, 138), r.uniform(.88, 1.1)))
        for x in range(-1500, 1500, b):
            for y in range(-2300, -900, b):
                if y > -1250 and x > -150: continue
                if x > -800 and x < 700 and y > -1690 and min(self.z_terenu(x + i, y + j) for i in (0, 25, b) for j in (0, 25, b)) > zw: continue      # pod lądem wody nie widać
                q = [(x, y), (x + b, y), (x + b, y + b), (x, y + b)]; self.S.wielokat("Farba", [(*e, zw) for e in q], [kolor(*e) for e in q], (0, 0, 1))
        for m in self.D["miasto"]["mola"]:
            if len(m["p"]) < 8:                         # pomost przystani: wąskie deski i łódki po bokach
                a, b = m["p"][0], m["p"][-1]; l = math.dist(a, b); t = ((b[0] - a[0]) / l, (b[1] - a[1]) / l); kat = math.atan2(t[1], t[0]); c = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2); self.bryla("Drewno", (*c, zw + .35), (l, 2, .22), (164, 132, 96), kat)
                for i in range(int(l // 6)):
                    for zn in (-1, 1):
                        if r.random() < .75: q = (a[0] + t[0] * (4 + i * 6) - t[1] * zn * 4.2, a[1] + t[1] * (4 + i * 6) + t[0] * zn * 4.2); self.lodka(*q, kat + math.pi / 2 * zn, zw, r)
                continue
            p = uporzadkuj(m["p"]); z = zw + 1.9; self.plasko(p, z, (214, 206, 196), "Plyty", True); n = len(p)
            for i in range(n):
                a, b = p[i], p[(i + 1) % n]; l = math.dist(a, b); self.S.wielokat("Beton", [(*a, zw - 3), (*b, zw - 3), (*b, z), (*a, z)], (150, 146, 140)); self.K.wielokat("Kolizja", [(*a, zw - 3), (*b, zw - 3), (*b, z), (*a, z)], (0, 0, 0))
                if self.z_terenu((a[0] + b[0]) / 2, (a[1] + b[1]) / 2) > zw - .1: continue      # przy brzegu wejście bez barierki
                c = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2); kat = math.atan2(b[1] - a[1], b[0] - a[0]); nn = (-(b[1] - a[1]) / l * .15, (b[0] - a[0]) / l * .15); self.K.pudlo("Kolizja", (c[0] + nn[0], c[1] + nn[1], z), (l, .1, 1.3), (0, 0, 0), kat)
                for zz in (.55, 1.1): self.S.rura("Metal", (a[0] + nn[0], a[1] + nn[1], z + zz), (b[0] + nn[0], b[1] + nn[1], z + zz), .03, .03, (226, 228, 230), 5)
                ile = max(1, int(l // 2))
                for j in range(ile): q = (a[0] + (b[0] - a[0]) * j / ile + nn[0], a[1] + (b[1] - a[1]) * j / ile + nn[1]); self.S.rura("Metal", (*q, z), (*q, z + 1.1), .03, .03, (226, 228, 230), 5)
            # Oś molo: środki przekrojów od lądu, czyli od wschodniego końca
            x1 = max(q[0] for q in p); os_ = []
            for x in (x1 - 14, x1 - 30):
                y = [a[1] + (b[1] - a[1]) * (x - a[0]) / (b[0] - a[0]) for a, b in zip(p, p[1:] + p[:1]) if (a[0] > x) != (b[0] > x)]; os_.append([round(x, 2), round((min(y) + max(y)) / 2, 2)])
            self.D["miasto"].update(molo=[round(v, 2) for v in (*srodek(p), z)], moloWejscie=os_[0], moloDalej=os_[1])

    def lodka(self, x, y, kat, zw, r):
        c, s = math.cos(kat), math.sin(kat); P = lambda u, w, h: (x + c * u - s * w, y + s * u + c * w, zw + h); kol = r.choice(((240, 242, 244), (226, 230, 236), (60, 90, 140), (170, 50, 46), (236, 226, 200))); d = [(-2.6, -.9), (1.2, -1), (3.1, 0), (1.2, 1), (-2.6, .9)]; k = self.klucz("Lakier", x, y)
        for i in range(5): a, b = d[i], d[(i + 1) % 5]; self.S.wielokat("Lakier", [P(a[0] * .9, a[1] * .7, -.2), P(b[0] * .9, b[1] * .7, -.2), P(*b, .7), P(*a, .7)], kol, klucz=k)
        self.S.wielokat("Drewno", [P(*q, .6) for q in d], (196, 160, 116), (0, 0, 1)); self.S.pudlo("Lakier", P(.5, 0, .6), (1.7, 1.2, .5), (238, 238, 236), kat); self.K.pudlo("Kolizja", P(0, 0, -.3), (5.2, 1.8, 1.1), (0, 0, 0), kat)
        if r.random() < .7: self.S.rura("Metal", P(.3, 0, .6), P(.3, 0, 8), .05, .03, (220, 222, 224), 5); self.S.rura("Lakier", P(.3, 0, 1.5), P(-2.4, 0, 1.6), .13, .1, r.choice(((60, 90, 150), (230, 230, 226), (150, 50, 50))), 6)

    def kawiarnia(self, b):
        """Okrągły, przeszklony pawilon na końcu molo."""
        x, y = srodek(b["p"]); z = self.D["miasto"]["woda"] + 1.9; r = max(math.dist((x, y), q) for q in b["p"]) * .62
        self.obrot(x, y, [(r, z), (r, z + .7)], (222, 218, 210), n=20); self.obrot(x, y, [(r - .05, z + .7), (r - .05, z + 3.1)], (112, 140, 152), "Szyba", 20); self.obrot(x, y, [(r + 1.3, z + 3.1), (r + 1.3, z + 3.5), (0, z + 4.2)], (236, 236, 234), "Beton", 20); self.obrot(x, y, [(0.001, z + 3.1), (r + 1.3, z + 3.1)][::-1], (200, 200, 198), "Beton", 20)
        for i in range(20): f = math.tau * i / 20; q = (x + math.cos(f) * r, y + math.sin(f) * r); self.S.pudlo("Metal", (*q, z), (.1, .1, 3.1), (240, 240, 240), f); self.K.pudlo("Kolizja", (*q, z), (.3, r * .33, 3.5), (0, 0, 0), f)
        self.napisy.append(dict(t="Molo Cafe", t2="", p=[x + r * .75, y + r * .75, z + 2.6], n=[.707, .707], typ=1, s=3.4))

    # ---- plac i drobiazgi

    def fontanna(self, x, y, r=4.2, figura=True):
        z = self.z_terenu(x, y) + self.PODN; kol = (206, 200, 188); self.obrot(x, y, [(r, z - .2), (r, z + .5), (r - .35, z + .5), (r - .35, z + .1)], kol, "Beton", 24); self.obrot(x, y, [(r - .35, z + .34), (0, z + .36)], (116, 160, 176), "Szyba", 24)
        for i in range(12): f = math.tau * i / 12; self.K.pudlo("Kolizja", (x + math.cos(f) * (r - .2), y + math.sin(f) * (r - .2), z), (.4, r * .54, .5), (0, 0, 0), f)
        self.obrot(x, y, [(.9, z), (.7, z + 1.2), (1.6, z + 1.6), (1.6, z + 1.75), (.5, z + 1.7), (.35, z + 2.1)], kol, "Beton", 12)
        if figura: self.posag(x, y, z + 2.1, .9, (110, 128, 116))
        for i in range(8): f = math.tau * i / 8; self.S.rura("Szyba", (x + math.cos(f) * 1.5, y + math.sin(f) * 1.5, z + 1.7), (x + math.cos(f) * 2.3, y + math.sin(f) * 2.3, z + .4), .03, .05, (200, 224, 234), 4)

    def posag(self, x, y, z, s, kol):
        """Postać z brązu złożona z brył obrotowych."""
        self.obrot(x, y, [(.42 * s, z), (.3 * s, z + .5 * s), (.24 * s, z + 1.0 * s), (.33 * s, z + 1.35 * s), (.28 * s, z + 1.5 * s), (.09 * s, z + 1.58 * s), (.13 * s, z + 1.68 * s), (.14 * s, z + 1.8 * s), (.01, z + 1.93 * s)], kol, "Metal", 9)
        for zn in (-1, 1): self.S.rura("Metal", (x + zn * .3 * s, y, z + 1.42 * s), (x + zn * .42 * s, y + .12 * s, z + .95 * s), .08 * s, .06 * s, kol, 5)

    def pomnik(self, b):
        x, y = srodek(b["p"]); z = self.z_terenu(x, y); kol = (150, 146, 142)
        for w, h1, h2 in ((4.4, -.3, .35), (3.2, .35, .7), (1.7, .7, 3.6)): self.bryla("Beton", (x, y, z + h1), (w, w, h2 - h1), kol, .35)
        self.posag(x, y, z + 3.6, 1.7, (92, 104, 92)); self.S.rura("Metal", (x + .7, y + .3, z + 3.6), (x + .7, y + .3, z + 7.4), .04, .03, (92, 104, 92), 5)

    def latarnia(self, x, y):
        """Czarna żeliwna latarnia z dwoma kloszami."""
        z = self.z_terenu(x, y) + self.PODN; k = self.klucz("Metal", x, y); cz = (34, 36, 38)
        self.obrot(x, y, [(.2, z - .1), (.2, z + .3), (.12, z + .5), (.1, z + .9), (.055, z + 1.1), (.045, z + 3.5)], cz, "Metal", 7); self.S.rura("Metal", (x - .5, y, z + 3.45), (x + .5, y, z + 3.45), .03, .03, cz, 5, k)
        for zn in (-1, 1): self.obrot(x + zn * .5, y, [(.07, z + 3.45), (.16, z + 3.8)], (255, 244, 214), "Lampa", 6); self.obrot(x + zn * .5, y, [(.2, z + 3.8), (.03, z + 4)], cz, "Metal", 6)
        self.K.pudlo("Kolizja", (x, y, z), (.26, .26, 3), (0, 0, 0))

    def rynek(self):
        """Pasy bruku, fontanna, latarnie, ławki, donice i ogródki kawiarniane na Starym Rynku."""
        p = max(self.D["miasto"]["place"], key=lambda q: abs(sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(q, q[1:])))); p = uporzadkuj(p); c, t, dl, sz = osie(p); n = (-t[1], t[0]); P = lambda u, w: (c[0] + t[0] * u + n[0] * w, c[1] + t[1] * u + n[1] * w)
        wolne = lambda q, m=1.2: wewn(q, p) and all(self.sasiad(q[0] + a, q[1] + b, 0) is None for a, b in ((0, 0), (m, 0), (-m, 0), (0, m), (0, -m))) and not self.niska(*q)
        def pas(a, b, kol):
            ile = max(1, int(math.dist(a, b) // 3))
            for i in range(ile):
                e, f = [(a[0] + (b[0] - a[0]) * j / ile, a[1] + (b[1] - a[1]) * j / ile) for j in (i, i + 1)]
                if wolne(e, .2) and wolne(f, .2): self.pasek("Farba", e, f, .32, kol, .012, self.PODN)
        for i in range(int(-dl / 2 // 6.5), int(dl / 2 // 6.5) + 1): pas(P(i * 6.5, -sz / 2), P(i * 6.5, sz / 2), (126, 122, 120))
        for i in range(int(-sz / 2 // 6.5), int(sz / 2 // 6.5) + 1): pas(P(-dl / 2, i * 6.5), P(dl / 2, i * 6.5), (150, 118, 112))
        zaj = [self.D["miasto"]["fontanna"]]; self.fontanna(*zaj[0])
        wolno = lambda q, m: wolne(q) and all(math.dist(q, e) > m for e in zaj) and math.dist(q, zaj[0]) > 8 and not any(math.dist(q, d[:2]) < 2.2 for d in self.D["drzewa"] if abs(d[0] - q[0]) < 3)
        for i in range(-3, 4):
            for w in (-.3, .3):
                q = P(i * 13, sz * w)
                if wolno(q, 5): zaj.append(q); self.latarnia(*q)
                q = P(i * 13 + 5, sz * w)
                if wolno(q, 3): zaj.append(q); self.lawka(*q, math.atan2(t[1], t[0]) + (math.pi if w > 0 else 0))
                q = P(i * 13 - 4, sz * w * .8)
                if wolno(q, 3): zaj.append(q); self.donica(*q)
        r = random.Random(3)
        for i in range(-6, 7):                          # parasole kawiarni wzdłuż pierzei
            for w in (-.42, .42):
                q = P(i * 5.5, sz * w)
                if wolno(q, 4.4) and r.random() < .8: zaj.append(q); self.parasol(*q, r)
        self.D["miasto"]["rynek"] = [round(v, 2) for v in P(-3, sz * .12)]

    def donica(self, x, y):
        z = self.z_terenu(x, y) + self.PODN; r = random.Random(int(x * 7 + y)); self.obrot(x, y, [(.55, z), (.75, z + .6), (.66, z + .6), (.6, z + .5)], (120, 116, 112), "Beton", 10); self.obrot(x, y, [(.66, z + .52), (.6, z + .74), (.01, z + .86)], (84, 124, 58), "Zywoplot", 10); self.K.pudlo("Kolizja", (x, y, z), (1.3, 1.3, .75), (0, 0, 0))
        for i in range(14): a, d = r.uniform(0, 6.3), r.uniform(.05, .6); self.S.pudlo("Lakier", (x + math.cos(a) * d, y + math.sin(a) * d, z + .76 + .1 * (1 - d)), (.11, .11, .1), r.choice(((214, 50, 60), (240, 120, 160), (250, 210, 70), (240, 240, 240))), a)

    def parasol(self, x, y, r):
        z = self.z_terenu(x, y) + self.PODN; kol = r.choice(((236, 228, 206), (150, 44, 40), (56, 96, 76), (230, 226, 218))); self.S.rura("Drewno", (x, y, z), (x, y, z + 2.9), .035, .03, (150, 112, 74), 5); self.obrot(x, y, [(1.75, z + 2.2), (1.7, z + 2.32), (.02, z + 2.95)], kol, "Elewacja", 8); self.obrot(x, y, [(.02, z + 2.9), (1.7, z + 2.27)], self.ciemniej(kol, .7), "Elewacja", 8)
        self.obrot(x, y, [(.42, z + .72), (.42, z + .76), (.01, z + .76)], (196, 190, 180), "Drewno", 10); self.K.pudlo("Kolizja", (x, y, z), (.8, .8, .76), (0, 0, 0))
        for i in range(3): a = r.uniform(0, .6) + math.tau * i / 3; q = (x + math.cos(a) * .95, y + math.sin(a) * .95); self.bryla("Drewno", (*q, z + .42), (.42, .42, .05), (116, 82, 54), a); self.S.pudlo("Drewno", (q[0] + math.cos(a) * .2, q[1] + math.sin(a) * .2, z), (.05, .42, .9), (116, 82, 54), a)

    def starty(self):
        """Miejsca startu: rynek twarzą do ratusza i wejście na molo. Kąt liczony już w układzie Unity."""
        kat = lambda a, b: math.degrees(math.atan2(a[0] - b[0], a[1] - b[1])); r = self.D["miasto"]["rynek"]; m = self.D["miasto"]
        return [("Stary Rynek", *r, self.z_terenu(*r) + .3, kat(r, RATUSZ_XY)), ("Molo nad Wisłą", *m["moloWejscie"], m["molo"][2] + .3, kat(m["moloWejscie"], m["moloDalej"]))]

    def zbuduj(self):
        osobne = {RATUSZ: self.ratusz, FARA: self.fara, DZWONNICA: self.dzwonnica, KATEDRA: self.katedra, AMFITEATR: self.amfiteatr, KAWIARNIA: self.kawiarnia, KRZYWOUSTY: self.pomnik}; ile = 0
        for b in self.D["budynki"]:
            if not b.get("miasto"): continue
            if b["id"] in WIEZE: self.wieza(b, *WIEZE[b["id"]])
            else: osobne.get(b["id"], self.kamienica)(b); ile += 1
        self.wisla(); self.rynek(); print("MIASTO budynki", ile)
