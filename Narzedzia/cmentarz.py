"""Cmentarz „Stary” przy al. Kobylińskiego: mur z bramami, kwatery z nagrobkami i drzewa.

Obrys, alejki i bramy pochodzą z OSM, układ kwater i drzewa z ortofotomapy. Nagrobki są wzorcowe, bez nazwisk.
Moduł nie używa mathutils, bo czyta go też zycie.py.
"""
import math
import random

ZACHOD = (-792, -575, -480, -285)                        # dodatkowy obszar mapy rysowany ze szczegółami: x0, y0, x1, y1
# Drzewa odczytane ze zdjęcia: piksele podglądu i promień korony w metrach
DRZEWA_PX = [(495, 68, 2), (470, 115, 2.2), (545, 135, 4), (612, 110, 3), (575, 175, 4.2), (596, 75, 2), (655, 85, 3), (650, 185, 3.8), (690, 135, 3.4), (730, 180, 4.4), (728, 212, 3.4), (730, 95, 2.8), (760, 100, 2), (782, 127, 2.8), (810, 105, 3),
             (540, 240, 3.2), (510, 235, 3), (435, 190, 2.6), (430, 220, 2.4), (620, 245, 3.2), (682, 290, 3.8), (715, 245, 3.2), (740, 268, 2.4), (755, 235, 2), (800, 232, 2.6), (825, 260, 3.8), (790, 290, 2.8), (763, 310, 3.2), (580, 330, 3.2), (605, 347, 2.6),
             (630, 350, 2.8), (523, 350, 2.2), (580, 377, 2.4), (490, 380, 3.6), (515, 400, 4), (540, 385, 2.6), (500, 415, 3), (455, 432, 3), (505, 462, 4), (548, 443, 3.4), (572, 410, 2), (610, 420, 3), (625, 450, 2.8), (680, 435, 3.6), (710, 465, 2.8),
             (715, 355, 2.4), (715, 400, 2.2), (775, 410, 3), (768, 450, 2.6), (660, 490, 2.8), (568, 480, 2), (560, 525, 3.6), (612, 560, 2.6), (548, 580, 2.4), (590, 463, 2), (680, 370, 3), (422, 515, 3), (462, 527, 3.4), (435, 565, 3),
             (540, 625, 3.2), (485, 640, 4), (500, 675, 3.8), (640, 670, 3.4), (700, 655, 4.2), (725, 630, 3.6), (630, 800, 3.4), (845, 115, 2.2), (850, 215, 3.8), (880, 172, 2.6)]
GRANICA_PX = [(380, 510), (490, 568), (655, 645), (900, 560)]          # na południe od tej linii jest trawa bez grobów
KAMIEN = [(64, 66, 72), (92, 94, 98), (142, 140, 136), (176, 172, 164), (112, 72, 62), (78, 84, 80), (156, 148, 136), (52, 54, 58)]
KWIATY = [(214, 60, 70), (236, 196, 70), (240, 236, 226), (206, 110, 170), (226, 130, 60)]
MUR, CZAPKA, ZELAZO = (250, 240, 220), (196, 190, 178), (46, 50, 52)


def wewn(p, w):
    t = False
    for i in range(len(w)):
        a, b = w[i], w[i - 1]
        if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1]) + a[0]: t = not t
    return t


def w_zachodzie(p): return ZACHOD[0] < p[0] < ZACHOD[2] and ZACHOD[1] < p[1] < ZACHOD[3]


def odleglosc(p, a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]; u = min(1, max(0, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / max(1e-9, dx * dx + dy * dy)))
    return math.hypot(p[0] - a[0] - u * dx, p[1] - a[1] - u * dy)


def alejki(D):
    o = D["cmentarz"]["p"]
    return [(a, b, l["s"]) for l in D["linie"] for a, b in zip(l["p"], l["p"][1:]) if wewn(a, o) or wewn(b, o)]


def przygotuj(D, WAGA, WYGLAD):
    """Żwirowy grunt pod kwaterami; płot z OSM zastępuje mur."""
    o = D["cmentarz"]["p"]; WAGA["kwatery"] = 79.5; WYGLAD["kwatery"] = ("Ziemia", (152, 145, 130))
    g = D["cmentarz"]["granica"]; D["sciany"].append(["kwatery", przytnij(o, g)]); naroznik = o[0]
    D["ploty"] = [l for l in D["ploty"] if min(math.dist(q, naroznik) for q in l["p"]) > .5 or len(l["p"]) < 20]
    al = alejki(D); D["drzewa"] = [t for t in D["drzewa"] if not wewn(t[:2], o) or all(odleglosc(t, a, b) > s / 2 + .9 for a, b, s in al)]
    D["drzewa"] = [t for t in D["drzewa"] if math.dist(t[:2], D["cmentarz"]["brama"]) > 7]      # pnie nie stoją na alejkach ani przed bramą


def przytnij(o, g):
    """Część obrysu na północ od granicy (obie linie są proste w poprzek cmentarza)."""
    w = []
    def nad(p): return p[1] - linia(g, p[0])
    for a, b in zip(o, o[1:] + o[:1]):
        if nad(a) >= 0: w.append(list(a))
        if nad(a) * nad(b) < 0:
            u, v = 0, 1
            for _ in range(30):
                s = (u + v) / 2; q = (a[0] + (b[0] - a[0]) * s, a[1] + (b[1] - a[1]) * s)
                if nad(q) * nad(a) > 0: u = s
                else: v = s
            w.append([a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u])
            # Granica łamie się w środku, więc przy pierwszym przecięciu dochodzą jej punkty
            if nad(a) >= 0: w += [list(q) for q in (g[1:-1] if g[1][0] > w[-1][0] and w[-1][0] < g[-2][0] else g[1:-1][::-1]) if wewn(q, o)]
    return w


def linia(g, x):
    for a, b in zip(g, g[1:]):
        if x <= b[0]: return a[1] + (b[1] - a[1]) * (x - a[0]) / (b[0] - a[0])
    return g[-1][1]


def zbuduj(S, K, bryla, lawka, z_terenu, napisy, PODN, D):
    los = random.Random(1843); o = D["cmentarz"]["p"]; Z = lambda x, y: z_terenu(x, y) + PODN
    glowna = D["cmentarz"]["brama"]; boczne = D["cmentarz"]["boczne"]; al = alejki(D)

    def nagrobek(x, y, kat):
        """Płyta wzdłuż osi Y nagrobka, tablica albo krzyż u góry."""
        z = Z(x, y) - .04; c, s = math.cos(kat), math.sin(kat); P = lambda a, b: (x + c * a - s * b, y + s * a + c * b)
        kam = los.choice(KAMIEN); jas = los.uniform(.88, 1.12); kam = tuple(min(255, int(v * jas)) for v in kam); mat = "Lakier" if los.random() < .5 else "Beton"; w, l, h = los.uniform(.86, 1.02), los.uniform(1.75, 2.05), los.uniform(.2, .38)
        S.pudlo("Beton", (x, y, z), (w + .1, l + .1, h * .6), tuple(int(v * .8 + 30) for v in kam), kat); S.pudlo(mat, (x, y, z + h * .6), (w - .06, l - .1, h * .4 + .04), kam, kat); gl = P(0, l / 2 - .12); t = los.random(); wt = los.uniform(.75, 1.15)
        if t < .68:
            S.pudlo(mat, (*gl, z + h), (w * los.uniform(.7, .95), .13, wt), kam, kat)
            if t < .3: S.pudlo("Beton", (*gl, z + h + wt), (.05, .05, .32), kam, kat); S.pudlo("Beton", (*gl, z + h + wt + .17), (.2, .05, .05), kam, kat)
        else:
            km, kk = ("Metal", ZELAZO) if t > .9 else ("Beton", kam); S.pudlo(km, (*gl, z + h), (.12, .1, 1.3), kk, kat); S.pudlo(km, (*gl, z + h + .82), (.62, .1, .12), kk, kat); wt = 1.3
        K.pudlo("Kolizja", (x, y, z), (w, l, h + .05), (0, 0, 0), kat); K.pudlo("Kolizja", (*gl, z + h), (w * .7, .14, wt), (0, 0, 0), kat)
        for _ in range(los.choice((0, 0, 1, 1, 2))):
            q = P(los.uniform(-.3, .3), los.uniform(-.1, .55)); S.pudlo("Lakier", (*q, z + h + .03), (.09, .09, .17), los.choice(((196, 40, 36), (196, 40, 36), (220, 168, 60), (230, 230, 224))), kat); S.pudlo("Metal", (*q, z + h + .2), (.1, .1, .03), (200, 170, 90), kat)
        if los.random() < .32:
            q = P(los.uniform(-.2, .2), los.uniform(.15, .5)); S.pudlo("Lakier", (*q, z + h + .03), (.2, .16, .1), (70, 92, 58), kat + .4); S.pudlo("Lakier", (*q, z + h + .13), (.26, .2, .1), los.choice(KWIATY), kat + .9)

    # Rzędy grobów równolegle do głównej alei; alejki, drzewa i mur zostają wolne
    d = D["cmentarz"]["kierunek"]; kat = math.atan2(d[1], d[0]); u, v = (math.cos(kat), math.sin(kat)), (-math.sin(kat), math.cos(kat)); ile = 0
    pnie = [t for t in D["drzewa"] if wewn(t[:2], o)]; brzeg = list(zip(o, o[1:] + o[:1])); sx, sy = glowna
    for i in range(-50, 50):
        for j in range(-12, 130):
            a, b = -j * 1.55, i * 3.25 + 1.6; x, y = sx + u[0] * a + v[0] * b + los.uniform(-.06, .06), sy + u[1] * a + v[1] * b + los.uniform(-.06, .06); q = (x, y)
            if not wewn(q, o) or y < linia(D["cmentarz"]["granica"], x) + 1.5 or los.random() < .06: continue
            if min(odleglosc(q, *k) for k in brzeg) < 1.9 or any(odleglosc(q, e, f) < s / 2 + 1.05 for e, f, s in al) or any(math.dist(q, t[:2]) < 1.35 for t in pnie): continue
            nagrobek(x, y, kat); ile += 1

    # Mur z czapką; przy głównej bramie przerwa, boczne bramy są zamknięte
    def w_bramie(c): return math.dist(c, glowna) < 2.6 or any(math.dist(c, g) < 2 for g in boczne)
    for a, b in brzeg:
        l = math.dist(a, b); n = max(1, round(l / 1.2)); k = math.atan2(b[1] - a[1], b[0] - a[0])
        for i in range(n):
            c = (a[0] + (b[0] - a[0]) * (i + .5) / n, a[1] + (b[1] - a[1]) * (i + .5) / n)
            if w_bramie(c): continue
            z = Z(*c); S.pudlo("Beton", (*c, z - .4), (l / n + .04, .26, 2.3), MUR, k); S.pudlo("Beton", (*c, z + 1.9), (l / n + .04, .38, .09), CZAPKA, k); K.pudlo("Kolizja", (*c, z - .4), (l / n + .04, .3, 2.4), (0, 0, 0), k)

    def brama(g, pol, otwarta):
        a, b = min(brzeg, key=lambda e: odleglosc(g, *e)); k = math.atan2(b[1] - a[1], b[0] - a[0]); t = (math.cos(k), math.sin(k)); z = Z(*g); sr = (sum(q[0] for q in o) / len(o), sum(q[1] for q in o) / len(o)); n = (-t[1], t[0])
        if n[0] * (sr[0] - g[0]) + n[1] * (sr[1] - g[1]) < 0: n = (-n[0], -n[1])      # do środka cmentarza
        for zn in (-1, 1):
            p = (g[0] + t[0] * pol * zn, g[1] + t[1] * pol * zn); bryla("Beton", (*p, z - .3), (.55, .55, 2.9), MUR, k); S.pudlo("Beton", (*p, z + 2.6), (.7, .7, .12), CZAPKA, k); S.pudlo("Beton", (*p, z + 2.72), (.4, .4, .14), CZAPKA, k)
            os_ = n if otwarta else (-t[0] * zn, -t[1] * zn); ks = math.atan2(os_[1], os_[0]); dl = pol - .32; h = (p[0] - t[0] * zn * .3, p[1] - t[1] * zn * .3)
            for i in range(int(dl / .16) + 1): q = (h[0] + os_[0] * (i * .16 + .05), h[1] + os_[1] * (i * .16 + .05)); S.pudlo("Metal", (*q, z + .08), (.025, .025, 1.75 + .2 * math.sin(math.pi * i * .16 / dl)), ZELAZO, ks)
            m = (h[0] + os_[0] * dl / 2, h[1] + os_[1] * dl / 2)
            for w in (.15, .95, 1.7): S.pudlo("Metal", (*m, z + w), (dl, .05, .05), ZELAZO, ks)
            K.pudlo("Kolizja", (*m, z), (dl, .08, 1.9), (0, 0, 0), ks)
        return z, t, n, p
    z, t, n, p = brama(glowna, 2.75, True); q = (p[0] + t[0] * 1.9 - n[0] * .32, p[1] + t[1] * 1.9 - n[1] * .32); napisy.append(dict(t="Cmentarz Stary", t2="", p=[*q, z + 1.45], n=[-n[0], -n[1]], typ=0, s=2.2))
    for g in boczne: brama(g, 2.1, False)
    for a in (18, 62, 105, 138):                         # ławki przy alei głównej
        lawka(sx - u[0] * a + v[0] * 2.75, sy - u[1] * a + v[1] * 2.75, kat)
    print("CMENTARZ groby", ile, "drzewa", len(pnie))
