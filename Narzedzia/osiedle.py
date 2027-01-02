"""Krok 2: buduje Osiedle Tysiąclecia z dane/opis.json i zapisuje siatki dla Unity.

Uruchomienie:
    blender --background --python osiedle.py
Wynik: ../Assets/Modele/osiedle.bytes (siatki), ../Assets/Modele/osiedle.json (reszta), dane/osiedle.blend (podgląd).
Położenie w Unity = (-x, z, -y).
"""
import json
import math
import random
import struct
import sys
from collections import defaultdict
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector as V
from mathutils.geometry import delaunay_2d_cdt, tessellate_polygon

FOLDER = Path(__file__).resolve().parent
sys.path.insert(0, str(FOLDER))
import auta
import cmentarz
import miasto
import ogrodek
import skatepark

CEL = FOLDER.parent / "Assets" / "Modele"
D = json.loads((FOLDER / "dane" / "opis.json").read_text(encoding="utf-8"))
miasto.dolacz(D)
los = random.Random(12)
PODN = 0.08                                             # wysokość krawężnika
KAFEL, OCZKO = 60, 10
KAWALEK = 150                                           # bok kawałka siatki do odrzucania poza kadrem

T = D["teren"]
TZ = np.array(T["z"]).reshape(T["ny"], T["nx"])


def z_terenu(x, y):
    u = min(max((x - T["x0"]) / T["krok"], 0), T["nx"] - 1.001)
    v = min(max((y - T["y0"]) / T["krok"], 0), T["ny"] - 1.001)
    i, j = int(u), int(v); u -= i; v -= j
    return float(TZ[j, i] * (1 - u) * (1 - v) + TZ[j, i + 1] * u * (1 - v) + TZ[j + 1, i] * (1 - u) * v + TZ[j + 1, i + 1] * u * v)


# ------------------------------------------------------------------ siatki

class Siatki:
    """Trójkąty i czworokąty z kolorem, dzielone według materiału i kawałka mapy."""

    def __init__(self):
        self.d = defaultdict(lambda: [[], [], [], [], []])     # wierzchołki, normalne, uv, kolory, indeksy

    def wielokat(self, mat, p, kolor, normalna=None, klucz=None, uv=None):
        a, b, c = p[0], p[1], p[2]
        if normalna is None:
            u = (b[0] - a[0], b[1] - a[1], b[2] - a[2]); w = (c[0] - a[0], c[1] - a[1], c[2] - a[2])
            normalna = (u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0])
            l = math.sqrt(sum(q * q for q in normalna))
            if l < 1e-9: return
            normalna = (normalna[0] / l, normalna[1] / l, normalna[2] / l)
        k = klucz or (mat, int(a[0] // KAWALEK), int(a[1] // KAWALEK)); wiele = normalna if isinstance(normalna, list) else None    # osobna normalna dla każdego rogu
        if wiele: normalna = wiele[0]
        w_, n_, u_, k_, i_ = self.d[k]
        o = len(w_); os_ = max(range(3), key=lambda q: abs(normalna[q]))
        for j, q in enumerate(p):                       # lista kolorów: osobny dla każdego rogu, czyli płynne przejście
            w_.append(q); n_.append(wiele[j] if wiele else normalna); k_.append(kolor[j] if isinstance(kolor, list) else kolor)
            u_.append(uv[j] if uv else (q[1], q[2]) if os_ == 0 else (q[0], q[2]) if os_ == 1 else (q[0], q[1]))
        for j in range(1, len(p) - 1): i_ += (o, o + j, o + j + 1)

    def pudlo(self, mat, sr, wym, kolor, kat=0.0, bez_dna=True, klucz=None):
        """Prostopadłościan: środek podstawy, wymiary, obrót wokół Z."""
        c, s = math.cos(kat), math.sin(kat); x, y, h = wym[0] / 2, wym[1] / 2, wym[2]
        r = [(sr[0] + a * c - b * s, sr[1] + a * s + b * c) for a, b in ((-x, -y), (x, -y), (x, y), (-x, y))]
        d = [(*q, sr[2]) for q in r]; g = [(*q, sr[2] + h) for q in r]
        k = klucz or (mat, int(sr[0] // KAWALEK), int(sr[1] // KAWALEK))
        for i in range(4): self.wielokat(mat, [d[i], d[(i + 1) % 4], g[(i + 1) % 4], g[i]], kolor, klucz=k)
        self.wielokat(mat, g, kolor, klucz=k)
        if not bez_dna: self.wielokat(mat, d[::-1], kolor, klucz=k)

    def rura(self, mat, a, b, r1, r2, kolor, n=6, klucz=None):
        a, b = V(a), V(b); o = (b - a).normalized(); p = o.orthogonal().normalized(); q = o.cross(p)
        k = klucz or (mat, int(a.x // KAWALEK), int(a.y // KAWALEK))
        kr = [(p * math.cos(math.tau * i / n) + q * math.sin(math.tau * i / n)) for i in range(n)]
        for i in range(n):
            u, w = kr[i], kr[(i + 1) % n]
            self.wielokat(mat, [tuple(a + u * r1), tuple(a + w * r1), tuple(b + w * r2), tuple(b + u * r2)], kolor, klucz=k)


S = Siatki()                                            # widoczne
K = Siatki()                                            # tylko kolizje


def bryla(mat, sr, wym, kolor, kat=0.0, kolizja=True, **o):
    S.pudlo(mat, sr, wym, kolor, kat, **o)
    if kolizja: K.pudlo("Kolizja", sr, wym, (0, 0, 0), kat)


def ciemniej(k, f): return tuple(min(255, max(0, int(c * f))) for c in k)


# ------------------------------------------------------------------ grunt

WAGA = {"dziura": 200, "rdzen": 100, "woda": 95, "aleja": 90, "rower": 88, "chodnik": 86, "zwir": 84, "rabata": 82, "plac": 81, "boisko": 81.5, "bieznia": 79,
        "trawa": 78, "kostka_j": 60, "asfalt": 58, "parking": 56, "plaza": 24, "wyspa": 23, "luka": 21, "kostka": 20, "tlo": 0, "rynek": 87}
NISKIE = {"rdzen", "asfalt", "kostka_j", "parking"}
WYGLAD = {"rdzen": ("Asfalt", (138, 138, 142)), "asfalt": ("Asfalt", (138, 138, 142)), "parking": ("Asfalt", (158, 156, 154)), "kostka_j": ("Kostka", (170, 160, 156)),
          "aleja": ("Plyty", (214, 208, 200)), "rower": ("Asfalt", (178, 112, 100)), "chodnik": ("Kostka", (196, 176, 168)), "kostka": ("Kostka", (184, 170, 164)),
          "zwir": ("Ziemia", (196, 184, 160)), "rabata": ("Ziemia", (150, 120, 90)), "trawa": ("Trawa", (255, 255, 255)), "tlo": ("Trawa", (255, 255, 255)), "woda": ("Szyba", (120, 170, 190)),
          "luka": ("Trawa", (255, 255, 255)), "wyspa": ("Kostka", (184, 170, 164)), "rynek": ("Plyty", (206, 202, 194)), "plaza": ("Ziemia", (240, 222, 176))}

ogrodek.przygotuj(D, WAGA, WYGLAD); cmentarz.przygotuj(D, WAGA, WYGLAD)

KADR = [V(p) for p in D["kadr"]]
SX0, SY0, SX1, SY1 = D["strefa"]


def wewn(p, w):
    t = False
    for i in range(len(w)):
        a, b = w[i], w[i - 1]
        if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1]) + a[0]: t = not t
    return t


def w_kadrze(p): return wewn(p, KADR) or cmentarz.w_zachodzie(p) or miasto.w_miescie(p, D)


def w_strefie(x, y, m=0): return SX0 - m < x < SX1 + m and SY0 - m < y < SY1 + m


MASKA_X0, MASKA_Y0, MASKA_N = -800, -1500, 4100            # maska trawnika, 0,5 m na piksel
maska = np.zeros((MASKA_N, MASKA_N), bool)
klasa_siatki = {}


def zbuduj_grunt():
    # Triangulacja wymaga kierunku przeciwnego do wskazówek zegara
    for q in D["sciany"]:
        p = q[1]
        if sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(p, p[1:] + p[:1])) < 0: q[1] = p[::-1]
    kosze = defaultdict(list)
    for nr, (k, p) in enumerate(D["sciany"]):
        xs, ys = [q[0] for q in p], [q[1] for q in p]
        for i in range(int(min(xs) // KAFEL), int(max(xs) // KAFEL) + 1):
            for j in range(int(min(ys) // KAFEL), int(max(ys) // KAFEL) + 1): kosze[i, j].append(nr)
    ile = 0
    for i in range(-14, 12):
        for j in range(-27, 9):
            x0, y0 = i * KAFEL, j * KAFEL; sr = (x0 + KAFEL / 2, y0 + KAFEL / 2)
            szczeg = w_kadrze(sr) or any(w_kadrze((x0 + a, y0 + b)) for a in (0, KAFEL) for b in (0, KAFEL))
            w, f, kl = [], [], []; n = KAFEL // OCZKO
            for b in range(n + 1):
                for a in range(n + 1): w.append(V((x0 + a * OCZKO, y0 + b * OCZKO)))
            for b in range(n):
                for a in range(n):
                    o = b * (n + 1) + a; f.append([o, o + 1, o + n + 2, o + n + 1]); kl.append("tlo")
            if szczeg:
                for nr in kosze[i, j]:
                    k, p = D["sciany"][nr]
                    if w_strefie(*p[0], -4): continue
                    f.append(list(range(len(w), len(w) + len(p)))); kl.append(k); w += [V(q) for q in p]
            for r in skatepark.PLYTY:                   # pod nowymi płytami skateparku nie ma trawy, bo bowl jest wkopany w ziemię
                p = [(D["przes"][0] + r[a], D["przes"][1] + r[b]) for a, b in ((0, 1), (2, 1), (2, 3), (0, 3))]
                if p[0][0] < x0 + KAFEL and p[1][0] > x0 and p[0][1] < y0 + KAFEL and p[2][1] > y0: f.append(list(range(len(w), len(w) + 4))); kl.append("dziura"); w += [V(q) for q in p]
            if len(f) > n * n:
                ww, _, ff, _, _, zf = delaunay_2d_cdt(w, [], f, 0, 1e-4, True)
            else:
                ww, ff, zf = w, [q for a in f for q in ((a[0], a[1], a[2]), (a[0], a[2], a[3]))], [[a // 2] for a in range(2 * len(f))]
            zz = [z_terenu(p.x, p.y) for p in ww]; kraw = {}
            for t, z in zip(ff, zf):
                c = (sum(ww[q].x for q in t) / len(t), sum(ww[q].y for q in t) / len(t))
                if not (x0 < c[0] < x0 + KAFEL and y0 < c[1] < y0 + KAFEL) or not z: continue
                k = "tlo"
                for q in sorted(z, key=lambda q: -WAGA[kl[q] if kl[q] in WAGA else kl[q].split("_")[0]]):
                    if kl[q] == "tlo" or wewn(c, [w[e] for e in f[q]]): k = kl[q]; break
                if k == "dziura": continue
                mat, kolor = WYGLAD.get(k) or ("Tartan", tuple(min(255, int(v * 1.1)) for v in D["barwy"][k]))
                nis = k in NISKIE; dz = 0 if nis else PODN
                p3 = [(ww[q].x, ww[q].y, zz[q] + dz) for q in t]
                S.wielokat(mat, p3, kolor, (0, 0, 1)); K.wielokat("Kolizja", p3, (0, 0, 0), (0, 0, 1)); ile += 1
                if mat == "Trawa" and min(q[2] for q in p3) > D["miasto"]["woda"] + .3: zamaluj([p[:2] for p in p3])
                for a, b in zip(t, t[1:] + t[:1]):
                    if (b, a) in kraw:
                        m2 = kraw.pop((b, a))
                        if m2 != nis: kraweznik(ww[a], ww[b], zz[a], zz[b], not nis)
                    else: kraw[a, b] = nis
    print("GRUNT trójkąty", ile)


def kraweznik(a, b, za, zb, lewy_wysoki):
    """Ścianka i betonowy obrzeżnik po stronie wyższej nawierzchni."""
    if not lewy_wysoki: a, b, za, zb = b, a, zb, za
    d = b - a; l = d.length
    if l < 0.02: return
    n = V((-d.y, d.x)) / l * 0.13; h = PODN + 0.012; kol = (190, 188, 182)
    a3, b3 = (a.x, a.y, za + h), (b.x, b.y, zb + h)
    S.wielokat("Beton", [b3, a3, (a.x, a.y, za - .02), (b.x, b.y, zb - .02)], kol)
    S.wielokat("Beton", [a3, b3, (b.x + n.x, b.y + n.y, zb + h), (a.x + n.x, a.y + n.y, za + h)], kol, (0, 0, 1))
    K.wielokat("Kolizja", [b3, a3, (a.x - n.x * .8, a.y - n.y * .8, za - .005), (b.x - n.x * .8, b.y - n.y * .8, zb - .005)][::-1], (0, 0, 0))


def zamaluj(p):
    q = [((a - MASKA_X0) * 2, (b - MASKA_Y0) * 2) for a, b in p]
    x0, x1 = max(0, int(min(a for a, _ in q))), min(MASKA_N - 1, int(max(a for a, _ in q)) + 1)
    y0, y1 = max(0, int(min(b for _, b in q))), min(MASKA_N - 1, int(max(b for _, b in q)) + 1)
    if x1 <= x0 or y1 <= y0: return
    X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5); m = np.ones(X.shape, bool)
    for (a, b), (c, d) in zip(q, q[1:] + q[:1]): m &= (c - a) * (Y - b) - (d - b) * (X - a) >= -.05 * math.hypot(c - a, d - b)
    maska[y0:y1, x0:x1] |= m


def pasek(mat, a, b, szer, kolor, dz=0.018, wys=0.0):
    """Malowany pas na jezdni, dopasowany do terenu."""
    a, b = V(a[:2]), V(b[:2]); d = b - a; l = d.length
    if l < .05: return
    n = V((d.y, -d.x)) / l * szer / 2; ile = max(1, int(l // 6))
    for i in range(ile):
        p, q = a.lerp(b, i / ile), a.lerp(b, (i + 1) / ile)
        S.wielokat(mat, [(*r, z_terenu(*r) + dz + wys) for r in (p + n, q + n, q - n, p - n)], kolor, (0, 0, 1))


def lamana(p, krok, od=0.0):
    """Punkty co krok wzdłuż łamanej: (punkt, kierunek)."""
    s = od
    for a, b in zip(p, p[1:]):
        a, b = V(a), V(b); l = (b - a).length
        if l < 1e-6: continue
        while s < l: yield a.lerp(b, s / l), (b - a) / l; s += krok
        s -= l


def zbuduj_oznakowanie():
    biel = (235, 235, 230)
    for l in D["linie"]:
        if l["rodzaj"] not in ("tertiary", "secondary", "construction"): continue
        pasy = l["pasy"] or (1 if l["jedno"] else 2)
        for i in range(1, pasy):
            o = (i - pasy / 2) * 3.3; srodek = not l["jedno"] and i * 2 == pasy
            for q, t in lamana(l["p"], 6 if srodek else 9):
                if w_strefie(*q): continue
                c = q + V((t.y, -t.x)) * o; pasek("Farba", c, c + t * (4 if srodek else 3), .13, biel)
    for l in D["przejscia"]:
        for q, t in lamana(l["p"], 1.0, .3):
            pasek("Farba", q, q + t * .5, l["s"], (190, 60, 45) if l["rower"] else biel, .022)


# ------------------------------------------------------------------ budynki

# Elewacje odczytane ze zdjęcia: (tło, pas, balkony)
ELEW = {
    "Dąbrówki 1": ((150, 214, 205), (60, 160, 165), (70, 165, 170)), "Bielska 51/3": ((196, 210, 230), (112, 146, 196), (128, 160, 206)),
    "Dąbrówki 4": ((206, 226, 208), (120, 180, 150), (150, 200, 172)), "Mieszka I 2": ((190, 212, 236), (92, 146, 204), (110, 160, 214)),
    "Mieszka I 1": ((236, 238, 240), (150, 178, 200), (176, 200, 216)), "Władysława Hermana 6": ((226, 236, 224), (160, 200, 176), (178, 212, 190)),
    "Władysława Hermana 1": ((238, 220, 200), (196, 120, 100), (182, 112, 98)), "Władysława Hermana 3": ((238, 220, 200), (200, 128, 100), (190, 120, 98)),
    "Ignacego Łukasiewicza 12": ((246, 236, 206), (226, 178, 74), (230, 186, 90)), "Piasta Kołodzieja 2": ((242, 232, 200), (214, 184, 110), (210, 178, 104)),
    "Ignacego Łukasiewicza 20": ((240, 216, 200), (170, 106, 84), (166, 104, 84)), "Władysława Hermana 2": ((236, 236, 214), (176, 190, 150), (186, 198, 160)),
    "Ignacego Łukasiewicza 18": ((248, 234, 190), (232, 188, 84), (232, 194, 100)), "Tysiąclecia 9": ((244, 238, 220), (226, 206, 160), (214, 196, 160)),
    "Tysiąclecia 9/1": ((242, 206, 168), (222, 142, 92), (206, 136, 96)), "Tysiąclecia 7": ((206, 216, 208), (120, 160, 160), (110, 146, 160)),
    "Tysiąclecia 7/1": ((214, 212, 196), (150, 170, 160), (150, 112, 92)), "Aleja Floriana Kobylińskiego 14": ((232, 226, 210), (170, 160, 140), (170, 160, 140)),
}
for nr_ in ("Piasta Kołodzieja 1", "Piasta Kołodzieja 3", "Piasta Kołodzieja 5", "Bielska 51", "Aleja Floriana Kobylińskiego 8"):
    ELEW[nr_] = ((206, 214, 208), (128, 160, 156), (112, 140, 160))
PALETA = [((240, 226, 200), (214, 150, 96), (214, 160, 110)), ((232, 234, 224), (150, 184, 160), (160, 190, 170)), ((244, 236, 204), (228, 190, 96), (226, 194, 110)),
          ((226, 232, 240), (120, 156, 196), (136, 168, 204)), ((238, 216, 204), (190, 116, 98), (190, 124, 104))]
RAMA, SZKLO = (244, 244, 242), (96, 120, 138)
napisy, wejscia = [], []
KLATKI = []                                             # wejścia do bloków: punkt przy drzwiach, kierunek na zewnątrz, piętra, dach


def sciana(a, b):
    """Zwraca funkcję kładącą prostokąt na ścianie: (materiał, środek wzdłuż, środek w pionie, szerokość, wysokość, odstęp)."""
    a, b = V(a), V(b); d = b - a; l = d.length; t = d / l; n = V((t.y, -t.x)); kl = (int(a.x // KAWALEK), int(a.y // KAWALEK)); no = (n.x, n.y, 0)
    def plyta(mat, s, z, sz, wy, od, kolor):
        p, q = a + t * (s - sz / 2) + n * od, a + t * (s + sz / 2) + n * od
        S.wielokat(mat, [(p.x, p.y, z - wy / 2), (q.x, q.y, z - wy / 2), (q.x, q.y, z + wy / 2), (p.x, p.y, z + wy / 2)], kolor, no, (mat, *kl))
    def blok(mat, s, z, sz, wy, gl, kolor, od=0.0):
        c = a + t * s + n * (od + gl / 2); S.pudlo(mat, (c.x, c.y, z), (sz, gl, wy), kolor, math.atan2(t.y, t.x), False, (mat, *kl))
    return plyta, blok, l, n


def przeszkoda(a, b, s, dol, gora, sz, gl, od=0.0):
    """Niewidoczna bryła kolizji przy ścianie a-b: środek wzdłuż, dół, góra, szerokość, głębokość, odstęp od ściany."""
    a, b = V(a), V(b); t = (b - a).normalized(); c = a + t * s + V((t.y, -t.x)) * (od + gl / 2)
    K.pudlo("Kolizja", (c.x, c.y, dol), (sz, gl, gora - dol), (0, 0, 0), math.atan2(t.y, t.x))


BALKONY = []                                            # parter: punkt przy ścianie i kierunek na zewnątrz, do testu „balkony”


def kolizja_balkonu(a, b, s, z, sz, pietro, ziemia):
    """Balkon nie przepuszcza gracza. Na niższych piętrach jest wnęką z barierką, wyżej wystarcza pełna bryła.

    Pod balkonem parteru jest za nisko, żeby przejść, więc przeszkoda sięga ziemi."""
    if pietro == 0: u = (V(b) - V(a)).normalized(); q = V(a) + u * s; BALKONY.append((-q.x, z - .9, -q.y, -u.y, u.x))
    dol, gora = ziemia if pietro == 0 else z - 1.45, z - .37
    if pietro > 2: przeszkoda(a, b, s, dol, gora, sz, 1.15); return
    przeszkoda(a, b, s, dol, z - 1.32, sz, 1.15); przeszkoda(a, b, s, z - 1.32, gora, sz, .06, 1.08)
    for zn in (-1, 1): przeszkoda(a, b, s + zn * (sz / 2 - .03), z - 1.32, gora, .06, 1.1)


def okno(pl, s, z, sz, wy, r, bl=None):
    """Rama, szyba z cieniem u góry, czasem firanka; przy bliskich budynkach (bl) także parapet."""
    pl("Elewacja", s, z, sz, wy, .02, RAMA)
    kol = ciemniej(SZKLO, r.uniform(.75, 1.25)) if r.random() > .06 else (210, 190, 140)
    if sz > 1.2:
        for zn in (-1, 1): pl("Szyba", s + zn * sz / 4, z, sz / 2 - .13, wy - .16, .035, wneka(kol))
    else: pl("Szyba", s, z, sz - .16, wy - .16, .035, wneka(kol))
    if not bl: return
    bl("Beton", s, z - wy / 2 - .05, sz + .12, .05, .15, (206, 204, 198))
    # Firanki i zasłony za szybą: jasny pas z boków albo na całe okno
    los_ = r.random(); w = sz - .2; dol_, h_ = z - wy / 2 + .1, wy - .2
    if los_ < .30: pasy = [(s, w)]
    elif los_ < .72: g = r.uniform(.16, .30); pasy = [(s - w * (1 - g) / 2, w * g), (s + w * (1 - g) / 2, w * g)]
    else: return
    jasna = r.choice(((206, 208, 204), (196, 200, 204), (214, 204, 184), (176, 190, 200), (198, 176, 160))) if los_ < .55 else (188, 194, 198)
    for sr, sze in pasy:
        ile = max(2, round(sze / .27))                   # fałdy: na zmianę jaśniejszy i ciemniejszy pasek
        for q in range(ile):
            f = .80 if q % 2 else .71; c = ciemniej(jasna, f)
            if sz > 1.2 and abs(sr - sze / 2 + (q + .5) * sze / ile - s) < .10: continue
            pl("Szyba", sr - sze / 2 + (q + .5) * sze / ile, dol_ + h_ / 2, sze / ile, h_, .04, wneka(c, .55))


def wneka(kol, gora=.45):
    """Szyba jest cofnięta w ścianie, więc górny brzeg leży w cieniu."""
    return [ciemniej(kol, 1.12), ciemniej(kol, 1.12), ciemniej(kol, gora), ciemniej(kol, gora)]


def ozdob_balkon(bl, a, c, s, z, od, r):
    """Ślady mieszkańców: skrzynki z kwiatami, pranie na sznurku, antena satelitarna albo rower."""
    co = r.random(); t = (V(c) - V(a)).normalized(); n = V((t.y, -t.x)); kl = (int(a.x // KAWALEK), int(a.y // KAWALEK)); P = lambda u, w, h: (*(a + t * (s + u) + n * w), z + h)
    if co < .24:
        for u in ((-.5, .5) if co < .12 else (0,)):
            bl("Drewno", s + u * od * .45, z - .5, .8, .16, .17, (140, 82, 56), 1.15); bl("Zywoplot", s + u * od * .45, z - .36, .82, .16, .2, (86, 130, 60), 1.14); kol = r.choice(((214, 50, 60), (240, 120, 160), (250, 210, 70), (238, 238, 240), (170, 90, 200)))
            for i in range(7): bl("Lakier", s + u * od * .45 + r.uniform(-.38, .38), z - .30 + r.uniform(0, .12), .075, .07, .07, ciemniej(kol, r.uniform(.8, 1.1)), 1.13 + r.uniform(0, .16))
    elif co < .32:
        S.rura("Metal", P(-od * .42, .85, .75), P(od * .42, .85, .75), .006, .006, (220, 220, 220), 3, ("Metal", *kl))
        for i in range(4): bl("Elewacja", s - od * .3 + i * od * .2, z + .75 - (q := r.uniform(.4, .7)), .42, q, .015, r.choice(((226, 228, 232), (80, 120, 190), (200, 70, 70), (240, 200, 90), (90, 150, 110))), .84)
    elif co < .44:
        q, e = V(P(od * .36, 1.22, -.05)), V(P(od * .36 + .05, 1.28, .0)); S.rura("Metal", tuple(q), tuple(e), .33, .36, (198, 200, 204), 14, ("Metal", *kl)); S.wielokat("Metal", [tuple(e + V((t.x, t.y, 0)) * .35 * math.cos(math.tau * i / 14) + V((0, 0, .35 * math.sin(math.tau * i / 14)))) for i in range(14)], (214, 216, 220), (n.x, n.y, 0), ("Metal", *kl)); S.rura("Metal", tuple(q), P(od * .36, 1.62, .08), .012, .012, (90, 92, 96), 4, ("Metal", *kl))


def wejscie_klatki(pl, bl, s, z0, r):
    """Drzwi klatki: aluminiowa rama, dwa skrzydła z szybami i klamką, domofon, lampa i tablica ogłoszeń."""
    alu, ciemny = (150, 154, 158), (62, 66, 72); z = z0 + .12
    pl("Elewacja", s, z + 1.14, 1.86, 2.30, .03, alu)
    for zn, w in ((-1, .62), (1, 1.02)):
        x = s + (-.60 if zn < 0 else .30); pl("Elewacja", x, z + 1.08, w, 2.10, .045, ciemny); pl("Szyba", x, z + 1.45, w - .20, 1.10, .055, wneka(ciemniej(SZKLO, 1.1))); pl("Szyba", x, z + .46, w - .20, .52, .055, ciemniej(SZKLO, .8))
    bl("Metal", s - .12, z + .92, .04, .34, .05, (206, 208, 212), .05)
    bl("Metal", s + 1.16, z + 1.18, .20, .36, .05, (176, 180, 184), .02); pl("Elewacja", s + 1.16, z + 1.46, .13, .09, .075, (40, 70, 60))
    for i in range(3):
        for j in range(3): pl("Elewacja", s + 1.115 + j * .045, z + 1.24 + i * .045, .03, .03, .075, (60, 62, 66))
    bl("Lampa", s, z0 + 2.38, .34, .10, .14, (255, 236, 190), .05)
    bl("Metal", s - 1.24, z + 1.05, .48, .62, .05, (120, 124, 130), .02); pl("Szyba", s - 1.24, z + 1.36, .42, .56, .075, (70, 78, 82))
    for i in range(4): pl("Elewacja", s - 1.34 + (i % 2) * .19, z + 1.23 + (i // 2) * .26, .15, .21, .08, r.choice(((236, 236, 230), (244, 226, 150), (190, 214, 236), (240, 190, 180))))


def zabuduj_balkon(bl, s, z, od):
    """Balkon zabudowany szybami przez mieszkańców."""
    bl("Szyba", s, z - .33, od * .9, 1.28, .03, ciemniej(SZKLO, 1.5), 1.09)
    for i in range(5): bl("Elewacja", s + od * .9 * (i / 4 - .5), z - .33, .05, 1.28, .05, (226, 228, 230), 1.09)
    for zz in (z - .35, z + .93): bl("Elewacja", s, zz, od * .92, .05, .06, (226, 228, 230), 1.085)
    for zn in (-1, 1): bl("Szyba", s + zn * od * .45, z - .33, .03, 1.28, 1.05, ciemniej(SZKLO, 1.5), .03)
    bl("Metal", s, z + .97, od * .94, .05, 1.18, (150, 152, 156), .02)


def ozdob_okno(pl, bl, s, z, k, z0, r):
    """Drobiazgi przy oknach: klimatyzator, roleta, kwiaty na parapecie, kratka i okienko piwnicy."""
    co = r.random()
    if co < .05: bl("Metal", s + 1.1, z - 1.0, .62, .46, .28, (222, 224, 224), .04); bl("Metal", s + 1.04, z - .95, .36, .36, .02, (70, 74, 78), .32)
    elif co < .16: h_ = r.uniform(.4, 1.0); pl("Elewacja", s, z + .63 - h_ / 2, 1.58, h_, .05, r.choice(((206, 204, 196), (176, 180, 184), (150, 128, 104))))
    elif co < .24:
        for i in range(3): bl("Drewno", s - .5 + i * .5, z - .71, .17, .14, .13, (150, 84, 56), .03); bl("Zywoplot", s - .5 + i * .5, z - .58, .24, .20, .15, (84, 130, 62), .02)
    if k == 0:
        pl("Elewacja", s, z0 + .42, .74, .36, .02, (120, 120, 118)); pl("Szyba", s, z0 + .42, .62, .25, .03, ciemniej(SZKLO, .6))
        for i in range(4): pl("Elewacja", s - .23 + i * .155, z0 + .42, .018, .26, .04, (70, 72, 74))


def barierka_dachu(p, h, kl):
    """Balustrada dookoła płaskiego dachu, na który można wyjść z klatki. Kolizja jest wyższa, żeby nikt nie spadł."""
    k = ("Metal", *kl); wn = []; n = len(p)
    for i in range(n):                                  # obrys odsunięty od krawędzi do środka
        a, b, c = p[i - 1], p[i], p[(i + 1) % n]; u, v = (b - a).normalized(), (c - b).normalized(); m = V((-u.y, u.x)) + V((-v.y, v.x)); d = max(.25, 1 + u.dot(v)); wn.append(b + m * (.28 / d))
    for i in range(n):
        a, b = wn[i], wn[(i + 1) % n]; l = (b - a).length
        if l < .05: continue
        for z in (.55, 1.05): S.rura("Metal", (a.x, a.y, h + z), (b.x, b.y, h + z), .022, .022, (176, 180, 184), 4, k)
        for j in range(max(1, round(l / 2.6))): q = a + (b - a) * j / max(1, round(l / 2.6)); S.rura("Metal", (q.x, q.y, h), (q.x, q.y, h + 1.07), .02, .02, (150, 154, 158), 4, k)
        K.wielokat("Kolizja", [(b.x, b.y, h - .1), (a.x, a.y, h - .1), (a.x, a.y, h + 1.9), (b.x, b.y, h + 1.9)], (0, 0, 0))


def zbuduj_budynek(b):
    if b.get("miasto"): return                          # kamienice stawia miasto.py
    p = [V(q) for q in b["p"]]
    if sum(a.x * c.y - c.x * a.y for a, c in zip(p, p[1:] + p[:1])) < 0: p = p[::-1]
    p = [q for i, q in enumerate(p) if (q - p[i - 1]).length > .15]
    if len(p) < 3: return
    r = random.Random(b["id"]); pi, blok, blisko = b["pietra"], b["typ"] == "blok", b["blisko"]
    adres = f'{b["ulica"]} {b["nr"]}'; zt = [z_terenu(q.x, q.y) for q in p]; dol, z0 = min(zt) - .6, sum(zt) / len(zt) + PODN
    pole = abs(sum(a.x * c.y - c.x * a.y for a, c in zip(p, p[1:] + p[:1]))) / 2
    pw = 2.8 if blok else 3.4 if pole > 200 else 2.7
    podm = 1.0 if blok and not b["spadzisty"] else .4
    h = z0 + podm + pi * pw + (.5 if pole > 100 else 0)
    if b["nazwa"] == "Galeria Mosty": h = z0 + 13
    tlo, pas, balk = ELEW.get(adres) or (PALETA[b["id"] % 5] if blok else ((214, 210, 202), (150, 150, 150), (150, 150, 150)))
    if b["typ"] in ("garages", "garage", "service"): tlo = (176, 172, 164)
    if b["typ"] in ("retail", "commercial") or b["nazwa"] in ("Bricomarché", "Galeria Mosty"): tlo, pas = (206, 208, 212), (120, 126, 134)
    n = len(p); dl = [(p[(i + 1) % n] - p[i]).length for i in range(n)]; kl = (int(p[0].x // KAWALEK), int(p[0].y // KAWALEK))
    dach = tuple(b["dach"])
    # Dach
    if b["spadzisty"]: dach_spadzisty(p, h, dach, dl, kl)
    else:
        for t in tessellate_polygon([[V((q.x, q.y, 0)) for q in p]]):
            f = [(p[i].x, p[i].y, h) for i in t]
            if (f[1][0] - f[0][0]) * (f[2][1] - f[0][1]) - (f[1][1] - f[0][1]) * (f[2][0] - f[0][0]) < 0: f = f[::-1]
            S.wielokat("Dach", f, dach, (0, 0, 1), ("Dach", *kl))
            if blok and blisko: K.wielokat("Kolizja", f, (0, 0, 0))
        if blok and blisko: barierka_dachu(p, h, kl)
    dlugie = sorted(range(n), key=lambda i: -dl[i])[:2]
    for i in range(n):
        a, c = p[i], p[(i + 1) % n]; l = dl[i]
        # Ściana ciemnieje przy ziemi i pod dachem: brud i cień z otoczenia
        zd, zg, brud, cien = z0 + 1.3, h - .9, ciemniej(tlo, .70), ciemniej(tlo, .82)
        for z1, z2, k1, k2 in ((dol, z0, brud, brud), (z0, zd, brud, tlo), (zd, zg, tlo, tlo), (zg, h, tlo, cien)) if zg > zd + .3 else ((dol, h, tlo, tlo),):
            S.wielokat("Elewacja", [(a.x, a.y, z1), (c.x, c.y, z1), (c.x, c.y, z2), (a.x, a.y, z2)], [k1, k1, k2, k2], klucz=("Elewacja", *kl))
        K.wielokat("Kolizja", [(a.x, a.y, dol), (c.x, c.y, dol), (c.x, c.y, h), (a.x, a.y, h)], (0, 0, 0))
        if l < 1.2: continue
        pl, bl, _, nor = sciana(a, c); par = bl if blisko else None
        if not b["spadzisty"]: bl("Beton", l / 2, h - .12, l + .1, .34, .16, ciemniej(pas, .9), -.08)
        if not blisko and pi < 4 and r.random() < .5: continue
        if blok:
            pl("Elewacja", l / 2, z0 + podm / 2 - .15, l, podm + .3, .012, ciemniej(tlo, .62))
            szczyt = l < 16 and i not in dlugie
            if szczyt:
                if l > 6: pl("Elewacja", l * .5, (z0 + podm + h) / 2, l * .28, h - z0 - podm - .4, .014, pas)
                if pi >= 9 or l < 7: continue
                for k in range(pi): okno(pl, l * .22, z0 + podm + 1.45 + k * pw, 1.0, 1.4, r, par)
                continue
            m = max(1, round(l / 3.0)); od = l / m; front = i == dlugie[0]
            if blisko:
                # Łączenia płyt: ciemne fugi między piętrami i co drugie okno; rury spustowe przy końcach ściany
                fuga = ciemniej(tlo, .74)
                for k in range(1, pi): pl("Elewacja", l / 2, z0 + podm + k * pw, l, .035, .008, fuga)
                for j in range(2, m, 2): pl("Elewacja", j * od, (z0 + podm + h) / 2, .03, h - z0 - podm - .3, .008, fuga)
                for s in (.35, l - .35) if l > 12 else ():
                    bl("Metal", s, z0, .1, h - z0 - .1, .1, (168, 170, 172), .03)
                    for k in range(pi): bl("Metal", s, z0 + 1 + k * pw, .15, .05, .14, (120, 122, 126), .01)
            for j in range(m):
                s = (j + .5) * od; klatka = front and j % 6 == 3 and pi < 9 or front and pi >= 9 and j % 9 == 4
                balkon = not klatka and (j % 2 == 0 if pi >= 9 else j % 3 == 1) and not b["spadzisty"]
                if klatka:
                    pl("Elewacja", s, (z0 + podm + h) / 2, od * .82, h - z0 - podm - .3, .016, pas)
                    bl("Beton", s, z0 + 2.55, 2.8, .14, 1.5, (190, 188, 182)); bl("Beton", s, z0 - .3, 2.4, .42, 1.5, (180, 178, 172))
                    przeszkoda(a, c, s, z0 + 2.55, z0 + 2.69, 2.8, 1.5); przeszkoda(a, c, s, z0 - .3, z0 + .12, 2.4, 1.5)
                    if blisko: wejscie_klatki(pl, bl, s, z0, r)
                    else: pl("Drzwi", s, z0 + 1.25, 1.7, 2.3, .05, (110, 80, 60)); pl("Szyba", s, z0 + 1.55, 1.2, 1.4, .06, SZKLO)
                    if blisko and not b["spadzisty"]:
                        q = a + (c - a) / l * s; KLATKI.append((q.x, q.y, z0 + .12, nor.x, nor.y, pi, h)); w = q - nor * 5.0; kat_ = math.atan2(nor.y, nor.x)
                        S.pudlo("Metal", (w.x, w.y, h), (.95, .95, .42), (120, 124, 128), kat_); S.pudlo("Metal", (w.x, w.y, h + .42), (1.05, 1.05, .05), (88, 92, 96), kat_); K.pudlo("Kolizja", (w.x, w.y, h), (.95, .95, .47), (0, 0, 0), kat_)
                    wejscia.append((a + (c - a) / l * s + nor * 2.2))
                for k in range(pi):
                    z = z0 + podm + 1.45 + k * pw
                    if klatka:
                        if k < pi - 1: okno(pl, s, z + pw / 2, 1.2, 1.1, r, par)
                    elif balkon:
                        pl("Elewacja", s, z - .25, 2.3, 2.1, .02, RAMA)
                        pl("Szyba", s - .55, z - .25, .95, 1.95, .035, ciemniej(SZKLO, .8)); pl("Szyba", s + .55, z - .25, .95, 1.95, .035, ciemniej(SZKLO, .9))
                        if blisko: bl("Beton", s, z - 1.45, od * .92, .13, 1.15, (196, 194, 188)); bl("Elewacja", s, z - 1.32, od * .92, .95, .06, balk, 1.08)
                        else: pl("Elewacja", s, z - .85, od * .9, .95, .3, balk)
                        if blisko: kolizja_balkonu(a, c, s, z, od * .94, k, dol)
                        elif k == 0: przeszkoda(a, c, s, dol, z - .37, od * .9, .3)
                        if blisko:
                            for zn in (-1, 1): bl("Elewacja", s + zn * od * .45, z - 1.32, .05, .95, 1.1, balk)
                            bl("Metal", s, z - .37, od * .93, .04, .09, (150, 152, 156), 1.065)
                            if k and r.random() < .16: zabuduj_balkon(bl, s, z, od)
                            else: ozdob_balkon(bl, a, c, s, z, od, r)
                    else:
                        okno(pl, s, z, 1.75, 1.42, r, par)
                        if blisko: ozdob_okno(pl, bl, s, z, k, z0, r)
        else:
            if l < 3 or b["typ"] in ("garages", "garage", "service"):
                if b["typ"] == "garages" and l > 6:
                    for j in range(int(l // 3)): pl("Drzwi", (j + .5) * 3, z0 + 1.1, 2.5, 2.1, .02, (120, 126, 118))
                continue
            m = max(1, round(l / 3.6)); od = l / m; sklep = b["typ"] in ("retail", "commercial", "supermarket") or b["nazwa"] in ("Bricomarché", "Top Market", "Delikatesy Centrum")
            for k in range(pi):
                for j in range(m):
                    if sklep and k == 0: pl("Szyba", (j + .5) * od, z0 + 1.5, od * .86, 2.5, .03, ciemniej(SZKLO, .9))
                    else: okno(pl, (j + .5) * od, z0 + podm + 1.6 + k * pw, min(2.6, od * .7), 1.6, r, par)
            if sklep: pl("Elewacja", l / 2, z0 + 3.2, l, .7, .03, pas)
    # Nadbudówki dźwigów, kominy i wywietrzniki na płaskich dachach
    if blisko and not b["spadzisty"] and pole > 220:
        i = dlugie[0]; a, c = p[i], p[(i + 1) % n]; t = (c - a).normalized(); nr_w = V((-t.y, t.x)); gl = pole / dl[i]; kat = math.atan2(t.y, t.x)
        for q in range(max(1, int(dl[i] // (26 if pi >= 9 else 14)))):
            s = (q + .5) * dl[i] / max(1, int(dl[i] // (26 if pi >= 9 else 14))); c0 = a + t * s + nr_w * gl / 2
            if not wewn(c0, p): continue
            if blok and pi >= 9: S.pudlo("Elewacja", (c0.x, c0.y, h), (6.5, min(5.5, gl * .55), 2.7), ciemniej(tlo, .9), kat)
            for zn in (-1, 1):
                c1 = c0 + t * (4.6 * zn + (2 if pi >= 9 else 0)) + nr_w * (.9 * zn)
                if wewn(c1, p): S.pudlo("Beton", (c1.x, c1.y, h), (2.2, .7, .95), (150, 146, 142), kat)
    # Tablice z adresem i nazwą
    if b["nr"] and blisko and b["ulica"]:
        ul = b["ulica"].replace("Aleja Floriana ", "al. ").replace("Aleja Stanisława ", "al. ").replace("Ignacego ", "").replace("Władysława ", "").replace("Bolesława ", "").replace("Rajmunda ", "").replace("Kajetana ", "")
        for i in dlugie:
            if dl[i] > 7:
                a, c = p[i], p[(i + 1) % n]; t = (c - a) / dl[i]; nn = V((t.y, -t.x)); q = a + t * 1.9 + nn * .06
                napisy.append(dict(t=ul, t2=b["nr"], p=[q.x, q.y, z0 + 3.1], n=[nn.x, nn.y], typ=0, s=1.5))
    if b["nazwa"] and blisko:
        i = dlugie[0]; a, c = p[i], p[(i + 1) % n]; t = (c - a) / dl[i]; nn = V((t.y, -t.x)); q = a + t * dl[i] / 2 + nn * .12
        napisy.append(dict(t=b["nazwa"].replace(" im. Mikołaja Kopernika", "").replace(" w Płocku", ""), t2="", p=[q.x, q.y, min(h - .6, z0 + 4.4 if pi > 1 else h - .5)], n=[nn.x, nn.y], typ=1, s=min(dl[i] * .7, 9)))


def dach_spadzisty(p, h, kolor, dl, kl):
    """Dach czterospadowy na prostokącie opisanym na obrysie."""
    i = max(range(len(p)), key=lambda q: dl[q]); t = (p[(i + 1) % len(p)] - p[i]).normalized(); n = V((-t.y, t.x)); o = p[i]
    u = [(q - o).dot(t) for q in p]; w = [(q - o).dot(n) for q in p]; e = .55
    u0, u1, w0, w1 = min(u) - e, max(u) + e, min(w) - e, max(w) + e; b = (w1 - w0) / 2; wys = b * .62; h0 = h - .25
    P = lambda a, c, z: (*(o + t * a + n * c), z); sr = (w0 + w1) / 2; k0, k1 = u0 + b, u1 - b
    if k0 > k1: k0 = k1 = (u0 + u1) / 2
    r = [P(u0, w0, h0), P(u1, w0, h0), P(u1, w1, h0), P(u0, w1, h0)]; g0, g1 = P(k0, sr, h0 + wys), P(k1, sr, h0 + wys); k = ("Dachowka", *kl)
    kolor = tuple(min(255, int(c * 1.08)) for c in kolor)
    for f in ([r[0], r[1], g1, g0], [r[1], r[2], g1], [r[2], r[3], g0, g1], [r[3], r[0], g0]): S.wielokat("Dachowka", f, kolor, klucz=k)
    S.wielokat("Beton", r[::-1], (220, 216, 208), (0, 0, -1), ("Beton", *kl))
    for q in range(1, int((k1 - k0) // 9) + 1):
        c = P(k0 + q * 9 - 4, sr + (1.3 if q % 2 else -1.3), 0); S.pudlo("Beton", (c[0], c[1], h0 + wys * .5), (1.5, .6, wys * .5 + .9), (176, 120, 100), math.atan2(t.y, t.x))


# ------------------------------------------------------------------ szczegóły

obrysy = [[V(q) for q in b["p"]] for b in D["budynki"] if b["blisko"]]
kosz_bud = defaultdict(list)
for o_ in obrysy:
    for i_ in range(int(min(q.x for q in o_) // 30) , int(max(q.x for q in o_) // 30) + 1):
        for j_ in range(int(min(q.y for q in o_) // 30), int(max(q.y for q in o_) // 30) + 1): kosz_bud[i_, j_].append(o_)


def w_budynku(x, y): return any(wewn((x, y), o) for o in kosz_bud[int(x // 30), int(y // 30)])


def trawnik(x, y):
    i, j = int((x - MASKA_X0) * 2), int((y - MASKA_Y0) * 2)
    return 0 <= i < MASKA_N and 0 <= j < MASKA_N and bool(maska[j, i])


SZARY, CIEMNY = (150, 154, 158), (62, 66, 70)


def latarnia(q, t, wys):
    x, y = q; z = z_terenu(x, y); k = ("Metal", int(x // KAWALEK), int(y // KAWALEK))
    S.rura("Metal", (x, y, z - .1), (x, y, z + wys), .085, .05, SZARY, 7, k); e = V((x, y)) + t * 1.5
    S.rura("Metal", (x, y, z + wys), (e.x, e.y, z + wys + .35), .045, .035, SZARY, 5, k)
    S.pudlo("Metal", (e.x, e.y, z + wys + .28), (.75, .28, .12), CIEMNY, math.atan2(t.y, t.x), False, k)
    S.wielokat("Lampa", [(e.x + a, e.y + b, z + wys + .275) for a, b in ((-.25, .1), (.25, .1), (.25, -.1), (-.25, -.1))], (255, 246, 220), (0, 0, -1), ("Lampa", *k[1:]))
    K.pudlo("Kolizja", (x, y, z - .1), (.18, .18, wys), (0, 0, 0))


def lawka(x, y, kat):
    z = z_terenu(x, y) + PODN; dr = (150, 104, 62); c, s = math.cos(kat), math.sin(kat)
    for i in range(4): S.pudlo("Drewno", (x - s * (i * .12 - .18), y + c * (i * .12 - .18), z + .43), (1.8, .1, .04), dr, kat, False)
    for i in range(3): S.pudlo("Drewno", (x - s * .27, y + c * .27, z + .55 + i * .14), (1.8, .035, .1), dr, kat, False)
    for u in (-.7, .7): S.pudlo("Metal", (x + c * u, y + s * u, z), (.06, .5, .43), CIEMNY, kat); S.pudlo("Metal", (x + c * u - s * .3, y + s * u + c * .3, z), (.06, .04, .95), CIEMNY, kat)
    K.pudlo("Kolizja", (x, y, z), (1.8, .5, .46), (0, 0, 0), kat)


PIESZE = [(V(a), V(b), l["s"]) for l in D["linie"] if l["rodzaj"] in ("footway", "path", "pedestrian") or l["aleja"] for a, b in zip(l["p"], l["p"][1:]) if math.dist(a, b) > .5]
LAWKI = []


def lawka_przy_chodniku(x, y, dosun=True):
    """Ławka stoi na trawie tuż za krawędzią najbliższego chodnika, przodem do niego. Bez trawy obok staje przy brzegu chodnika."""
    p = V((x, y)); naj = None
    for a, b, s in PIESZE:
        if abs(a.x - x) > 90 or abs(a.y - y) > 90: continue
        d = b - a; u = min(1, max(0, (p - a).dot(d) / d.length_squared)); q = a + d * u; o = (p - q).length
        if naj is None or o < naj[0]: naj = (o, q, d.normalized(), s)
    if naj is None or naj[0] > 9: return False
    _, q, t, s = naj; n = V((t.y, -t.x)); n = n if (p - q).dot(n) >= 0 else -n
    naroza = lambda c, m: [c + t * u + m * w for u in (-.95, 0, .95) for w in (-.3, .34)]
    wolne = lambda c, m: all(not w_budynku(*r) and not niska(*r) for r in naroza(c, m)) and w_kadrze(c) and all((c - r).length > 2.4 for r in LAWKI)
    for wzdluz in (0, 2, -2, 4, -4, 6, -6):
        for m in (n, -n):
            for i in range(17):
                c = q + t * wzdluz + m * (s / 2 + .2 + i * .2)
                if all(trawnik(*r) for r in naroza(c, m)) and wolne(c, m): LAWKI.append(c); lawka(c.x, c.y, math.atan2(-m.x, m.y)); return True
    for m in (n, -n):
        c = q + m * max(.5, s / 2 - .4)
        if dosun and wolne(c, m): LAWKI.append(c); lawka(c.x, c.y, math.atan2(-m.x, m.y)); BRZEG.append(c); return True
    return False


BRZEG = []
PARKING = []                                            # zaparkowane auta: x, y, z, kierunek, typ, kolor; rysuje je Unity
RODZAJE = ["hatchback"] * 6 + ["sedan"] * 5 + ["kombi"] * 4 + ["suv"] * 3 + ["dostawczy"] + ["miejskie"] * 4 + ["van"] * 2 + ["coupe"] * 2 + ["maluch", "pickup", "kurier", "taxi"]


def auto(x, y, kat, kol):
    """Zaparkowane auto: tutaj tylko opis. Model pochodzi z auta.py, a kolizję dodaje gra, bo autem można odjechać."""
    z = z_terenu(x, y) + (PODN if not niska(x, y) else 0); c, s = math.cos(kat), math.sin(kat)
    m = max(kol); f = min(1.6, 215 / max(m, 60)) if m > 105 else .8; kol = ciemniej(kol, f); typ = los.choice(RODZAJE)
    PARKING.append((x, y, z, c, s, list(auta.TYPY).index(typ), *kol))


niskie_kosz = defaultdict(list)
for k_, p_ in D["sciany"]:
    if k_ in NISKIE:
        for i_ in range(int(min(q[0] for q in p_) // 20), int(max(q[0] for q in p_) // 20) + 1):
            for j_ in range(int(min(q[1] for q in p_) // 20), int(max(q[1] for q in p_) // 20) + 1): niskie_kosz[i_, j_].append(p_)


def niska(x, y): return any(wewn((x, y), p) for p in niskie_kosz[int(x // 20), int(y // 20)])


BOISKA = []                                             # środek, osie i wymiary boisk dla gry w piłkę
BIALA = (240, 240, 238)


def luk(f, sr, r, od, do, szer=.06):
    """Malowany łuk w układzie boiska."""
    n = max(4, int(abs(do - od) * r / .45)); p = [f(sr[0] + r * math.cos(od + (do - od) * i / n), sr[1] + r * math.sin(od + (do - od) * i / n)) for i in range(n + 1)]
    for a, b in zip(p, p[1:]): pasek("Farba", a, b, szer, BIALA, PODN + .015)


def boisko(c, t, n, du, dw, z):
    """Duże boisko dostaje bramki z siatką, mniejsze o wymiarach koszykarskich dwa kosze."""
    kat = math.atan2(t.y, t.x); noga = du > 34; a, b = du / 2 - .8, dw / 2 - .8; f = lambda u, w: c + t * u + n * w
    BOISKA.append(dict(noga=noga, p=[c.x, c.y, z], t=[t.x, t.y], a=a, b=b)); linia = lambda *q: pasek("Farba", f(*q[:2]), f(*q[2:]), .08, BIALA, PODN + .015)
    for q in ((-a, -b, a, -b), (a, -b, a, b), (a, b, -a, b), (-a, b, -a, -b), (0, -b, 0, b)): linia(*q)
    luk(f, (0, 0), 3 if noga else 1.8, 0, math.tau)
    for zn in (-1, 1):
        if noga:
            for w in (-1, 1): luk(f, (zn * a, w * 1.5), 6, math.pi / 2 * w, math.pi / 2 * w + zn * w * math.pi / 2)
            linia(zn * (a - 6), -1.5, zn * (a - 6), 1.5); g = f(zn * a, 0)
            for w in (-1.54, 1.54): q = f(zn * a, w); bryla("Metal", (q.x, q.y, z), (.08, .08, 2.04), (244, 244, 244), kat); e = f(zn * (a + .95), w); S.rura("Metal", (q.x, q.y, z + 2), (e.x, e.y, z + .02), .02, .02, SZARY, 5); S.rura("Metal", (q.x, q.y, z + .02), (e.x, e.y, z + .02), .02, .02, SZARY, 5)
            bryla("Metal", (g.x, g.y, z + 2), (.08, 3.16, .08), (244, 244, 244), kat); l, p = f(zn * (a + .95), -1.54), f(zn * (a + .95), 1.54); S.rura("Metal", (l.x, l.y, z + .02), (p.x, p.y, z + .02), .02, .02, SZARY, 5)
            # Siatka: cienkie sznurki z tyłu i po bokach, kolizja jako pochyła płyta z klocków
            P = lambda u, w, h: (*f(zn * (a + .95 * (1 - h / 2)) if u else zn * a, w), z + h)
            sznur = lambda p, q: S.rura("Metal", p, q, .008, .008, (232, 232, 232), 3)
            for i in range(13): w = -1.54 + 3.08 * i / 12; sznur(P(1, w, 2), P(1, w, .02))
            for i in range(1, 8): h = i * .25; sznur(P(1, -1.54, h), P(1, 1.54, h)); [sznur(P(0, w, h), P(1, w, h)) for w in (-1.54, 1.54)]
            for i in range(4):
                h = i * .5; q = f(zn * (a + .95 * (1 - (h + .25) / 2) + .08), 0); K.pudlo("Kolizja", (q.x, q.y, z + h), (.1, 3.2, .5), (0, 0, 0), kat); d = .95 * (1 - (h + .25) / 2)
                for w in (-1.58, 1.58): q = f(zn * (a + d / 2), w); K.pudlo("Kolizja", (q.x, q.y, z + h), (d, .05, .5), (0, 0, 0), kat)
        else:
            for w in (-2.45, 2.45): linia(zn * a, w, zn * (a - 5.8), w)
            linia(zn * (a - 5.8), -2.45, zn * (a - 5.8), 2.45); o = zn * (a - 1.575); luk(f, (zn * (a - 5.8), 0), 1.8, 0, math.tau); r = min(6.75, b - .5)
            luk(f, (o, 0), r, math.pi / 2, math.pi / 2 + zn * math.pi)
            for w in (-r, r): linia(zn * a, w, o, w)
            s = f(zn * (a + .6), 0); g = f(zn * (a - 1.2), 0); tab = f(zn * (a - 1.18), 0); obr = f(o, 0)
            S.rura("Metal", (s.x, s.y, z), (s.x, s.y, z + 2.9), .09, .08, (52, 84, 140), 10); K.pudlo("Kolizja", (s.x, s.y, z), (.18, .18, 2.9), (0, 0, 0), kat)
            S.rura("Metal", (s.x, s.y, z + 2.8), (g.x, g.y, z + 3.25), .06, .05, (52, 84, 140), 8); S.rura("Metal", (s.x, s.y, z + 2.2), (g.x, g.y, z + 3.05), .035, .035, (52, 84, 140), 6)
            bryla("Lakier", (tab.x, tab.y, z + 2.9), (.05, 1.8, 1.05), (246, 246, 246), kat)
            m = lambda w, h, sz, wy: S.pudlo("Lakier", (*f(zn * (a - 1.21), w), z + h), (.012, sz, wy), (206, 44, 34), kat, False)
            m(0, 3.05, .59, .05); m(0, 3.45, .59, .05); m(-.27, 3.05, .05, .45); m(.27, 3.05, .05, .45); m(0, 2.9, 1.8, .05); m(0, 3.9, 1.8, .05); m(-.875, 2.9, .05, 1.05); m(.875, 2.9, .05, 1.05)
            R = .225; w_ = lambda i, r, h: (obr.x + r * math.cos(math.tau * i / 12), obr.y + r * math.sin(math.tau * i / 12), z + h)
            for i in range(12):
                S.rura("Metal", w_(i, R, 3.05), w_(i + 1, R, 3.05), .011, .011, (226, 92, 30), 5)
                for k in (-1, 1): S.rura("Metal", w_(i, R, 3.04), w_(i + k * .5, R * .78, 2.84), .005, .005, (240, 240, 240), 3); S.rura("Metal", w_(i + k * .5, R * .78, 2.84), w_(i + k * .5 - k * .5, R * .6, 2.64), .005, .005, (240, 240, 240), 3)
            q = f(zn * (a - 1.28), 0); S.pudlo("Metal", (q.x, q.y, z + 3.0), (.16, .16, .06), (226, 92, 30), kat, False)


def zbuduj_szczegoly():
    sciezki = []
    for l in D["linie"]:
        gl = l["rodzaj"] in ("tertiary", "secondary", "construction"); pieszy = l["rodzaj"] in ("footway", "path", "pedestrian")
        if l["rodzaj"] in ("service", "residential", "living_street") or gl or l["aleja"]:
            zn = 1
            dlug = sum((V(a) - V(b)).length for a, b in zip(l["p"], l["p"][1:]))
            if dlug < 14: continue
            for q, t in lamana(l["p"], 32 if gl else 27, 9):
                n = V((t.y, -t.x)) * zn; c = q + n * (l["s"] / 2 + .9); zn = -zn
                if any((c - s).length < 17 for s in sciezki) or w_budynku(c.x, c.y) or niska(c.x, c.y) or w_strefie(c.x, c.y, 2) or not w_kadrze(c): continue
                sciezki.append(c)
                if miasto.zabytkowe(c): STARE_MIASTO.latarnia(*c); continue
                latarnia(c, -n.normalized(), 8.5 if gl else 4.6 if l["aleja"] else 6)
        if l["aleja"]:                                  # ławki i kosze wzdłuż alei spacerowych
            for q, t in lamana(l["p"], 24, 12):
                c = q + V((t.y, -t.x)) * (l["s"] / 2 + .6)
                if w_budynku(c.x, c.y) or niska(c.x, c.y) or not w_kadrze(c): continue
                if not lawka_przy_chodniku(c.x, c.y, False): continue
                k = LAWKI[-1] + t * 1.5
                if not w_budynku(*k) and not niska(*k): S.pudlo("Metal", (k.x, k.y, z_terenu(*k) + PODN), (.4, .4, .85), (70, 96, 74))
    for s in D["slupy"].get("bench", []):
        x, y = s["p"]
        if w_kadrze((x, y)) and not w_budynku(x, y): los.random(); lawka_przy_chodniku(x, y)
    print("LAWKI", len(LAWKI), "na brzegu chodnika", len(BRZEG), [(round(q.x), round(q.y)) for q in LAWKI[::9]], [(round(q.x), round(q.y)) for q in BRZEG[:4]])
    for s in D["slupy"].get("street_lamp", []):
        if w_kadrze(s["p"]) and all((V(s["p"]) - q).length > 8 for q in sciezki): STARE_MIASTO.latarnia(*s["p"]) if miasto.zabytkowe(s["p"]) else latarnia(V(s["p"]), V((1, 0)), 5)
    drogi = [l for l in D["linie"] if l["rodzaj"] in ("tertiary", "secondary", "construction")]
    def najblizsza(p):
        naj = (1e9, V((0, 1)))
        for l in drogi:
            for a, b in zip(l["p"], l["p"][1:]):
                a, b = V(a), V(b); d = b - a
                if d.length < .1: continue
                q = a + d * min(1, max(0, (p - a).dot(d) / d.length_squared)); o = (q - p).length
                if o < naj[0]: naj = (o, (q - p).normalized() if o > .1 else V((0, 1)))
        return naj
    for s in D["slupy"].get("bus_stop", []):
        p = V(s["p"]); o, n = najblizsza(p)
        if not w_kadrze(p) or o > 14: continue
        if niska(*p): p = p - n * 3.2
        if niska(*p) or w_budynku(*p): continue
        c = p - n * 1.4; k = math.atan2(-n.x, n.y); z = z_terenu(*c) + PODN; t = V((-n.y, n.x))
        for u in (-1.9, 1.9):
            for w in (-.65, .65): q = c + t * u + n * w; bryla("Metal", (q.x, q.y, z), (.07, .07, 2.4), CIEMNY, k)
        S.pudlo("Metal", (c.x, c.y, z + 2.4), (4.2, 1.7, .1), CIEMNY, k, False); q = c - n * .66; S.pudlo("Szyba", (q.x, q.y, z + .3), (3.7, .02, 1.9), (170, 196, 206), k); K.pudlo("Kolizja", (q.x, q.y, z), (3.8, .08, 2.2), (0, 0, 0), k)
        q = c - n * .3; bryla("Drewno", (q.x, q.y, z + .4), (2.6, .35, .06), (150, 104, 62), k)
        if s["nazwa"]: q = c + n * .87; napisy.append(dict(t=s["nazwa"], t2="", p=[q.x, q.y, z + 2.45], n=[n.x, n.y], typ=0, s=3.2))
    for s in D["slupy"].get("traffic_signals", []):
        p = V(s["p"]); o, n = najblizsza(p); q = p - V((-n.y, n.x)) * 0 + V((5.2, 0)) * (1 if los.random() < .5 else -1)
        if not w_kadrze(p) or niska(*q) or w_budynku(*q): continue
        z = z_terenu(*q); S.rura("Metal", (q.x, q.y, z), (q.x, q.y, z + 3.4), .06, .05, SZARY); S.pudlo("Metal", (q.x, q.y, z + 2.5), (.3, .3, .95), (28, 30, 30)); K.pudlo("Kolizja", (q.x, q.y, z), (.14, .14, 3), (0, 0, 0))
        for i, kk in enumerate(((60, 200, 90), (70, 60, 20), (90, 24, 20))):
            for a, b in ((0, .16), (0, -.16), (.16, 0), (-.16, 0)): S.pudlo("Lampa" if i == 0 else "Metal", (q.x + a, q.y + b, z + 2.58 + i * .3), (.2 if a == 0 else .02, .2 if b == 0 else .02, .2), kk)
    # Kosze na odpady i paczkomaty
    for s in D["slupy"].get("parcel_locker", []):
        x, y = s["p"]
        if w_kadrze((x, y)) and not w_budynku(x, y): bryla("Lakier", (x, y, z_terenu(x, y)), (3.4, .7, 2.1), (248, 200, 40), 0)
    for l in D["ploty"]:
        for a, b in zip(l["p"], l["p"][1:]):
            a, b = V(a), V(b); d = b - a
            if d.length < .5 or w_strefie(*a, 2) or not w_kadrze(a): continue
            ile = max(1, round(d.length / 2.5)); k = math.atan2(d.y, d.x)
            for i in range(ile):
                p, q = a.lerp(b, i / ile), a.lerp(b, (i + 1) / ile); c = (p + q) / 2; z = z_terenu(*c)
                if niska(*c): continue
                if l["mur"]: bryla("Beton", (c.x, c.y, z - .3), ((q - p).length, .25, 2.1), (190, 184, 172), k); continue
                S.pudlo("Metal", (p.x, p.y, z), (.06, .06, 1.6), (64, 104, 78), k)
                for h in (.15, .8, 1.5): S.pudlo("Metal", (c.x, c.y, z + h), ((q - p).length, .03, .04), (64, 104, 78), k, False)
                for u in range(1, 12): e = p.lerp(q, u / 12); S.wielokat("Metal", [(e.x - .012 * math.cos(k), e.y - .012 * math.sin(k), z + .1), (e.x + .012 * math.cos(k), e.y + .012 * math.sin(k), z + .1), (e.x + .012 * math.cos(k), e.y + .012 * math.sin(k), z + 1.55), (e.x - .012 * math.cos(k), e.y - .012 * math.sin(k), z + 1.55)], (64, 104, 78))
                K.pudlo("Kolizja", (c.x, c.y, z), ((q - p).length, .1, 1.6), (0, 0, 0), k)
    for p in D["zywoploty"]:
        for a, b in zip(p, p[1:]):
            a, b = V(a), V(b); c = (a + b) / 2
            if w_kadrze(c): bryla("Zywoplot", (c.x, c.y, z_terenu(*c)), ((b - a).length, .8, 1.1), (92, 128, 58), math.atan2((b - a).y, (b - a).x))
    # Place zabaw i boiska
    for k, p in D["sciany"]:
        rodz = k.split("_")[0]
        if rodz not in ("plac", "boisko") or w_strefie(*p[0]): continue
        c = sum((V(q) for q in p), V((0, 0))) / len(p)
        i = max(range(len(p)), key=lambda q: (V(p[q]) - V(p[q - 1])).length); t = (V(p[i]) - V(p[i - 1])).normalized(); n = V((-t.y, t.x)); kat = math.atan2(t.y, t.x)
        us = [(V(q) - c).dot(t) for q in p]; ws = [(V(q) - c).dot(n) for q in p]; du, dw = max(us) - min(us), max(ws) - min(ws); c = c + t * (max(us) + min(us)) / 2 + n * (max(ws) + min(ws)) / 2
        z = z_terenu(*c) + PODN
        if not w_kadrze(c) or w_budynku(*c): continue
        if rodz == "boisko" and du > 18 and dw > 9: boisko(c, t, n, du, dw, z)
        elif rodz == "plac":
            f = lambda u, w: c + t * u + n * w; cz, zo, ni = (206, 60, 48), (240, 190, 50), (50, 110, 190)
            q = f(-du * .2, 0)                          # huśtawka
            for u in (-1.6, 1.6):
                for w in (-.8, .8): a, b = q + t * u + n * w, q + t * u; S.rura("Metal", (a.x, a.y, z), (b.x, b.y, z + 2.3), .05, .05, cz)
            a, b = q - t * 1.6, q + t * 1.6; S.rura("Metal", (a.x, a.y, z + 2.3), (b.x, b.y, z + 2.3), .05, .05, cz)
            for u in (-.7, .7):
                a = q + t * u; ogrodek.RUCHOME.append(dict(rodzaj="hustawka", p=[a.x, a.y, z + 2.3], kat=kat, r=1.78))      # siedzisko zawiesza gra
            for u in (-1.6, 1.6):
                for w in (-.7, .7): a = q + t * u + n * w; K.pudlo("Kolizja", (a.x, a.y, z), (.12, .3, 1.4), (0, 0, 0), kat)
            q = f(du * .2, dw * .1)                      # zjeżdżalnia z domkiem
            bryla("Drewno", (q.x, q.y, z + 1.2), (1.4, 1.4, .1), (170, 120, 70), kat)
            for u in (-.65, .65):
                for w in (-.65, .65): a = q + t * u + n * w; bryla("Drewno", (a.x, a.y, z), (.1, .1, 2.6), (170, 120, 70), kat)
            S.pudlo("Lakier", (q.x, q.y, z + 2.6), (1.7, 1.7, .12), zo, kat, False); a, b = q + t * .7, q + t * 3.1; w = n * .28
            S.wielokat("Lakier", [(a.x - w.x, a.y - w.y, z + 1.3), (b.x - w.x, b.y - w.y, z + .15), (b.x + w.x, b.y + w.y, z + .15), (a.x + w.x, a.y + w.y, z + 1.3)], ni)
            q = f(0, -dw * .25)                          # piaskownica
            if dw > 8:
                S.pudlo("Ziemia", (q.x, q.y, z), (2.6, 2.6, .12), (236, 214, 160), kat)
                for u, w, a, b in ((-1.4, 0, .15, 2.95), (1.4, 0, .15, 2.95), (0, -1.4, 2.95, .15), (0, 1.4, 2.95, .15)): e = q + t * u + n * w; bryla("Drewno", (e.x, e.y, z), (a, b, .28), (170, 120, 70), kat)
    ogrodek.zbuduj(S, K, bryla, lawka, z_terenu, napisy, PODN); cmentarz.zbuduj(S, K, bryla, lawka, z_terenu, napisy, PODN, D)
    ile = 0
    for x, y, k, *kol in D["auta"]:
        if w_budynku(x, y) or not w_kadrze((x, y)): continue
        ile += 1; auto(x, y, k + (math.pi if los.random() < .5 else 0), kol)
        if niska(x, y):
            t = V((math.cos(k), math.sin(k))); n = V((-t.y, t.x))
            for zn in (-1, 1): pasek("Farba", V((x, y)) + n * zn * 1.28 - t * 2.4, V((x, y)) + n * zn * 1.28 + t * 2.4, .1, (226, 226, 222), .016)
    print("AUTA", ile)
    # Szyldy sklepów na najbliższej ścianie
    zajete = []
    for s in D["slupy"].get("szyld", []):
        p = V(s["p"]); naj = None
        for i in range(-1, 2):
            for j in range(-1, 2):
                for o in kosz_bud[int(p.x // 30) + i, int(p.y // 30) + j]:
                    zw = sum(a.x * b.y - b.x * a.y for a, b in zip(o, o[1:] + o[:1])) > 0
                    for a, b in zip(o, o[1:] + o[:1]):
                        d = b - a
                        if d.length < 4: continue
                        u = min(1 - 2 / d.length, max(2 / d.length, (p - a).dot(d) / d.length_squared)) if d.length > 4 else .5; q = a + d * u; od = (q - p).length
                        if od < 16 and (naj is None or od < naj[0]): t = d.normalized(); naj = (od, q, V((t.y, -t.x)) * (1 if zw else -1))
        if naj is None or not w_kadrze(p) or any((naj[1] - q).length < 3.6 for q in zajete): continue
        zajete.append(naj[1]); q = naj[1] + naj[2] * .14; napisy.append(dict(t=s["nazwa"], t2="", p=[q.x, q.y, z_terenu(*q) + 3.15], n=[naj[2].x, naj[2].y], typ=2 if s["apteka"] else 1, s=3.4))
    # Nazwy ulic na słupkach
    widziane = []
    for l in D["linie"]:
        if not l["nazwa"] or l["rodzaj"] not in ("residential", "living_street", "tertiary", "secondary"): continue
        q, t = next(lamana(l["p"], 1e9, 0.01)); c = q + V((t.y, -t.x)) * (l["s"] / 2 + 1.2) + t * 3
        if any(a == l["nazwa"] and (b - c).length < 130 for a, b in widziane) or niska(*c) or w_budynku(*c) or not w_kadrze(c): continue
        widziane.append((l["nazwa"], c)); z = z_terenu(*c); S.rura("Metal", (c.x, c.y, z), (c.x, c.y, z + 2.75), .03, .03, SZARY); K.pudlo("Kolizja", (c.x, c.y, z), (.08, .08, 2.6), (0, 0, 0))
        for zn in (-1, 1): m = V((t.y, -t.x)) * zn; e = c + m * .04; napisy.append(dict(t=l["nazwa"], t2="", p=[e.x, e.y, z + 2.6], n=[m.x, m.y], typ=0, s=1.9))


# ------------------------------------------------------------------ drzewa (wzory; rozstawia je Unity)

def wzor_drzewa(nazwa, wys, prom, kule, iglak=False, ziarno=1):
    """Pień i korona z kart liści; normalne na zewnątrz dają miękkie światło. LOD 0-2."""
    for lod, (ile, bok) in enumerate(((300, 1.25), (95, 2.1), (26, 3.7))):
        r = random.Random(ziarno); kl = (f"Drzewo_{nazwa}_lisc_{lod}", 0, 0); kp = (f"Drzewo_{nazwa}_pien_{lod}", 0, 0); kora = (120, 98, 78) if nazwa != "brzoza" else (214, 210, 202)
        sk = prom / 3.0
        if lod < 2 or iglak: S.rura("Kora", (0, 0, -.2), (.06, .03, wys * .45), .17 * sk + .04, .10 * sk + .02, kora, 7 if lod == 0 else 4, kp); S.rura("Kora", (.06, .03, wys * .45), (0, 0, wys * .85), .10 * sk + .02, .03, kora, 5 if lod == 0 else 3, kp)
        else: S.rura("Kora", (0, 0, -.2), (0, 0, wys * .6), .17 * sk, .1 * sk, kora, 3, kp)
        if lod == 0 and not iglak:
            for x, y, z, rr in kule: S.rura("Kora", (0.05, 0.02, max(wys * .25, z - rr * 1.3)), (x * .8, y * .8, z), .055 * sk + .01, .015, kora, 4, kp)
        for i in range(ile):
            if iglak:
                u = r.random() ** 1.4; z = wys * (.12 + .86 * u); rr = prom * (1 - u) ** .9 + .12; a = r.uniform(0, math.tau)
                p = V((rr * .62 * math.cos(a), rr * .62 * math.sin(a), z)); nn = V((math.cos(a), math.sin(a), .45)).normalized(); b = bok * (.75 + .55 * (1 - u)) * sk ** .5
                os1 = V((-math.sin(a), math.cos(a), 0)); os2 = V((math.cos(a), math.sin(a), -.55)).normalized(); cien = .62 + .38 * u
            else:
                x, y, z, rr = kule[r.randrange(len(kule))]
                d = V((r.gauss(0, 1), r.gauss(0, 1), r.gauss(0, 1) + .15)).normalized(); p = V((x, y, z)) + d * rr * r.uniform(.62, .95)
                sr = V((0, 0, wys * .62)); nn = ((p - sr).normalized() + d * .5).normalized(); b = bok * sk ** .7 * r.uniform(.8, 1.2)
                k1 = (d + V((r.gauss(0, .45), r.gauss(0, .45), r.gauss(0, .45)))).normalized(); os1 = k1.orthogonal().normalized(); os2 = k1.cross(os1); u = r.uniform(0, math.tau)
                os1, os2 = os1 * math.cos(u) + os2 * math.sin(u), os2 * math.cos(u) - os1 * math.sin(u)
                cien = min(1, .5 + .5 * (p - sr).length / prom) * (.72 + .28 * min(1, max(0, (p.z - wys * .3) / (wys * .6))))
            c = int(255 * min(1, cien * r.uniform(.9, 1.08))); f = [p - os1 * b / 2 - os2 * b / 2, p + os1 * b / 2 - os2 * b / 2, p + os1 * b / 2 + os2 * b / 2, p - os1 * b / 2 + os2 * b / 2]
            S.wielokat("Liscie", [tuple(q) for q in f], (c, c, c), tuple(nn), kl, [(0, 0), (1, 0), (1, 1), (0, 1)])


def zbuduj_drzewa():
    r = random.Random(3)
    def kule(n, prom, zd, zg, rr):
        w = [(0, 0, (zd + zg) / 2, rr * 1.25), (0, 0, zg - rr, rr * .9)]
        for i in range(n): a = math.tau * i / n + r.uniform(-.3, .3); o = prom - rr * .9; w.append((o * math.cos(a), o * math.sin(a), r.uniform(zd + rr * .7, zg - rr * 1.3), rr * r.uniform(.85, 1.15)))
        return w
    wzor_drzewa("lipa", 8.5, 3.0, kule(6, 3.0, 2.0, 8.5, 1.55), ziarno=1)
    wzor_drzewa("klon", 7.4, 3.2, kule(7, 3.3, 1.9, 7.4, 1.5), ziarno=2)
    wzor_drzewa("brzoza", 10.5, 2.4, kule(6, 2.2, 2.6, 10.5, 1.3) + [(0, 0, 9.4, .9), (.5, .3, 6, 1.5)], ziarno=3)
    wzor_drzewa("swierk", 10.0, 2.5, [], True, 4)
    for lod, (ile, b) in enumerate(((60, .75), (22, 1.2), (8, 1.9))):
        kl = (f"Drzewo_krzew_lisc_{lod}", 0, 0); q = random.Random(9)
        for _ in range(ile):
            d = V((q.gauss(0, 1), q.gauss(0, 1), abs(q.gauss(0, 1)))).normalized(); p = V((d.x * .75, d.y * .75, .15 + d.z * .85)); k1 = (d + V((q.gauss(0, .5), q.gauss(0, .5), q.gauss(0, .5)))).normalized(); o1 = k1.orthogonal().normalized(); o2 = k1.cross(o1)
            c = int(255 * (.55 + .45 * d.z)); S.wielokat("Liscie", [tuple(p + o1 * u * b / 2 + o2 * w * b / 2) for u, w in ((-1, -1), (1, -1), (1, 1), (-1, 1))], (c, c, c), tuple(d), kl, [(0, 0), (1, 0), (1, 1), (0, 1)])


# ------------------------------------------------------------------ hulajnogi i deskorolka (przód to -Y)

def kolo(klucz, x, r, sz, opona, felga, sr=(0, 0, 0), n=26):
    y0, z0 = sr[1], sr[2]; o = [(math.cos(math.tau * i / n), math.sin(math.tau * i / n)) for i in range(n)]
    for i in range(n):
        a, b = o[i], o[(i + 1) % n]
        S.wielokat("Metal", [(x - sz / 2, y0 + a[0] * r, z0 + a[1] * r), (x + sz / 2, y0 + a[0] * r, z0 + a[1] * r), (x + sz / 2, y0 + b[0] * r, z0 + b[1] * r), (x - sz / 2, y0 + b[0] * r, z0 + b[1] * r)][::-1], opona, klucz=klucz)
        for zn in (-1, 1):
            f = [(x + zn * sz / 2, y0 + q[0] * r * w, z0 + q[1] * r * w) for q, w in ((a, 1), (b, 1), (b, .72), (a, .72))]; S.wielokat("Metal", f if zn > 0 else f[::-1], opona, klucz=klucz)
            if i % (n // 5) < 3 or r < .05:
                f = [(x + zn * sz * .3, y0, z0), (x + zn * sz * .3, y0 + a[0] * r * .74, z0 + a[1] * r * .74), (x + zn * sz * .3, y0 + b[0] * r * .74, z0 + b[1] * r * .74)]; S.wielokat("Metal", f if zn > 0 else f[::-1], felga, klucz=klucz)


def poklad(klucz, szer, dl, gr, z, kol_g, kol_d, wygiecie=0.0, nos=0.0):
    """Deska o zaokrąglonych końcach; opcjonalnie uniesiony nos i ogon."""
    n = 28; ob = []
    for i in range(n):
        a = math.tau * i / n; c, s = math.cos(a), math.sin(a); f = lambda v, e: math.copysign(abs(v) ** e, v); ob.append((f(c, .75) * szer / 2, f(s, .45) * dl / 2))
    kr = [i / 14 * dl - dl / 2 for i in range(15)]; wz = lambda y: z + (nos * max(0, (abs(y) - dl * .32) / (dl * .18)) ** 1.5)
    def polsz(y): return max((abs(p[0]) for p in ob if abs(p[1]) >= abs(y) - 1e-6), default=0) if abs(y) > dl * .4 else szer / 2
    for a, b in zip(kr, kr[1:]):
        wa, wb = max(.02, polsz(a)), max(.02, polsz(b))
        S.wielokat("Metal", [(-wa, a, wz(a)), (wa, a, wz(a)), (wb, b, wz(b)), (-wb, b, wz(b))], kol_g, klucz=klucz)
        S.wielokat("Metal", [(-wa, a, wz(a) - gr), (-wb, b, wz(b) - gr), (wb, b, wz(b) - gr), (wa, a, wz(a) - gr)], kol_d, klucz=klucz)
        S.wielokat("Metal", [(wa, a, wz(a) - gr), (wb, b, wz(b) - gr), (wb, b, wz(b)), (wa, a, wz(a))], kol_d, klucz=klucz); S.wielokat("Metal", [(-wa, a, wz(a) - gr), (-wa, a, wz(a)), (-wb, b, wz(b)), (-wb, b, wz(b) - gr)], kol_d, klucz=klucz)
    for y, zn in ((kr[0], -1), (kr[-1], 1)): w = max(.02, polsz(y)); f = [(-w, y, wz(y) - gr), (w, y, wz(y) - gr), (w, y, wz(y)), (-w, y, wz(y))]; S.wielokat("Metal", f if zn < 0 else f[::-1], kol_d, klucz=klucz)


def zbuduj_pojazdy():
    cz, sr, gu, zi, ni = (34, 36, 40), (186, 190, 196), (24, 24, 26), (70, 205, 120), (40, 120, 215)
    for nazwa, r, hk, zd, zk, dl, sz, gr, kolor, ys in (("Hulajnoga", .10, .03, .095, .93, .52, .125, .022, ni, -.40), ("Elektryczna", .125, .05, .165, 1.02, .62, .17, .062, cz, -.47)):
        el = nazwa == "Elektryczna"; k = (f"{nazwa}_Rama", 0, 0); ks = (f"{nazwa}_Ster", 0, 0); yp, yt = -.52 if el else -.45, .46 if el else .40
        poklad(k, sz, dl, gr, zd, (44, 46, 48), kolor)
        S.rura("Metal", (0, -dl / 2 + .02, zd - gr / 2), (0, ys + .01, zd + .16), .028, .024, kolor, 10, k)
        for x in (-1, 1): S.rura("Metal", (x * (sz / 2 - .02), dl / 2 - .04, zd - gr / 2), (x * (hk / 2 + .02), yt, r), .012, .012, kolor, 6, k)
        S.wielokat("Metal", [(-.035, yt - .11, r * 2 + .0), (.035, yt - .11, r * 2 + .0), (.035, yt + .08, r * 2 + .012), (-.035, yt + .08, r * 2 + .012)], cz, klucz=k); S.wielokat("Metal", [(-.035, yt - .11, r * 2), (-.035, yt + .08, r * 2 + .012), (.035, yt + .08, r * 2 + .012), (.035, yt - .11, r * 2)], cz, klucz=k)
        if el:
            for x in (-1, 1): S.pudlo("Metal", (x * (sz / 2 + .002), 0, zd - .045), (.004, dl * .7, .018), zi, 0, False, k)
            S.pudlo("Lampa", (0, yt + .085, r * 2 - .01), (.05, .012, .025), (255, 40, 30), 0, False, k)
        # Ster: oś obrotu w punkcie (0, ys, zd + .16)
        o = V((0, ys, zd + .16)); P = lambda x, y, z: tuple(V((x, y, z)) - o); yk = ys + .07; kr = .19 if not el else .235
        S.rura("Metal", P(0, ys - .012, zd + .10), P(0, yk, zk), .02 if not el else .026, .017 if not el else .024, kolor if el else sr, 12, ks)
        for x in (-1, 1): S.rura("Metal", P(x * (hk / 2 + .016), yp, r), P(x * .018, ys - .012, zd + .13), .011, .014, sr, 8, ks); S.rura("Metal", P(0, yk, zk), P(x * kr, yk + .02, zk + .012), .014, .014, sr if not el else cz, 10, ks); S.rura("Metal", P(x * (kr - .11), yk + .012, zk + .008), P(x * (kr + .012), yk + .021, zk + .013), .019, .019, gu if el else (230, 70, 50), 10, ks)
        if el: S.pudlo("Metal", P(0, yk - .01, zk + .012), (.07, .09, .022), cz, 0, False, ks); S.pudlo("Lampa", P(0, yk - .005, zk + .0345), (.045, .05, .001), (150, 255, 190), 0, False, ks); S.pudlo("Lampa", P(0, yk - .062, zk - .07), (.05, .03, .04), (255, 250, 230), 0, False, ks)
        kolo((f"{nazwa}_KoloP", 0, 0), 0, r, hk, gu if el else (236, 238, 240), sr if el else ni); kolo((f"{nazwa}_KoloT", 0, 0), 0, r, hk, gu if el else (236, 238, 240), sr if el else ni)
        POJAZDY[nazwa] = dict(ster=[0, ys, zd + .16], koloP=[0, yp, r], koloT=[0, yt, r], poklad=zd, dlon=[kr - .045, yk + .016, zk + .01], r=r)
    k = ("Deskorolka_Rama", 0, 0); poklad(k, .205, .80, .012, .105, (38, 38, 40), (226, 120, 44), nos=.045)
    for y in (-.21, .21):
        S.pudlo("Metal", (0, y, .062), (.055, .07, .032), sr, 0, False, k); S.rura("Metal", (-.085, y, .038), (.085, y, .038), .010, .010, sr, 8, k)
        kk = ("Deskorolka_KoloP" if y < 0 else "Deskorolka_KoloT", 0, 0)
        for x in (-.092, .092): kolo(kk, x, .03, .034, (244, 236, 214), (200, 200, 204), n=16)
    POJAZDY["Deskorolka"] = dict(ster=[0, 0, .1], koloP=[0, -.21, .036], koloT=[0, .21, .036], poklad=.105, dlon=[0, 0, 0], r=.03)


POJAZDY = {}
AUTA = []


# ------------------------------------------------------------------ zapis

def zapisz(plik):
    n = 0
    with open(plik, "wb") as f:
        zb = [(k, "", d) for k, d in S.d.items() if d[4]] + [(k, "K_", d) for k, d in K.d.items() if d[4]]
        f.write(struct.pack("<i", len(zb)))
        for k, pre, (w, no, uv, kol, ind) in zb:
            wzor = k[0].startswith(("Drzewo_", "Hulajnoga_", "Elektryczna_", "Deskorolka_", "Auto_"))
            nazwa = (k[0] if wzor else f"{pre}{k[0]}_{k[1]}_{k[2]}").encode(); f.write(struct.pack("<i", len(nazwa))); f.write(nazwa)
            w, no = np.array(w, np.float32), np.array(no, np.float32); ind = np.array(ind, np.int32); kol = np.array([(*q, 255) if len(q) == 3 else q for q in kol], np.uint8); uv = np.array(uv, np.float32)
            if pre:                                     # kolizje: same położenia, bez powtórzeń
                w, odw = np.unique(np.round(w, 3), axis=0, return_inverse=True); ind = odw.ravel()[ind].astype(np.int32); no = kol = uv = None
                t = ind.reshape(-1, 3); ind = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])].ravel()
            f.write(struct.pack("<iii", len(w), len(ind), 0 if pre else 2 if wzor else 1)); f.write(np.c_[-w[:, 0], w[:, 2], -w[:, 1]].astype(np.float32).tobytes())
            if not pre:
                f.write(np.c_[-no[:, 0], no[:, 2], -no[:, 1]].astype(np.float32).tobytes()); f.write(uv.tobytes() if wzor else b""); f.write(kol.tobytes())
            f.write(ind.tobytes()); n += len(ind) // 3
    print("ZAPIS trójkąty", n, "siatki", len(zb), "MB", round(Path(plik).stat().st_size / 1e6, 1))


def podglad():
    """Siatki do sceny Blendera i zapis .blend."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mat = {}
    for k, (w, _, _, kol, ind) in S.d.items():
        me = bpy.data.meshes.new("_".join(map(str, k))); t = np.array(ind).reshape(-1, 3); me.from_pydata(w, [], t.tolist())
        a = me.color_attributes.new("Kolor", "BYTE_COLOR", "POINT"); a.data.foreach_set("color_srgb", (np.array([(*q[:3], 255) for q in kol]) / 255).ravel())
        if k[0] == "Trawa": a.data.foreach_set("color_srgb", np.tile([.36, .47, .22, 1], len(w)))
        o = bpy.data.objects.new(me.name, me); bpy.context.scene.collection.objects.link(o)
        if k[0].startswith(("Drzewo_", "Hulajnoga_", "Elektryczna_", "Deskorolka_", "Auto_")): o.hide_render = True
    sc = bpy.context.scene; sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading; sh.color_type = "VERTEX"; sh.light = "FLAT"; sh.show_shadows = True
    bpy.ops.wm.save_as_mainfile(filepath=str(FOLDER / "dane" / "osiedle.blend"), compress=True)
    cam = bpy.data.objects.new("Kamera", bpy.data.cameras.new("Kamera")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_end = 3000
    c = sum(KADR, V((0, 0))) / 4; e = KADR[1] - KADR[0]; cam.data.type = "ORTHO"; cam.data.ortho_scale = 960; cam.location = (c.x, c.y, 500); cam.rotation_euler = (0, 0, math.atan2(e.y, e.x)); sc.render.resolution_x, sc.render.resolution_y = 1920, 1440
    sc.render.filepath = str(FOLDER / "dane" / "render_gora.png"); bpy.ops.render.render(write_still=True)
    cam.data.type = "PERSP"; cam.data.lens = 28; cam.location = (60, -330, 75); cam.rotation_euler = (math.radians(66), 0, math.radians(28)); sc.render.filepath = str(FOLDER / "dane" / "render_skos.png"); bpy.ops.render.render(write_still=True)


STARE_MIASTO = miasto.Budowniczy(D, S, K, dict(z_terenu=z_terenu, sciana=sciana, bryla=bryla, ciemniej=ciemniej, wneka=wneka, lawka=lawka, pasek=pasek, niska=niska, napisy=napisy, KAWALEK=KAWALEK, PODN=PODN))


def main():
    import time; t0 = time.time(); krok = lambda n: print("CZAS", n, round(time.time() - t0, 1))
    park = skatepark.Park(S, K, D["przes"], D["z_parku"] + PODN + .09, dict(latarnia=latarnia, lawka=lawka))
    zbuduj_grunt(); krok("grunt"); zbuduj_oznakowanie()
    for b in D["budynki"]: zbuduj_budynek(b)
    STARE_MIASTO.zbuduj(); krok("budynki"); zbuduj_szczegoly(); zbuduj_drzewa(); zbuduj_pojazdy(); park.zbuduj(); AUTA.extend(auta.zbuduj(S)); krok("szczegóły")
    zapisz(CEL / "osiedle.bytes")
    U = lambda x, y, z: [round(-x, 3), round(z, 3), round(-y, 3)]
    drz = []; r = random.Random(8)
    for x, y, rr, a, b, c in D["drzewa"] + park.drzewa():
        z = z_terenu(x, y) + (PODN if trawnik(x, y) else .02); iglak = b < 92 and c > b * .72 and a < b
        g = 4 if rr < 1.55 else 3 if iglak else 2 if r.random() < .16 else r.randrange(2); drz += [*U(x, y, z), rr, g, a, b, c]
    # Zasłonięte cieniem korony dostają kolor sąsiadów, więc rozjaśniaj w Unity; góra i jej drzewa są w starym modelu
    P = D["przes"]
    trasy = [[c for x, y in t for c in U(x, y, z_terenu(x, y))] for t in D["trasy"]]
    wej = [U(q.x, q.y, z_terenu(*q) + PODN) for q in wejscia]
    maska[max(0, int((SY0 - MASKA_Y0) * 2)):int((SY1 - MASKA_Y0) * 2), int((SX0 - MASKA_X0) * 2):int((SX1 - MASKA_X0) * 2)] = False
    for i in range(int((SX0 - MASKA_X0) * 2) + 2, int((SX1 - MASKA_X0) * 2) - 2):           # łąka wokół skateparku też ma źdźbła
        for j in range(int((SY1 - 172 - MASKA_Y0) * 2), int((SY1 - MASKA_Y0) * 2)): maska[j, i] = park.wolne(i / 2 + MASKA_X0 - P[0] + .25, j / 2 + MASKA_Y0 - P[1] + .25, .3)
    def start(nazwa, cel, rodzaje, kat):
        """Najbliższy punkt ulicy lub alei danego rodzaju; kat to kierunek wzdłuż tej drogi."""
        naj = min((((V(q) - V(cel)).length, q) for l in D["linie"] if l["rodzaj"] in rodzaje or "aleja" in rodzaje and l["aleja"] for q in l["p"]), key=lambda e: e[0])[1]
        return dict(nazwa=nazwa, p=U(*naj, z_terenu(*naj) + .3), kat=kat)
    na = lambda x, y: KADR[0] + (KADR[1] - KADR[0]) * x / 1920 + (KADR[3] - KADR[0]) * y / 1440          # piksele podglądu
    starty = [start("Aleja spacerowa", na(745, 640), ("aleja",), 356), start("Skwer z fontanną", na(455, 610), ("footway",), 327),
              start("Wieżowce przy al. Kobylińskiego", na(1010, 940), ("service", "living_street", "residential"), 272), start("Kościuszkowskie bloki, ul. Hermana", na(330, 645), ("living_street", "service", "residential"), 181)]
    starty[3]["nazwa"] = "Ulica Hermana"
    np.packbits(maska, axis=None, bitorder="little").tofile(CEL / "maska_trawy.bytes")
    (CEL / "osiedle.json").write_text(json.dumps(dict(
        przesuniecie=[-P[0], D["z_parku"] + PODN + .09, -P[1]], starty=starty, startyMiasta=[dict(nazwa=n, p=U(x, y, z), kat=round(k, 1)) for n, x, y, z, k in STARE_MIASTO.starty()], woda=D["miasto"]["woda"], drzewa=drz, trasy=[dict(p=t) for t in trasy], napisy=[dict(t=n["t"], t2=n["t2"], p=U(*n["p"]), n=[-n["n"][0], 0, -n["n"][1]], typ=n["typ"], s=n["s"]) for n in napisy],
        parking=[round(v, 3) for x, y, z, c, s, typ, *kol in PARKING for v in (*U(x, y, z), math.degrees(math.atan2(-c, -s)), typ, *kol)], auta=AUTA,
        cisza=[c for q in D["cmentarz"]["p"] for c in (round(-q[0], 2), round(-q[1], 2))],
        ruchome=[dict(rodzaj=q["rodzaj"], p=U(*q["p"]), kat=round(180 - math.degrees(q["kat"]), 1), r=q["r"]) for q in ogrodek.RUCHOME],
        boiska=[dict(noga=b["noga"], p=U(*b["p"]), os=[-b["t"][0], -b["t"][1]], a=b["a"], b=b["b"]) for b in BOISKA],
        wejscia=[c for w in wej for c in w], klatki=[round(v, 3) for x, y, z, nx, ny, pi, h in KLATKI for v in (*U(x, y, z), -nx, -ny, pi, h)], maskaX=MASKA_X0, maskaY=MASKA_Y0, maskaN=MASKA_N, terenX=T["x0"], terenY=T["y0"], terenKrok=T["krok"], terenNx=T["nx"], terenNy=T["ny"], terenZ=T["z"],
        pojazdy=[dict(nazwa=k, ster=U(*v["ster"]), koloP=U(*v["koloP"]), koloT=U(*v["koloT"]), poklad=v["poklad"], dlon=[v["dlon"][0], v["dlon"][2], -v["dlon"][1]], r=v["r"]) for k, v in POJAZDY.items()]), ensure_ascii=False), encoding="utf-8")
    (FOLDER.parent / "Logi").mkdir(exist_ok=True); (FOLDER.parent / "Logi/balkony.csv").write_text("\n".join(",".join(f"{v:.3f}" for v in q) for q in BALKONY))
    print("BALKONY", len(BALKONY), "NAPISY", len(napisy), "DRZEWA", len(drz) // 8, "WEJSCIA", len(wejscia), "KLATKI", len(KLATKI)); krok("zapis")
    if "--bez-podgladu" not in sys.argv: podglad(); krok("podgląd")


main()
