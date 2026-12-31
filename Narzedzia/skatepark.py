"""Nowa część skateparku dla osiedle.py: bowl, street, halfpipe, pumptrack, hopy i zieleń na dawnym pustym polu.

Współrzędne są lokalne, takie same jak w starym modelu skateparku: płyta zajmuje x -5..45, y -131..-83,
a zero wysokości to jej powierzchnia. Trawnik leży 9 cm niżej. W Unity: x = -x, z = -y.
"""
import math
import random

import numpy as np
from mathutils import Vector as V
from mathutils.geometry import delaunay_2d_cdt

TRAWNIK = -.09
PLYTY = [(-55, -131, -4.99, -83), (45.0, -106, 66, -83)]     # nowe betonowe płyty: x0, y0, x1, y1
DROGA = [(26, -130), (26, -171), (25.8, -184), (19.9, -191.6), (15, -198.3), (9, -206), (3, -218), (0, -226), (0, -240), (2, -252)]
BETON, BETON_BOWL, SKLEJKA, STAL = (166, 165, 162), (176, 184, 190), (206, 164, 112), (176, 182, 188)

# Bowl: trzy połączone niecki (środek, promień, głębokość) i promień łuku ściany
NIECKI = [((-42, -113), 6.3, 2.4), ((-32, -107), 5.5, 1.0), ((-41, -101), 5.5, 1.7)]
LUK = 2.8


def gladko(t):
    t = min(1, max(0, t)); return t * t * (3 - 2 * t)


# ------------------------------------------------------------------ kształt bowla

def _sdf(x, y):
    """Odległość od krawędzi: ujemna w środku; niecki łączą się płynnie."""
    k = 5.0; return -k / 2.2 * math.log(sum(math.exp(-(math.hypot(x - c[0], y - c[1]) - r) * 2.2 / k) for c, r, _ in NIECKI))


def _dno(x, y):
    w = [math.exp(-((x - c[0]) ** 2 + (y - c[1]) ** 2) / 18) + 1e-9 for c, _, _ in NIECKI]
    return sum(a * n[2] for a, n in zip(w, NIECKI)) / sum(w)


def _obrys(n=120):
    """Punkty krawędzi w równych odstępach, przeciwnie do wskazówek zegara."""
    sx, sy = (sum(c[i] for c, _, _ in NIECKI) / 3 for i in (0, 1)); p = []
    for i in range(720):
        a = math.tau * i / 720; lo, hi = 0, 30
        for _ in range(40):
            m = (lo + hi) / 2
            if _sdf(sx + m * math.cos(a), sy + m * math.sin(a)) < 0: lo = m
            else: hi = m
        p.append((sx + lo * math.cos(a), sy + lo * math.sin(a)))
    p = np.array(p + p[:1]); d = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]; s = np.linspace(0, d[-1], n, endpoint=False)
    return [V((np.interp(q, d, p[:, 0]), np.interp(q, d, p[:, 1]))) for q in s]


OBRYS = _obrys()


def _w_srodku(x, y): return _sdf(x, y) < 0


class Park:
    def __init__(self, S, K, przes, z0, pomoc):
        self.S, self.K, self.x0, self.y0, self.z0, self.pomoc = S, K, przes[0], przes[1], z0, pomoc

    def g(self, p): return (p[0] + self.x0, p[1] + self.y0, p[2] + self.z0)

    # -------------------------------------------------------------- narzędzia

    def pole(self, mat, p, kolor, normalna=None, kolizja=True):
        q = [self.g(a) for a in p]; self.S.wielokat(mat, q, kolor, normalna)
        if kolizja: self.K.wielokat("Kolizja", q, (0, 0, 0))

    def pudlo(self, mat, sr, wym, kolor, kat=0.0, kolizja=True):
        self.S.pudlo(mat, self.g(sr), wym, kolor, kat)
        if kolizja: self.K.pudlo("Kolizja", self.g(sr), wym, (0, 0, 0), kat)

    def rura(self, a, b, r=.03, kolor=STAL): self.S.rura("Metal", self.g(a), self.g(b), r, r, kolor, 8)

    def gladka(self, mat, w, kolor, zamknieta=False):
        """Powierzchnia z rzędów punktów, z normalnymi uśrednionymi z sąsiadów, więc łuki nie mają kantów."""
        w = np.array(w, float); n, m = w.shape[:2]
        if zamknieta: du = np.roll(w, -1, 0) - np.roll(w, 1, 0)
        else: du = np.gradient(w, axis=0)
        no = np.cross(du, np.gradient(w, axis=1)); no /= np.linalg.norm(no, axis=2, keepdims=True) + 1e-12
        if no[..., 2].mean() < 0: no = -no; odwrot = True
        else: odwrot = False
        for i in range(n if zamknieta else n - 1):
            for j in range(m - 1):
                r = [(i, j), ((i + 1) % n, j), ((i + 1) % n, j + 1), (i, j + 1)]
                if odwrot: r = r[::-1]
                kol = [kolor(*w[q]) if callable(kolor) else kolor for q in r]
                self.pole(mat, [tuple(w[q]) for q in r], kol, [tuple(no[q]) for q in r])

    def plyta(self, r, dziura=False):
        """Betonowa płyta z bokami; opcjonalnie z otworem na bowl."""
        x0, y0, x1, y1 = r; nx, ny = int((x1 - x0) // 4), int((y1 - y0) // 4)
        w = [V((x0 + (x1 - x0) * i / nx, y0 + (y1 - y0) * j / ny)) for j in range(ny + 1) for i in range(nx + 1)]
        f = [[j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i] for j in range(ny) for i in range(nx)]
        if dziura:
            # Siatka tuż przy krawędzi dawałaby wąskie trójkąty, a wewnątrz jest zbędna
            nr = len(w); f.append(list(range(nr, nr + len(OBRYS)))); w += OBRYS
        w, _, f, _, _, zf = delaunay_2d_cdt(w, [], f, 0, 1e-4, True); nr = nx * ny
        for t, z in zip(f, zf):
            if not z or nr in z: continue
            self.pole("Beton", [(*w[q], 0) for q in t], BETON, (0, 0, 1))
        rogi = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
        for a, b in zip(rogi, rogi[1:] + rogi[:1]): self.pole("Beton", [(*a, -.4), (*b, -.4), (*b, 0), (*a, 0)], BETON)

    # -------------------------------------------------------------- przeszkody

    def bowl(self):
        n, k = len(OBRYS), 12; rzedy = [[] for _ in range(n)]; stopy = []
        for i, b in enumerate(OBRYS):
            t = (OBRYS[(i + 1) % n] - OBRYS[i - 1]).normalized(); do = V((-t.y, t.x)); g = 1.5
            for _ in range(30):                         # głębokość bierze się z miejsca, w którym łuk dochodzi do dna
                kat = math.acos(1 - g / LUK); st = b + do * LUK * math.sin(kat); g = .5 * g + .5 * _dno(*st)
            kat = math.acos(1 - g / LUK); st = b + do * LUK * math.sin(kat); stopy.append(st)
            for q in range(k + 1):
                a = kat * (1 - q / k); p = b + do * LUK * (math.sin(kat) - math.sin(a)); rzedy[i].append((p.x, p.y, -g + LUK * (1 - math.cos(a))))
        for r, st in zip(rzedy, stopy): r[-1] = (st.x, st.y, r[-1][2])
        self.gladka("Beton", rzedy, lambda x, y, z: tuple(int(c * (.80 + .20 * gladko(1 + z / 2.4))) for c in BETON_BOWL), True)
        # Dno: gęsta siatka punktów w środku, brzeg wspólny z łukiem
        w = [V((r[-1][0], r[-1][1])) for r in rzedy]; zb = [r[-1][2] for r in rzedy]; nb = len(w)
        xs = [p.x for p in w]; ys = [p.y for p in w]
        for i in range(int(min(xs)), int(max(xs)) + 1):
            for j in range(int(min(ys)), int(max(ys)) + 1):
                p = V((i, j))
                if _sdf(i, j) < -LUK and min((p - q).length for q in w[:nb]) > .6: w.append(p)
        ww, _, ff, ow, _, zf = delaunay_2d_cdt(w, [], [list(range(nb))], 0, 1e-5, True)
        z = [zb[o[0]] if o and o[0] < nb else -_dno(*p) for p, o in zip(ww, ow)]
        def nor(p):
            e = .2; a = V((_dno(p.x + e, p.y) - _dno(p.x - e, p.y), _dno(p.x, p.y + e) - _dno(p.x, p.y - e), 2 * e)).normalized(); return tuple(a)
        for t, q in zip(ff, zf):
            if q: self.pole("Beton", [(*ww[i], z[i]) for i in t], [tuple(int(c * (.80 + .20 * gladko(1 + z[i] / 2.4))) for c in BETON_BOWL) for i in t], [nor(ww[i]) for i in t])
        # Stalowa rura na krawędzi i ciemniejszy pas dookoła, żeby dół było widać z daleka
        for i in range(n):
            a, b = OBRYS[i], OBRYS[(i + 1) % n]; self.rura((a.x, a.y, 0), (b.x, b.y, 0), .035)
            ta, tb = ((OBRYS[(q + 1) % n] - OBRYS[q - 1]).normalized() for q in (i, (i + 1) % n)); oa, ob = V((ta.y, -ta.x)) * .45, V((tb.y, -tb.x)) * .45
            self.pole("Beton", [(*a, .006), (*(a + oa), .006), (*(b + ob), .006), (*b, .006)], (96, 128, 146), (0, 0, 1), False)

    def rampa(self, x0, x1, y0, zn, h, r, podest, mat="Drewno", kolor=SKLEJKA, os_x=False, barierka=True):
        """Quarter: łuk zaczyna się w y0 i rośnie w stronę zn; za nim podest. os_x zamienia osie."""
        P = (lambda u, w, z: (w, u, z)) if os_x else (lambda u, w, z: (u, w, z)); n = 14; kat = math.acos(1 - h / r)
        pr = [(y0 + zn * r * math.sin(kat * i / n), r * (1 - math.cos(kat * i / n)) + (.004 if i == 0 else 0)) for i in range(n + 1)]; kon = pr[-1][0] + zn * podest
        self.gladka(mat, [[P(u, w, z) for u in (x0, x1)] for w, z in pr], kolor); self.plaskie(mat, [P(x0, pr[-1][0], h), P(x1, pr[-1][0], h), P(x1, kon, h), P(x0, kon, h)], kolor)
        c = tuple(int(q * .72) for q in kolor); self.dwustronna(mat, [P(x0, kon, -.1), P(x1, kon, -.1), P(x1, kon, h), P(x0, kon, h)], c)
        for u in (x0, x1):
            for (a, za), (b, zb) in zip(pr, pr[1:]): self.dwustronna(mat, [P(u, a, -.1), P(u, b, -.1), P(u, b, zb), P(u, a, za)], c)
            self.dwustronna(mat, [P(u, pr[-1][0], -.1), P(u, kon, -.1), P(u, kon, h), P(u, pr[-1][0], h)], c)
        self.rura(P(x0, pr[-1][0], h), P(x1, pr[-1][0], h), .035)
        if not barierka: return
        m = max(2, round((x1 - x0) / 2)); e = kon - zn * .06
        for i in range(m + 1): u = x0 + (x1 - x0) * i / m; self.rura(P(u, e, h), P(u, e, h + 1.05), .022)
        for z in (.35, .7, 1.05): self.rura(P(x0, e, h + z), P(x1, e, h + z), .022)
        d = self.g(P((x0 + x1) / 2, e, h)); self.K.pudlo("Kolizja", d, (.06, x1 - x0, 1.05) if os_x else (x1 - x0, .06, 1.05), (0, 0, 0))

    def plaskie(self, mat, p, kolor):
        """Pole zwrócone do góry niezależnie od kolejności rogów."""
        if sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(p, p[1:] + p[:1])) < 0: p = p[::-1]
        self.pole(mat, p, kolor)

    def dwustronna(self, mat, p, kolor): self.pole(mat, p, kolor); self.pole(mat, p[::-1], kolor, None, False)

    def scianka(self, mat, x0, x1, pr, kolor):
        """Bryła o przekroju z listy (y, z) wyciągnięta wzdłuż x, z bokami."""
        c = tuple(int(q * .78) for q in kolor)
        for (a, za), (b, zb) in zip(pr, pr[1:]):
            self.plaskie(mat, [(x0, a, za), (x1, a, za), (x1, b, zb), (x0, b, zb)], kolor) if a != b else self.dwustronna(mat, [(x0, a, za), (x1, a, za), (x1, b, zb), (x0, b, zb)], c)
            if a != b:
                for x in (x0, x1): self.dwustronna(mat, [(x, a, -.05), (x, b, -.05), (x, b, zb), (x, a, za)], c)

    def street(self):
        # Podest z najazdem: z drugiej strony schody z poręczą i pochylnia obok nich
        h = .9; self.scianka("Beton", -14, -7, [(-84.5, 0), (-89.5, h), (-93.5, h)], BETON); self.scianka("Beton", -11, -7, [(-93.5, h), (-98, 0)], BETON)
        for i in range(6): self.S.pudlo("Beton", self.g((-12.5, -93.5 - .35 * i - .175, 0)), (3, .35, h - .15 * i - .15), BETON if i % 2 else (136, 135, 132))
        self.K.wielokat("Kolizja", [self.g(q) for q in ((-14, -93.5, h), (-14, -95.9, 0), (-11, -95.9, 0), (-11, -93.5, h))], (0, 0, 0))   # po schodach koło jedzie jak po pochylni
        for x in (-14, -11): self.K.wielokat("Kolizja", [self.g(q) for q in ((x, -93.5, 0), (x, -95.9, 0), (x, -93.5, h))], (0, 0, 0))
        self.rura((-11.3, -93, h + .45), (-11.3, -96.2, .45), .03); self.rura((-11.3, -93, h), (-11.3, -93, h + .45), .025); self.rura((-11.3, -96.2, 0), (-11.3, -96.2, .45), .025)
        a = [(-11.33, -93, h + .47), (-11.27, -93, h + .47), (-11.27, -96.2, .47), (-11.33, -96.2, .47)]; self.K.wielokat("Kolizja", [self.g(q) for q in a[::-1]], (0, 0, 0))
        # Piramida
        cx, cy, d, g, h = -12.5, -109, 5.2, 1.9, 1.0; D = [(cx + a * d, cy + b * d, .004) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; G = [(cx + a * g, cy + b * g, h) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        for i in range(4): self.pole("Drewno", [D[i], D[(i + 1) % 4], G[(i + 1) % 4], G[i]], SKLEJKA)
        self.pole("Drewno", G, SKLEJKA)
        # Murki i poręcze
        self.pudlo("Beton", (-20, -90, 0), (1.1, 5.5, .38), (178, 190, 196)); self.pudlo("Beton", (-20, -118.5, 0), (2.6, 6, .26), (196, 184, 168)); self.pudlo("Beton", (-20, -118.5, .26), (.7, 4, .2), (178, 190, 196))
        for x in (-20.55, -19.45): self.rura((x, -92.75, .38), (x, -87.25, .38), .025)
        for y0, y1, z in ((-107, -101, .38),):
            self.rura((-20, y0, z), (-20, y1, z), .03); self.K.pudlo("Kolizja", self.g((-20, (y0 + y1) / 2, z - .05)), (.06, y1 - y0, .08), (0, 0, 0))
            for y in (y0 + .4, (y0 + y1) / 2, y1 - .4): self.rura((-20, y, 0), (-20, y, z), .025)
        self.rampa(-25, -6, -127, -1, 1.9, 2.4, 1.6)

    def halfpipe(self):
        """Dwie wysokie rampy naprzeciwko siebie; wjazd z obu końców po płaskim."""
        h, r = 2.4, 2.9; self.rampa(-103, -88, 53.7, -1, h, r, 1.3, os_x=True); self.rampa(-103, -88, 58.3, 1, h, r, 1.3, os_x=True)
        self.pole("Drewno", [(53.7, -103, .004), (58.3, -103, .004), (58.3, -88, .004), (53.7, -88, .004)], SKLEJKA, (0, 0, 1), False)

    def wstega(self, mat, srodek, szer, wys, banda, kolor, zamknieta):
        """Tor wzdłuż linii: przekrój z wałem po zewnętrznej w zakręcie i skarpami opadającymi do trawy."""
        n = len(srodek); rz = []
        for i, c in enumerate(srodek):
            a, b = (srodek[i - 1] if zamknieta or i else c), (srodek[(i + 1) % n] if zamknieta or i < n - 1 else c); t = (V(b) - V(a)).normalized(); p = V((t.y, -t.x)); h, bn = wys(i), banda(i); r = []
            for q in range(9):
                u = -1 + q / 4; z = h + bn * max(0, u + .35) ** 2 / 1.35 ** 2; m = V(c) + p * u * szer / 2; r.append((m.x, m.y, z + TRAWNIK))
            for zn, kr in ((-1, r[0]), (1, r[-1])):
                m = V(kr[:2]) + p * zn * (kr[2] - TRAWNIK + .1) * 1.5; e = (m.x, m.y, TRAWNIK - .06); r = [e] + r if zn < 0 else r + [e]
            rz.append(r)
        tor = [r[1:-1] for r in rz]; self.gladka(mat, tor, kolor, zamknieta)
        for w in ([r[:2] for r in rz], [r[-2:] for r in rz]): self.gladka("Ziemia", w, (126, 132, 84), zamknieta)

    def pumptrack(self):
        cx, cy, L, R, k = 74, -136, 30, 8.5, .5; o = 2 * L + 2 * math.pi * R; n = round(o / k); sr, s_ = [], []
        for i in range(n):                              # przeciwnie do zegara, więc prawa strona jest na zewnątrz
            s = o * i / n
            if s < L: p = (cx + R, cy - L / 2 + s)
            elif s < L + math.pi * R: a = (s - L) / R; p = (cx + R * math.cos(a), cy + L / 2 + R * math.sin(a))
            elif s < 2 * L + math.pi * R: p = (cx - R, cy + L / 2 - (s - L - math.pi * R))
            else: a = math.pi + (s - 2 * L - math.pi * R) / R; p = (cx + R * math.cos(a), cy - L / 2 + R * math.sin(a))
            sr.append(p); s_.append(s % (L + math.pi * R))
        wys = lambda i: .08 + (.27 * (1 - math.cos(math.tau * s_[i] / (L / 4))) if s_[i] < L else 0)
        banda = lambda i: 1.25 * gladko((s_[i] - L) / 5) * gladko((L + math.pi * R - s_[i]) / 5) if s_[i] > L else 0
        self.wstega("Asfalt", sr, 3.0, wys, banda, (112, 116, 124), True)

    def hopy(self):
        """Trzy ziemne stoliki w linii: najazd, płaski wierzch i lądowanie."""
        x, y0, dl = 48, -142, 78; n = int(dl / .4)
        def h(s):
            for a, w in ((12, .7), (34, .95), (58, 1.15)):
                u = s - a
                if 0 <= u < 4: return .05 + w * (u / 4) ** 1.7
                if 4 <= u < 7: return .05 + w
                if 7 <= u < 13: return .05 + w * (1 - gladko((u - 7) / 6))
            return .05
        self.wstega("Ziemia", [(x, y0 - .4 * i) for i in range(n + 1)], 3.6, lambda i: h(.4 * i), lambda i: 0, (184, 142, 98), False)

    # -------------------------------------------------------------- otoczenie

    def otoczenie(self):
        w = lambda x, y: (x + self.x0, y + self.y0); lat, law = self.pomoc["latarnia"], self.pomoc["lawka"]
        for x, y, t in ((-54, -84, (1, -1)), (-54, -130, (1, 1)), (-25.5, -84, (0, -1)), (-25.5, -122, (-1, 0)), (65, -84, (-1, -1)), (65, -105, (-1, 1)), (74, -136, (0, 1))): lat(V(w(x, y)), V(t).normalized(), 6)
        for x, y, kat in ((-53.6, -92, -math.pi / 2), (-53.6, -100, -math.pi / 2), (-53.6, -118, -math.pi / 2), (-34, -84.2, 0), (-44, -84.2, 0), (64.6, -92, math.pi / 2), (64.6, -98, math.pi / 2)): law(*w(x, y), kat)

    def wolne(self, x, y, m):
        """Czy w promieniu m od punktu jest sama trawa."""
        w = lambda r: r[0] - m < x < r[2] + m and r[1] - m < y < r[3] + m
        if any(w(r) for r in PLYTY + [(-5, -131, 45, -83), (-2, -84, 2, -50), (45.5, -221, 50.5, -141)]): return False
        d = math.hypot(x - 74, y - min(-121, max(-151, y)))
        if 8.5 - 3 - m < d < 8.5 + 5 + m: return False
        for a, b in zip(DROGA, DROGA[1:]):
            a, b, p = V(a), V(b), V((x, y)); q = b - a
            if (a + q * min(1, max(0, (p - a).dot(q) / q.length_squared)) - p).length < 2.5 + m: return False
        return y > -250 + m

    def drzewa(self):
        """Kępy drzew na łące: środek, promień korony, odcień; bez zasłaniania przeszkód."""
        r = random.Random(41); p = []
        for _ in range(26):
            cx, cy = r.uniform(-92, 94), r.uniform(-244, -84)
            for _ in range(r.randint(2, 5)):
                x, y = cx + r.gauss(0, 6), cy + r.gauss(0, 6)
                if -97 < x < 97 and self.wolne(x, y, 4) and all((x - a) ** 2 + (y - b) ** 2 > 22 for a, b, _ in p): p.append((x, y, r.uniform(1.5, 3.2)))
        return [(*[a + b for a, b in zip((x, y), (self.x0, self.y0))], k, r.randint(84, 112), r.randint(108, 132), r.randint(58, 76)) for x, y, k in p]

    def zbuduj(self):
        self.plyta(PLYTY[0], True); self.plyta(PLYTY[1]); self.bowl(); self.street(); self.halfpipe(); self.pumptrack(); self.hopy(); self.otoczenie()
