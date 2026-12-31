"""Rysuje tekstury: kostka, płyty, dachówka, liście, igły, trawnik, żywopłot. Uruchomienie: python tekstury.py"""
import cv2, numpy as np, math
r = np.random.default_rng(2); CEL = "../Assets/Tekstury/"; N = 512
def szum(n, s, sila):
    a = r.normal(0, 1, (n, n)).astype(np.float32); a = cv2.GaussianBlur(np.tile(a, (3, 3)), (0, 0), s)[n:2 * n, n:2 * n]; return a / a.std() * sila
def zapis(n, a): cv2.imwrite(CEL + n, np.clip(a, 0, 255).astype(np.uint8))
def mur(w, h, spoina, jasn, rozrzut):
    """Układ cegieł w na h pikseli z przesunięciem co drugi rząd."""
    a = np.zeros((N, N), np.float32)
    for j in range(N // h):
        for i in range(-1, N // w + 1):
            x = i * w + (w // 2 if j % 2 else 0); k = jasn + r.normal(0, rozrzut)
            for dx in (0, N, -N): cv2.rectangle(a, (x + dx + spoina, j * h + spoina), (x + dx + w - spoina, (j + 1) * h - spoina), float(k), -1)
    a[a == 0] = jasn * .72; return cv2.GaussianBlur(a, (0, 0), .8)
zapis("kostka.png", np.repeat((mur(64, 32, 1, 218, 9) + szum(N, 1.2, 5) + szum(N, 30, 5))[..., None], 3, 2))
zapis("plyty.png", np.repeat((mur(128, 128, 1, 226, 5) + szum(N, 1.5, 4) + szum(N, 40, 5))[..., None], 3, 2))
y, x = np.mgrid[0:N, 0:N]; d = 205 + 34 * np.abs(np.sin(x * math.pi / 32)) - 60 * ((y % 64) < 5) - 18 * ((y % 64) / 64); zapis("dachowka.png", np.repeat((d + szum(N, 1.5, 5))[..., None], 3, 2))
def galazka(n, igly):
    M = 1024; a = np.zeros((M, M, 4), np.float32); a[..., :3] = (120, 170, 140)
    for i in range(1500 if igly else 330):
        o, t = r.uniform(0, math.tau), M * .43 * math.sqrt(r.random()); cx, cy = M / 2 + t * math.cos(o), M / 2 + t * math.sin(o); j = r.uniform(.6, 1.12)
        if igly:
            k = math.pi / 2 + r.normal(0, .8); l = r.uniform(40, 90); kol = (105 * j, 175 * j, 140 * j, 255); cv2.line(a, (int(cx), int(cy)), (int(cx + l * math.cos(k)), int(cy + l * math.sin(k))), kol, 6, cv2.LINE_AA)
        else:
            k = r.uniform(0, math.tau); l = r.uniform(26, 44); s = l * r.uniform(.45, .65); u = np.linspace(0, 1, 9); pr = np.sin(u * math.pi) ** .8 * s
            p = np.r_[np.c_[u * 2 * l - l, pr], np.c_[(u * 2 * l - l)[::-1], -pr[::-1]]]; R = np.array([[math.cos(k), math.sin(k)], [-math.sin(k), math.cos(k)]])
            cv2.fillPoly(a, [(p @ R + (cx, cy)).astype(np.int32)], (112 * j, 208 * j, 190 * j, 255), cv2.LINE_AA); q = np.array([[-l, 0], [l, 0]]) @ R + (cx, cy); cv2.line(a, tuple(int(v) for v in q[0]), tuple(int(v) for v in q[1]), (130 * j, 225 * j, 205 * j, 255), 2, cv2.LINE_AA)
    zapis(n, cv2.resize(a, (512, 512), interpolation=cv2.INTER_AREA))
galazka("lisc.png", False); galazka("igly.png", True)
def kafel(n, ile, rysuj, tlo):
    """Tysiące drobnych kształtów z zawijaniem na brzegach, więc tekstura się powtarza bez szwów. Średnia jasność 187 jak w pozostałych."""
    M = 1024; a = np.full((M, M, 3), tlo, np.float32)
    for i in range(ile):
        x, y = r.uniform(0, M, 2); ks = rysuj(i / ile)
        for dx in (0, M, -M):
            for dy in (0, M, -M):
                if -80 < x + dx < M + 80 and -80 < y + dy < M + 80: cv2.fillPoly(a, [(ks[0] + (x + dx, y + dy)).astype(np.int32)], ks[1], cv2.LINE_AA)
    zapis(n, (a - a.mean((0, 1))) * .95 + 187)
def zdzblo(g):
    k, l, s = r.uniform(0, math.tau), r.uniform(24, 58), r.uniform(1.6, 3.2); u = np.array([math.cos(k), math.sin(k)]); b = np.array([-u[1], u[0]]); w = b * r.normal(0, l * .15); j = 60 + 150 * g + r.normal(0, 22); z = r.normal(0, 9)
    return np.array([-b * s, u * l * .5 + w - b * s * .8, u * l, u * l * .5 + w + b * s * .8, b * s]), (j - 12 - z, j, j + z)
def listek(g):
    k, l = r.uniform(0, math.tau), r.uniform(12, 22); u = np.linspace(0, 1, 6); p = np.sin(u * math.pi) * l * .5; q = np.r_[np.c_[u * 2 * l - l, p], np.c_[(u * 2 * l - l)[::-1], -p[::-1]]]
    j = 50 + 165 * g + r.normal(0, 20); return q @ np.array([[math.cos(k), math.sin(k)], [-math.sin(k), math.cos(k)]]), (j, j, j)
kafel("trawnik.png", 26000, zdzblo, 60); kafel("zywoplot.png", 9000, listek, 45)
