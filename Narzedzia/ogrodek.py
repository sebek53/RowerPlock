"""Ogródek jordanowski między ulicami Hermana i Krzywoustego: nawierzchnie, sprzęty i ogrodzenie odrysowane z ortofotomapy.

Położenia są podane w pikselach wycinka ortofotomapy (10 cm na piksel), M() zamienia je na metry mapy.
Huśtawki, karuzele i trampoliny ruszają się w grze, więc tu trafiają tylko na listę RUCHOME.
"""
import math

import numpy as np
from mathutils import Vector as V

OBRYS_PX = [(243, 150), (151, 549), (421, 607), (389, 752), (1096, 925), (1198, 516), (528, 347), (556, 229)]
OBRYS = [(-402.9, -150.4), (-403.2, -191.4), (-375.6, -191.3), (-375.6, -206.0), (-302.9, -207.7), (-301.8, -165.7), (-370.7, -163.4), (-370.5, -151.3)]
_A = np.linalg.lstsq(np.array([(*p, 1) for p in OBRYS_PX], float), np.array(OBRYS), rcond=None)[0]
SRODEK = V((-352, -183))
RUCHOME = []                                            # słowniki: rodzaj, p, kat, r

CZERWONY, NIEBIESKI, ZIELONY, ZOLTY, MIETOWY, FIOLET, SZARY = (168, 62, 50), (52, 128, 186), (78, 150, 112), (226, 206, 128), (150, 200, 176), (132, 124, 176), (176, 178, 180)
DREWNO, STAL = (172, 122, 72), (150, 154, 158)


def M(x, y): return V(tuple(np.array((x, y, 1.0)) @ _A))


def prostokat(x, y, sz, wy):
    c = M(x, y); a, b = sz / 20, wy / 20
    return [(c.x - a, c.y - b), (c.x + a, c.y - b), (c.x + a, c.y + b), (c.x - a, c.y + b)]


def kolo(x, y, r, n=20):
    c = M(x, y); return [(c.x + r / 10 * math.cos(math.tau * i / n), c.y + r / 10 * math.sin(math.tau * i / n)) for i in range(n)]


def sciezka(szer, *punkty):
    """Odcinki ścieżki jako prostokąty z lekkim zapasem na złączeniach."""
    p = [M(*q) for q in punkty]; w = []
    for a, b in zip(p, p[1:]):
        t = (b - a).normalized(); n = V((-t.y, t.x)) * szer / 2; a, b = a - t * szer / 2, b + t * szer / 2
        w.append([tuple(a - n), tuple(b - n), tuple(b + n), tuple(a + n)])
    return w


NAWIERZCHNIE = {
    "czerwona": (CZERWONY, [prostokat(360, 228, 85, 55), prostokat(592, 722, 130, 80), prostokat(900, 622, 72, 105), prostokat(1118, 662, 70, 62), prostokat(1030, 600, 70, 50)]),
    "niebieska": (NIEBIESKI, [prostokat(1005, 727, 88, 84)]), "fioletowa": (FIOLET, [prostokat(497, 512, 105, 85)]),
    "zolta": (ZOLTY, [prostokat(540, 660, 52, 60)]), "mietowa": (MIETOWY, [prostokat(868, 768, 72, 95), prostokat(400, 372, 34, 50)]), "stalowa": ((128, 146, 176), [prostokat(740, 800, 290, 26)]),
}
KOLKA = {"niebieskie": (NIEBIESKI, [kolo(520, 577, 27), kolo(555, 727, 11), kolo(858, 758, 15)]), "zielone": (ZIELONY, [kolo(620, 710, 11), kolo(664, 742, 9)]),
         "czerwone": (CZERWONY, [kolo(540, 660, 13), kolo(887, 738, 15), kolo(992, 722, 15)]), "zolte": (ZOLTY, [kolo(872, 794, 14), kolo(1022, 736, 14)])}
SCIEZKI = [q for s in (sciezka(5, (265, 175), (205, 420)), sciezka(4, (215, 385), (430, 430)), sciezka(6, (350, 375), (335, 440)), sciezka(3, (405, 430), (395, 500), (500, 560)), sciezka(3, (565, 440), (520, 560), (465, 765)),
                       sciezka(3.2, (490, 410), (610, 440)), sciezka(3.2, (510, 255), (490, 410)), sciezka(2.2, (985, 560), (985, 660), (945, 800)), sciezka(2, (560, 560), (700, 640), (850, 700), (945, 700)), sciezka(2.2, (985, 620), (1175, 660)), sciezka(3.4, (1005, 860), (1040, 790)), sciezka(4.5, (500, 705), (535, 712)))
           for q in s]
BRAMY = [M(283, 160), M(530, 222), M(468, 770), M(1172, 640)]


def _w(p, w):
    return sum((a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1]) + a[0] for a, b in zip(w, w[1:] + w[:1])) % 2 == 1


def przygotuj(D, WAGA, WYGLAD):
    """Podmienia grunt w ogródku i usuwa auta, za które ortofotomapa wzięła sprzęty."""
    WAGA.update(guma=87.4, kolko=87.8, piasek=87.2); WYGLAD["piasek"] = ("Ziemia", (238, 218, 168))
    D["sciany"] = [s for s in D["sciany"] if not _w([sum(q[i] for q in s[1]) / len(s[1]) for i in (0, 1)], OBRYS)]
    for rodz, zb in (("guma", NAWIERZCHNIE), ("kolko", KOLKA)):
        for n, (kolor, pola) in zb.items():
            D["barwy"][f"{rodz}_{n}"] = list(kolor); D["sciany"] += [[f"{rodz}_{n}", [list(q) for q in p]] for p in pola]
    D["sciany"] += [["chodnik", [list(q) for q in p]] for p in SCIEZKI] + [["piasek", [list(q) for q in p]] for p in (prostokat(445, 665, 62, 100), prostokat(352, 370, 42, 42))]
    D["auta"] = [a for a in D["auta"] if not _w(a[:2], OBRYS)]
    twarde = [p for _, pola in NAWIERZCHNIE.values() for p in pola] + SCIEZKI
    D["drzewa"] = [d for d in D["drzewa"] if not (_w(d[:2], OBRYS) and any(_w((d[0] + a, d[1] + b), p) for p in twarde for a, b in ((0, 0), (.6, 0), (-.6, 0), (0, .6), (0, -.6))))]


def zbuduj(S, K, bryla, lawka, z_terenu, napisy, PODN):
    Z = lambda p: z_terenu(p.x, p.y) + PODN
    rura = lambda a, b, r, kol, n=8, mat="Metal": S.rura(mat, tuple(a), tuple(b), r, r, kol, n)

    def slup(p, h, kol, r=.05):
        rura((p.x, p.y, Z(p) - .1), (p.x, p.y, Z(p) + h), r, kol); K.pudlo("Kolizja", (p.x, p.y, Z(p)), (2 * r, 2 * r, h), (0, 0, 0))

    def hustawki(c, ile, kol):
        """Rama ze skośnymi nogami; siedziska zawiesza gra."""
        z = Z(c); l = ile * .95 + .35; h = 2.45
        for zn in (-1, 1):
            g = V((c.x + zn * l / 2, c.y, z + h))
            for w in (-.95, .95): rura((c.x + zn * (l / 2 + .15), c.y + w, z - .05), g, .05, kol); K.pudlo("Kolizja", (c.x + zn * (l / 2 + .1), c.y + w * .8, z), (.12, .3, 1.5), (0, 0, 0))
        rura((c.x - l / 2, c.y, z + h), (c.x + l / 2, c.y, z + h), .055, kol)
        for i in range(ile): RUCHOME.append(dict(rodzaj="hustawka", p=[c.x + (i - (ile - 1) / 2) * 1.0, c.y, z + h], kat=0, r=1.9))

    def bujak(c, kol, glowa):
        """Zwierzak na sprężynie."""
        z = Z(c); p = [(c.x + .11 * math.cos(i * .8), c.y + .11 * math.sin(i * .8), z + i * .011) for i in range(38)]
        for a, b in zip(p, p[1:]): rura(a, b, .014, (60, 62, 66), 4)
        for w in (-.13, .13): S.pudlo("Lakier", (c.x, c.y + w, z + .40), (.95, .03, .34), kol, 0, False); S.pudlo("Lakier", (c.x + .42, c.y + w, z + .60), (.30, .03, .34), glowa, 0, False)
        S.pudlo("Lakier", (c.x - .1, c.y, z + .62), (.34, .28, .05), (40, 42, 46), 0, False); rura((c.x + .28, c.y - .26, z + .86), (c.x + .28, c.y + .26, z + .86), .02, (230, 200, 60), 6); K.pudlo("Kolizja", (c.x, c.y, z), (.9, .3, .7), (0, 0, 0))

    def piramida(c, r, h, kol):
        """Linarium: maszt i siatka z lin. W grze można wejść na sam szczyt, kolizja to drobne stopnie."""
        z = Z(c); g = V((c.x, c.y, z + h)); rura((c.x, c.y, z), (c.x, c.y, z + h + .12), .07, STAL); n = 8; pkt = lambda i, u: V((c.x + r * (1 - u) * math.cos(math.tau * i / n), c.y + r * (1 - u) * math.sin(math.tau * i / n), z + .12 + (h - .12) * u))
        for i in range(n):
            rura(pkt(i, 0), g, .018, kol, 5); q = pkt(i, 0); S.pudlo("Metal", (q.x, q.y, z - .05), (.14, .14, .18), STAL)
            for j in range(11): u = j / 12; rura(pkt(i, u), pkt(i + 1, u), .013, kol, 4)
        st = int(h / .28)
        for i in range(st): b = 1.75 * r * (1 - (i + .6) / (st + .6)); K.pudlo("Kolizja", (c.x, c.y, z + i * .28), (b, b, .28), (0, 0, 0)); K.pudlo("Kolizja", (c.x, c.y, z + i * .28), (b * .8, b * .8, .28), (0, 0, 0), math.pi / 4)

    def zamek(c, dach):
        """Dwie wieże z mostkiem, schodami i zjeżdżalnią."""
        z = Z(c); w = 1.5; wy = 1.5; A, B = c + V((-1.7, 0)), c + V((1.7, 0))
        for q, kol in ((A, dach), (B, (66, 150, 84))):
            bryla("Drewno", (q.x, q.y, z + wy - .1), (w, w, .1), DREWNO)
            for a in (-.7, .7):
                for b in (-.7, .7): bryla("Drewno", (q.x + a, q.y + b, z), (.1, .1, 3.5), DREWNO)
            S.pudlo("Drewno", (q.x, q.y - .7, z + wy), (w, .05, .7), (212, 168, 60), 0, False); K.pudlo("Kolizja", (q.x, q.y - .7, z + wy), (w, .08, .8), (0, 0, 0))
            r = [(q.x + a, q.y + b, z + 3.4) for a, b in ((-.95, -.95), (.95, -.95), (.95, .95), (-.95, .95))]; t = (q.x, q.y, z + 4.3)
            for a, b in zip(r, r[1:] + r[:1]): S.wielokat("Lakier", [a, b, t], kol); S.wielokat("Lakier", [b, a, (t[0], t[1], t[2] - .05)], (200, 190, 170))
        for i in range(8): S.pudlo("Drewno", (c.x - .85 + i * .243, c.y, z + wy - .08), (.21, 1, .06), DREWNO, 0, False)
        K.pudlo("Kolizja", (c.x, c.y, z + wy - .1), (2, 1, .1), (0, 0, 0))
        for b in (-.5, .5): rura((c.x - .95, c.y + b, z + wy + .75), (c.x + .95, c.y + b, z + wy + .75), .03, CZERWONY); K.pudlo("Kolizja", (c.x, c.y + b, z + wy), (1.9, .06, .8), (0, 0, 0))
        for i in range(6): bryla("Drewno", (A.x - .9 - (5 - i) * .3, A.y, z + i * .25), (.32, 1.1, .06 if i else .25), DREWNO); K.pudlo("Kolizja", (A.x - .9 - (5 - i) * .3, A.y, z), (.3, 1.1, .25 * (i + 1)), (0, 0, 0))
        # Zjeżdżalnia: rynna z burtami
        a, b = B.x + .75, B.x + 3.3
        for y0, y1, h0, h1, kol in ((-.32, .32, 0, 0, (60, 130, 200)), (-.34, -.32, .22, 0, (230, 180, 40)), (.32, .34, 0, .22, (230, 180, 40))):
            p = [(a, B.y + y0, z + wy + h0), (b, B.y + y0, z + .2 + h0), (b, B.y + y1, z + .2 + h1), (a, B.y + y1, z + wy + h1)]; S.wielokat("Lakier", p, kol); S.wielokat("Lakier", p[::-1], kol); K.wielokat("Kolizja", p, (0, 0, 0)); K.wielokat("Kolizja", p[::-1], (0, 0, 0))

    def stol(c, ping):
        z = Z(c)
        if ping:
            bryla("Beton", (c.x, c.y, z + .70), (2.74, 1.52, .07), (120, 150, 140)); S.pudlo("Metal", (c.x, c.y, z + .77), (.02, 1.6, .15), (226, 228, 230))
            for u in (-.8, .8): bryla("Beton", (c.x + u, c.y, z), (.2, 1, .70), (176, 174, 168))
            return
        bryla("Beton", (c.x, c.y, z), (.3, .3, .72), (176, 174, 168)); bryla("Beton", (c.x, c.y, z + .72), (.95, .95, .06), (196, 194, 188))
        for i in range(4):
            for j in range(4):
                if (i + j) % 2: S.pudlo("Farba", (c.x - .24 + i * .16, c.y - .24 + j * .16, z + .78), (.155, .155, .004), (40, 42, 46))

    hustawki(M(900, 600), 2, CZERWONY); hustawki(M(900, 650), 2, (240, 190, 50))
    for x, y, a, b in ((335, 222, (226, 130, 40), (250, 200, 60)), (366, 236, (70, 150, 210), (230, 240, 245)), (388, 222, (96, 170, 80), (240, 220, 90)), (570, 742, (200, 70, 120), (250, 210, 220))): bujak(M(x, y), a, b)
    piramida(M(868, 768), 3.1, 3.9, (40, 90, 170)); piramida(M(498, 510), 2.2, 2.8, CZERWONY); zamek(M(1003, 727), (196, 58, 46))
    for x, y, r in ((520, 577, 1.35), (1120, 660, 1.5)): c = M(x, y); RUCHOME.append(dict(rodzaj="karuzela", p=[c.x, c.y, Z(c)], kat=0, r=r))
    for x, y, r in ((540, 660, 1.35), (620, 710, 1.1), (555, 727, 1.1)): c = M(x, y); RUCHOME.append(dict(rodzaj="trampolina", p=[c.x, c.y, Z(c)], kat=0, r=r))
    stol(M(518, 712), True); stol(M(1033, 815), False); stol(M(445, 610), False)
    for x, y, k in ((348, 340, 0), (378, 347, 0), (292, 410, 0), (372, 432, math.pi), (1028, 780, 0), (1052, 783, 0), (480, 615, math.pi), (700, 772, 0), (1150, 780, math.pi / 2), (590, 640, 0)): c = M(x, y); lawka(c.x, c.y, k)
    # Piaskownica z burtami
    c = M(352, 370); z = Z(c)
    for a, b, l, s in ((0, -2.1, 4.35, .22), (0, 2.1, 4.35, .22), (-2.1, 0, .22, 4), (2.1, 0, .22, 4)): bryla("Drewno", (c.x + a, c.y + b, z), (l, s, .28), DREWNO)
    # Równoważnia i słupki do skakania wzdłuż stalowego pasa
    for i in range(9): c = M(610 + i * 16, 772 + i * 4); h = .18 + .12 * (i % 3); S.rura("Drewno", (c.x, c.y, Z(c)), (c.x, c.y, Z(c) + h), .16, .16, DREWNO, 10); S.pudlo("Drewno", (c.x, c.y, Z(c) + h - .03), (.24, .24, .035), DREWNO); K.pudlo("Kolizja", (c.x, c.y, Z(c)), (.3, .3, h), (0, 0, 0))
    c = M(800, 812); bryla("Drewno", (c.x, c.y, Z(c) + .28), (4.5, .16, .12), DREWNO); [bryla("Drewno", (c.x + u, c.y, Z(c)), (.14, .3, .28), DREWNO) for u in (-1.9, 1.9)]
    # Pergola wzdłuż ścieżki, porośnięta zielenią
    a, b = M(972, 570), M(912, 825); d = (b - a).normalized(); n = V((-d.y, d.x)); kat = math.atan2(d.y, d.x); ile = 10
    for i in range(ile + 1):
        q = a.lerp(b, i / ile); [slup(q + n * zn * .9, 2.5, (226, 222, 210), .07) for zn in (-1, 1)]; S.pudlo("Drewno", (q.x, q.y, Z(q) + 2.55), (.1, 2.4, .12), DREWNO, kat, False)
        if i % 3 == 1: S.pudlo("Zywoplot", (q.x, q.y, Z(q) + 2.62), (2.4, 2.1, .28), (88, 128, 56), kat, False); e = q + n * .9; S.pudlo("Zywoplot", (e.x, e.y, Z(e)), (.7, .3, 2.6), (88, 128, 56), kat, False)
    for zn in (-1, 1): p, q = a + n * zn * .9, b + n * zn * .9; rura((p.x, p.y, Z(p) + 2.5), (q.x, q.y, Z(q) + 2.5), .05, DREWNO, 6, "Drewno")
    # Kolorowe ogrodzenie z przerwami na furtki
    barwy = (CZERWONY, (230, 180, 50), NIEBIESKI, (80, 160, 90)); nr = 0; obr = [V(p) for p in OBRYS]
    for a, b in zip(obr, obr[1:] + obr[:1]):
        ile = max(1, round((b - a).length / 2)); kat = math.atan2(b.y - a.y, b.x - a.x)
        for i in range(ile):
            p, q = a.lerp(b, i / ile), a.lerp(b, (i + 1) / ile); c = (p + q) / 2; nr += 1
            if min((c - g).length for g in BRAMY) < 2.3: continue
            z = Z(c) - PODN; S.pudlo("Metal", (p.x, p.y, z), (.07, .07, 1.25), barwy[nr % 4], kat); K.pudlo("Kolizja", (c.x, c.y, z), ((q - p).length, .1, 1.2), (0, 0, 0), kat)
            for h in (.2, 1.0): S.pudlo("Metal", (c.x, c.y, z + h), ((q - p).length, .03, .05), (90, 96, 100), kat, False)
            for u in range(1, 10): e = p.lerp(q, u / 10); S.pudlo("Metal", (e.x, e.y, z + .1), (.07, .02, 1.02 + .08 * (u % 2)), barwy[nr % 4], kat, False)
    # Tablice z nazwą przy furtkach
    for g, n in ((BRAMY[0], V((0, 1))), (BRAMY[2], V((0, -1)))):
        t = V((1, 0)); z = Z(g)
        for zn in (-1, 1): slup(g + t * zn * 2, 3.1, CZERWONY, .07)
        S.pudlo("Lakier", (g.x, g.y, z + 2.45), (4.2, .08, .75), (238, 196, 60), 0, False)
        for zn in (-1, 1): napisy.append(dict(t="Ogródek Jordanowski", t2="", p=[g.x, g.y + zn * .07, z + 2.82], n=[0, zn], typ=2, s=3.8))
    print("OGRODEK sprzęty ruchome", len(RUCHOME))
