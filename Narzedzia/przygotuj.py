"""Krok 1: z OSM, ortofotomapy i modelu terenu robi opis osiedla (dane/opis.json) dla Blendera.

Uruchomienie: python przygotuj.py          (osiedle; wymaga numpy i opencv)
              python przygotuj.py miasto   (Stare Miasto, wynik: dane/opis_miasto.json)
Źródła: (c) OpenStreetMap contributors (ODbL); ortofotomapa i NMT: GUGiK, geoportal.gov.pl.
"""
import collections
import cv2
from dane import *

os_ = __import__("os"); os_.environ["OPENCV_LOG_LEVEL"] = "ERROR"
rng = np.random.default_rng(4)
MIASTO = "miasto" in sys.argv[1:]
nd, tn, dr, tg, rel = osm("dane/miasto.json") if MIASTO else osm()
SK = 4                                              # piksele na metr obrazu roboczego
if MIASTO:
    # Wycinek nowego zdjęcia (5 px/m), Obiekty znane ze starego opisu odpadają
    import dane
    _, _, _, stare, _ = osm(); wszystkie = tg; tg = {w: t for w, t in tg.items() if w not in stare or "building" in t}
    rogi_pl = do_pl(OBSZAR_MIASTA); dane.X0, dane.Y1 = math.floor(rogi_pl[:, 0].min()) - 10, math.ceil(min(520840, rogi_pl[:, 1].max() + 10))
    x0_, y0_ = (dane.X0 - 545600) * 5, (520840 - dane.Y1) * 5; x1_, y1_ = int((rogi_pl[:, 0].max() + 10 - 545600) * 5), int((520840 - rogi_pl[:, 1].min() + 10) * 5)
    zdjecie, ROZDZ = cv2.imread("dane/orto_miasto.png")[y0_:y1_, max(0, x0_):x1_].copy(), 5
    w_obszarze = lambda p, zapas=0: cv2.pointPolygonTest(np.float32(OBSZAR_MIASTA), (float(p[0]), float(p[1])), True) >= -zapas
else:
    wszystkie = tg; zdjecie, ROZDZ = cv2.imread("dane/orto10.png"), 10; w_obszarze = lambda p, zapas=0: True
def w_skali(s):
    """Zdjęcie przeskalowane do s pikseli na metr."""
    return zdjecie if s == ROZDZ else cv2.resize(zdjecie, None, fx=s / ROZDZ, fy=s / ROZDZ, interpolation=cv2.INTER_AREA)
orto = w_skali(SK)
H, W = orto.shape[:2]
PROG = float(__import__("os").environ.get("PROG", 1.0))                                         # próg wykrycia auta
px = lambda p: do_px(p) * SK / 10
zpx = lambda q: z_px(np.asarray(q, float) * 10 / SK)

# Skatepark i góra: przesunięcie starych modeli na boisko na południe od al. Kobylińskiego
BOISKO = z_px([[412 * 5, 1166 * 5]])[0]
PRZES = BOISKO - np.array([20.0, -107.0])
STREFA = (PRZES[0] - 100, PRZES[1] - 450, PRZES[0] + 100, PRZES[1] - 78)     # x0, y0, x1, y1
w_strefie = lambda p, m=0: STREFA[0] - m < p[0] < STREFA[2] + m and STREFA[1] - m < p[1] < STREFA[3] + m

LINIE = {"footway": 2.3, "path": 2.0, "cycleway": 2.4, "steps": 2.2, "pedestrian": 4.5, "platform": 3.0}
AUTA = {"residential": 6.0, "living_street": 5.0, "service": 4.8, "unclassified": 6.5}


def szerokosc(t):
    h = t["highway"]
    if "width" in t:
        try: return float(t["width"])
        except ValueError: pass
    if t.get("name", "").startswith("Aleja Spacerowa") or t.get("name") in ("Aleja Pawła Nowaka", "Aleja Antoniego Roguckiego"): return 4.8
    if h in LINIE: return LINIE[h]
    if h in AUTA: return {"driveway": 3.6}.get(t.get("service"), AUTA[h])
    pasy = int(t.get("lanes", 0) or 0) or (1 if t.get("oneway") == "yes" else 2)
    return pasy * 3.3 + 0.8


def jezdnia(t):
    h = t.get("highway")
    return h in ("tertiary", "secondary", "secondary_link", "construction") or h in AUTA


sciany, linie = [], []          # sciany: (klasa, wielokąt)
def pas(klasa, p, s):
    p = np.asarray(p, float)
    for a, b in zip(p, p[1:]):
        d = b - a; l = np.hypot(*d)
        if l < .05: continue
        n = np.array([d[1], -d[0]]) / l * s / 2
        sciany.append((klasa, [a + n, b + n, b - n, a - n][::-1]))
    k = np.arange(12) * math.tau / 12
    for q in p[1:-1]:
        sciany.append((klasa, [q + np.array([math.cos(a), math.sin(a)]) * s / 2 for a in k]))


budynki = []
maska = {k: np.zeros((H, W), np.uint8) for k in ("dachy", "bud", "jezdnia", "chodnik", "trawa", "inne")}
wyp = lambda m, p: cv2.fillPoly(maska[m], [px(p).astype(np.int32)], 255)
PIETRA = {238217145: 9, 238217150: 9, 238217155: 9, 234899523: 9, 238217170: 11, 238217172: 11, 238217166: 3, 416526925: 3, 416526917: 3,
          218650196: 3, 218650237: 2, 299082546: 1, 238217141: 2, 397662297: 2, 987734852: 2, 987734851: 2}
barwa_px = lambda m: [int(v) for v in np.median(orto[m > 0], 0)[::-1]] if (m > 0).any() else [120, 120, 120]
zewn = [(w, t, [nd[i] for i in dr[w]]) for w, t in tg.items() if "building" in t] + \
       [(m["ref"], r["tags"], [nd[i] for i in dr[m["ref"]]]) for r in rel if "building" in r["tags"] for m in r["members"] if m["role"] == "outer" and m["ref"] in dr]
for w, t, p in zewn:
    if p[0] != p[-1] or len(p) < 4: continue
    c = np.mean(p[:-1], 0)
    if not w_obszarze(c, 220) or w_strefie(c, 12) or t["building"] in ("roof", "construction"): continue
    q = px(p); q0 = q.mean(0); w_kadrze = -20 < q0[0] < W + 20 and -20 < q0[1] < H + 20
    m = np.zeros((H, W), np.uint8); cv2.fillPoly(m, [q.astype(np.int32)], 255)
    pole = cv2.contourArea(np.float32(p)); m2 = cv2.erode(m, np.ones((9, 9)))
    dach = barwa_px(m2 if m2.any() else m) if w_kadrze else [105, 105, 108]
    b = t["building"]
    czerw = dach[0] > dach[2] + 32 and dach[0] > 105 and pole < 1200
    try: pi = int(float(t.get("building:levels", 0)))
    except ValueError: pi = 0
    pi = PIETRA.get(w) or pi or (5 if b == "apartments" else 3 if b == "school" or czerw and pole > 200 else 1 if pole < (50 if MIASTO else 160) or b in ("garages", "garage", "service") else 2)
    budynki.append(dict(id=w, p=p[:-1], pietra=pi, typ="blok" if b == "apartments" or czerw and pi >= 3 else b, dach=dach, spadzisty=bool(czerw),
                        nr=t.get("addr:housenumber", ""), ulica=t.get("addr:street", ""), nazwa=t.get("name", ""), blisko=bool(w_kadrze and w_obszarze(c))))
    if w_kadrze:
        wyp("bud", p)
        # Na zdjęciu dach wysokiego budynku jest odchylony od podstawy: na zachodzie w prawo, dalej w lewo
        zn = 1 if q0[0] < 735 * SK / 2 else -1
        for u in range(0, int(pi * 1.25) + 1): cv2.fillPoly(maska["dachy"], [(q + [zn * u * SK, 0]).astype(np.int32)], 255)

przejscia, ploty, zywoploty, trasy_lamp, slupy = [], [], [], [], collections.defaultdict(list)
KOLORY = {"pitch": "boisko", "playground": "plac", "track": "bieznia"}
barwy = {}
for w, t in tg.items():
    p = [nd[i] for i in dr[w] if i in nd]
    if len(p) < 2 or "building" in t or all(w_strefie(q) for q in p) or not any(w_obszarze(q) for q in p): continue
    zam = p[0] == p[-1] and len(p) > 3
    h = t.get("highway")
    if h and t.get("tunnel") != "yes" and h not in ("corridor", "proposed"):
        if h in LINIE and zam and (t.get("area") == "yes" or h == "platform"):
            sciany.append(("chodnik", p[:-1])); wyp("chodnik", p); continue
        if h not in LINIE and not jezdnia(t): continue
        s = szerokosc(t)
        if t.get("footway") == "crossing" or t.get("cycleway") == "crossing" or t.get("crossing") == "marked":
            przejscia.append(dict(p=p, s=3.4 if h == "footway" else 2.2, rower=h == "cycleway")); continue
        kl = "asfalt" if jezdnia(t) else "rower" if h == "cycleway" else "chodnik"
        if s == 4.8 and h in ("footway", "path"): kl = "aleja"
        if t.get("surface") in ("paving_stones", "sett") and jezdnia(t): kl = "kostka_j"
        if t.get("surface") in ("gravel", "unpaved", "ground", "dirt"): kl = "zwir"
        pas(kl, p, s)
        if jezdnia(t): pas("rdzen", p, s * .78)                   # środek jezdni wygrywa z trawnikiem, brzeg nie
        for a, b in zip(px(p), px(p)[1:]):
            cv2.line(maska["jezdnia" if jezdnia(t) else "chodnik"], tuple(int(v) for v in a), tuple(int(v) for v in b), 255, max(1, int(s * SK)))
        linie.append(dict(rodzaj=h, p=p, s=s, nazwa=t.get("name", ""), jedno=t.get("oneway") == "yes", pasy=int(t.get("lanes", 0) or 0), aleja=kl == "aleja", schody=h == "steps"))
        continue
    lu, le, am = t.get("landuse"), t.get("leisure"), t.get("amenity")
    if zam and am == "parking" and t.get("parking") not in ("underground", "multi-storey", "rooftop"):
        sciany.append(("parking", p[:-1])); wyp("jezdnia", p)
    elif zam and lu in ("grass", "flowerbed"):
        sciany.append(("trawa" if lu == "grass" else "rabata", p[:-1])); wyp("trawa", p)
    elif zam and le in KOLORY:
        m = np.zeros((H, W), np.uint8); cv2.fillPoly(m, [px(p).astype(np.int32)], 255); k = f"{KOLORY[le]}_{w}"
        sciany.append((k, p[:-1])); barwy[k] = barwa_px(m); wyp("inne", p)
    elif zam and am == "fountain": sciany.append(("woda", p[:-1]))
    br = t.get("barrier")
    if br in ("fence", "wall"): ploty.append(dict(p=p, mur=br == "wall"))
    if br == "hedge": zywoploty.append(p)
for i, t in tn.items():
    if i not in nd or w_strefie(nd[i]) or not w_obszarze(nd[i]): continue
    for k, v in (("amenity", "bench"), ("highway", "street_lamp"), ("amenity", "waste_basket"), ("natural", "tree"), ("highway", "bus_stop"),
                 ("highway", "traffic_signals"), ("barrier", "bollard"), ("amenity", "bicycle_parking"), ("amenity", "parcel_locker"), ("amenity", "waste_disposal")):
        if t.get(k) == v: slupy[v].append(dict(p=nd[i], nazwa=t.get("name", "")))
    if t.get("name") and (t.get("shop") or t.get("amenity") in ("pharmacy", "bank", "restaurant", "cafe", "library", "post_office", "fast_food")):
        slupy["szyld"].append(dict(p=nd[i], nazwa=t["name"], apteka=t.get("amenity") == "pharmacy"))

# Bieżnia wokół niebieskiego boiska Szkoły nr 16 (w OSM jest tylko linią)
c = z_px([[764 * 5, 845 * 5]])[0]; k = np.arange(0, 24) / 23 * math.pi
if not MIASTO: owal = [(c[0] + 15.5 * math.cos(a), c[1] + 17 + 15.5 * math.sin(a)) for a in k] + [(c[0] - 15.5 * math.cos(a), c[1] - 17 - 15.5 * math.sin(a)) for a in k]
if not MIASTO: sciany.append(("bieznia_sp16", owal)); barwy["bieznia_sp16"] = [150, 72, 66]; wyp("inne", owal)
CMENTARZE = [np.float32([nd[i] for i in dr[w] if i in nd]) for w, t in tg.items() if t.get("landuse") == "cemetery"]
na_cmentarzu = lambda p: any(cv2.pointPolygonTest(c, (float(p[0]), float(p[1])), False) >= 0 for c in CMENTARZE)

# ---- Nawierzchnie spoza OSM: na zdjęciu szare lub różowe, gładkie, poza trawą
hsv = cv2.cvtColor(cv2.GaussianBlur(orto, (0, 0), 1.2), cv2.COLOR_BGR2HSV); f = cv2.GaussianBlur(orto, (0, 0), 1.2).astype(np.int32)
B, G, R = f[..., 0], f[..., 1], f[..., 2]
exg = 2 * G - R - B
utw = ((exg < 12) & (hsv[..., 2] > 112)).astype(np.uint8) * 255
utw[(maska["trawa"] > 0) | (maska["dachy"] > 0)] = 0
if MIASTO:                                                       # w śródmieściu bruk leży też w cieniu i pod ścianami, a trawa tylko tam, gdzie jest zielono
    utw = ((exg < 12) & (hsv[..., 2] > 34)).astype(np.uint8) * 255; utw[maska["trawa"] > 0] = 0; utw[maska["bud"] > 0] = 255
utw = cv2.morphologyEx(cv2.morphologyEx(utw, cv2.MORPH_CLOSE, np.ones((7, 7))), cv2.MORPH_OPEN, np.ones((9, 9)))
kontury, drzewko = cv2.findContours(utw, cv2.RETR_TREE if MIASTO else cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
def poziom(i):
    """Ile konturów otacza ten kontur: 0 to bruk, 1 dziura z trawą, 2 bruk w tej dziurze."""
    w = 0
    while drzewko[0][i][3] >= 0: i = drzewko[0][i][3]; w += 1
    return w
for i, k in enumerate(kontury):
    if cv2.contourArea(k) < 30 * SK * SK or poziom(i) > 2: continue
    k = cv2.approxPolyDP(k, (.8 if MIASTO else .45) * SK, True)[:, 0]
    p = zpx(k)
    if len(k) > 3 and not w_strefie(p.mean(0), 5) and not na_cmentarzu(p.mean(0)): sciany.append((("kostka", "luka", "wyspa")[poziom(i)], p[::-1]))

# ---- Drzewa: zielona, "szorstka" faktura korony
sz = cv2.cvtColor(orto, cv2.COLOR_BGR2GRAY).astype(np.float32)
sr = cv2.GaussianBlur(sz, (0, 0), 3); odch = np.sqrt(np.maximum(0, cv2.GaussianBlur(sz * sz, (0, 0), 3) - sr * sr)); odch = cv2.GaussianBlur(odch, (0, 0), 3)
ziel = exg > 14
czerw = (R > G + 14) & (R < 120) & (R > 45) & (B < R - 8)                    # śliwy o ciemnoczerwonych liściach
kor = ((ziel & (odch > 11.5)) | (czerw & (odch > 9))).astype(np.uint8) * 255
kor[cv2.erode(maska["bud"], np.ones((5, 5))) > 0] = 0
kor = cv2.morphologyEx(cv2.morphologyEx(kor, cv2.MORPH_OPEN, np.ones((5, 5))), cv2.MORPH_CLOSE, np.ones((5, 5)))
odl = cv2.distanceTransform(kor, cv2.DIST_L2, 5)
ocena = cv2.GaussianBlur(sz * (kor > 0), (0, 0), 1.3 * SK) / 60 + np.minimum(odl, 4 * SK) / SK * .8
mx = cv2.dilate(ocena, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (int(4.4 * SK) | 1,) * 2))
ys, xs = np.where((ocena >= mx - 1e-6) & (odl > .7 * SK))
kand = sorted(zip(-ocena[ys, xs], xs, ys)); drzewa = []
zajete = cv2.dilate(maska["bud"], np.ones((11, 11))) | maska["jezdnia"]
twarde = zajete | cv2.erode(maska["chodnik"], np.ones((3, 3)))
wolne = cv2.distanceTransform(np.where(twarde > 0, 255, 0).astype(np.uint8), cv2.DIST_L2, 5)
siatka = {}
def dodaj(x, y, r, kolor):
    # Pień na jezdni lub chodniku: przesuń na najbliższy wolny grunt
    xi, yi = int(np.clip(x, 0, W - 1)), int(np.clip(y, 0, H - 1))
    if twarde[yi, xi]:
        o = int(4.5 * SK); a = twarde[max(0, yi - o):yi + o, max(0, xi - o):xi + o]; yy, xx = np.where(a == 0)
        if not len(yy): return
        d = np.hypot(yy + max(0, yi - o) - yi, xx + max(0, xi - o) - xi); j = d.argmin()
        if d[j] > 4 * SK: return
        x, y = xx[j] + max(0, xi - o), yy[j] + max(0, yi - o)
    p = zpx([[x, y]])[0]
    if w_strefie(p, 3) or maska["inne"][int(np.clip(y, 0, H - 1)), int(np.clip(x, 0, W - 1))]: return
    kl = (int(p[0] // 4), int(p[1] // 4))
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            for q in siatka.get((kl[0] + a, kl[1] + b), ()):
                if math.dist(p, q) < max(2.0, r * .8): return
    siatka.setdefault(kl, []).append(p)
    drzewa.append([round(float(p[0]), 2), round(float(p[1]), 2), round(float(r), 2), *kolor])
for _, x, y in kand:
    r = min(5.2, odl[y, x] / SK * 1.15 + .9)
    o = orto[max(0, y - 6):y + 7, max(0, x - 6):x + 7].reshape(-1, 3); k = np.percentile(o, 65, 0)[::-1]
    dodaj(x, y, r, [int(v) for v in k])
ile_foto = len(drzewa)
for s in slupy.pop("tree", []):
    q = px([s["p"]])[0]
    if 0 < q[0] < W and 0 < q[1] < H: dodaj(q[0], q[1], 2.4, [95, 120, 60])

# ---- Auta zaparkowane: jasne lub kolorowe plamy wielkości auta, potem sąsiedzi w rzędzie
S8 = 8; par = np.zeros([round(v * S8 / ROZDZ) for v in zdjecie.shape[:2]], np.uint8)
for kl, p in sciany:
    if kl in ("parking", "kostka", "asfalt", "kostka_j"): cv2.fillPoly(par, [(do_px(p) * .8).astype(np.int32)], 255)
for l in linie:                                                  # auta stoją po obu stronach uliczek osiedlowych
    if l["rodzaj"] in ("service", "living_street", "residential"): cv2.polylines(par, [(do_px(l["p"]) * .8).astype(np.int32)], False, 255, int((l["s"] + 11) * S8))
for kl, p in sciany:
    if kl in ("trawa", "rabata") or kl[:4] in ("bois", "plac", "biez"): cv2.fillPoly(par, [(do_px(p) * .8).astype(np.int32)], 0)
for l in linie:
    if l["aleja"] or l["rodzaj"] == "cycleway": cv2.polylines(par, [(do_px(l["p"]) * .8).astype(np.int32)], False, 0, int((l["s"] + 2) * S8))
    if l["rodzaj"] in ("service", "living_street", "residential"): cv2.polylines(par, [(do_px(l["p"]) * .8).astype(np.int32)], False, 0, int(1.6 * S8))
for l in linie:                                                  # ulice z ruchem: tam auta jeżdżą
    if l["rodzaj"] in ("tertiary", "secondary", "construction", "secondary_link"):
        cv2.polylines(par, [(do_px(l["p"]) * .8).astype(np.int32)], False, 0, int((l["s"] + .4) * S8))
par[cv2.dilate(cv2.resize(maska["bud"], (par.shape[1], par.shape[0])), np.ones((9, 9))) > 0] = 0
par[cv2.resize(maska["dachy"], (par.shape[1], par.shape[0])) > 0] = 0
S5 = 5; o5 = w_skali(S5)
par5 = cv2.resize(par, (o5.shape[1], o5.shape[0]), interpolation=cv2.INTER_NEAREST)
par5[cv2.dilate(cv2.resize(kor, (o5.shape[1], o5.shape[0])), np.ones((3, 3))) > 0] = 0
# Obrys auta: mocne krawędzie na dwóch długich bokach i na końcach; logarytm wyrównuje cień i słońce
lg = [np.log(cv2.GaussianBlur(o5[..., c], (0, 0), .7).astype(np.float32) + 14) for c in range(3)]
gx_ = [cv2.Sobel(l, cv2.CV_32F, 1, 0, ksize=3) for l in lg]; gy_ = [cv2.Sobel(l, cv2.CV_32F, 0, 1, ksize=3) for l in lg]
naj = np.zeros(par5.shape, np.float32); katy = np.zeros(par5.shape, np.uint8); ILE = 18
for n in range(ILE):
    k = math.pi * n / ILE; t, m = (math.cos(k), math.sin(k)), (-math.sin(k), math.cos(k))
    poprz = np.minimum(np.max([np.abs(a * m[0] + b * m[1]) for a, b in zip(gx_, gy_)], 0), 1.3)
    wzd = np.minimum(np.max([np.abs(a * t[0] + b * t[1]) for a, b in zip(gx_, gy_)], 0), 1.3)
    jad = lambda pkt: (lambda q: q / q.sum())(cv2.GaussianBlur(pkt, (0, 0), .7))
    def odcinek(l):
        a = np.zeros((31, 31), np.float32)
        for u, v, u2, v2 in l:
            p, q = [(15 + x * S5 * t[0] + y * S5 * m[0], 15 + x * S5 * t[1] + y * S5 * m[1]) for x, y in ((u, v), (u2, v2))]
            cv2.line(a, tuple(int(round(c)) for c in p), tuple(int(round(c)) for c in q), 1.0, 1)
        return jad(a)
    b1 = cv2.filter2D(poprz, -1, odcinek([(-1.7, .88, 1.7, .88)])); b2 = cv2.filter2D(poprz, -1, odcinek([(-1.7, -.88, 1.7, -.88)]))
    ko = cv2.filter2D(wzd, -1, odcinek([(-2.1, -.6, -2.1, .6), (2.1, -.6, 2.1, .6)])); sr_ = cv2.filter2D(poprz, -1, odcinek([(-1.5, 0, 1.5, 0)]))
    w = np.minimum(b1, b2) * 1.3 + ko * .7 - sr_ * .55
    lep = w > naj; naj[lep] = w[lep]; katy[lep] = n
naj[par5 == 0] = 0
yy, xx = np.where((naj >= cv2.dilate(naj, np.ones((5, 5)))) & (naj > PROG)); kolej = np.argsort(-naj[yy, xx])
auta, zaj = [], np.zeros(par5.shape, np.uint8)
for j in kolej:
    x, y = int(xx[j]), int(yy[j]); o = 16
    if not (o < x < par5.shape[1] - o and o < y < par5.shape[0] - o): continue
    k = math.pi * katy[y, x] / ILE; m = np.zeros((32, 32), np.uint8)
    cv2.fillPoly(m, [cv2.boxPoints(((16., 16.), (4.3 * S5, 1.8 * S5), math.degrees(k))).astype(np.int32)], 1); m = m > 0; ok = np.s_[y - 16:y + 16, x - 16:x + 16]
    if zaj[ok][m].mean() > .1 or (par5[ok][m] > 0).mean() < .72: continue
    zaj[ok] |= m
    kol = np.percentile(o5[ok][m], 75, 0)[::-1]
    p = z_px([[x * 2, y * 2]])[0]; q = z_px([[x * 2 + 40 * math.cos(k), y * 2 + 40 * math.sin(k)]])[0]
    kat = math.atan2(*(q - p)[::-1]); prosty = round(kat / (math.pi / 2)) * math.pi / 2
    if abs(kat - prosty) < math.radians(17): kat = prosty             # osiedle stoi w siatce prostokątnej
    elif naj[y, x] < PROG + .3: zaj[ok] &= ~m; continue
    if not w_strefie(p) and not na_cmentarzu(p): auta.append([round(float(p[0]), 2), round(float(p[1]), 2), round(kat, 3), *[int(v) for v in kol]])
# Samotne, przypadkowe plamy odpadają: auto stoi zwykle obok innego i podobnie obrócone
def sasiedzi(a): return sum(1 for b in auta if b is not a and abs(a[0] - b[0]) < 6.5 and abs(a[1] - b[1]) < 6.5 and abs(math.sin(a[2] - b[2])) < .2)
auta = [a for a in auta if sasiedzi(a) >= 1]
ziarna = [round(float(v), 2) for v in np.percentile(naj[yy, xx], (50, 80, 90, 95, 98))] if len(yy) else 0

r2 = lambda p: [[round(float(a), 3), round(float(b), 3)] for a, b in p]
def podglad(nazwa):
    """Zdjęcie z naniesionymi drzewami i autami, do sprawdzenia na oko."""
    im = orto.copy()
    for x, y, r, *k in drzewa: c = px([[x, y]])[0]; cv2.circle(im, (int(c[0]), int(c[1])), int(r * SK), (0, 255, 255), 1)
    for x, y, k, *_ in auta:
        c = px([[x, y]])[0]; q = px([[x + math.cos(k), y + math.sin(k)]])[0] - c; cv2.polylines(im, [cv2.boxPoints(((float(c[0]), float(c[1])), (4.3 * SK, 1.75 * SK), math.degrees(math.atan2(q[1], q[0])))).astype(np.int32)], True, (0, 0, 255), 1)
    return im, nazwa


# ---- Trasy aut: pętla wokół osiedla w obu kierunkach
import networkx as nx
g = nx.DiGraph(); war = {}
for w, t in wszystkie.items():
    if t.get("highway") not in ("tertiary", "secondary", "secondary_link", "construction") + (("residential",) if MIASTO else ()): continue
    for a, b in zip(dr[w], dr[w][1:]):
        l = math.dist(nd[a], nd[b]) * (1 if t["highway"] != "construction" else 1.15); jed = t.get("oneway") == "yes"
        pasy = int(t.get("lanes", 0) or 0) or (1 if jed else 2); od = (pasy * 1.65 - 1.65) if jed else (1.75 if pasy <= 2 else 1.65 * (pasy // 2 * 2 - 1) )
        g.add_edge(a, b, w=l, od=od)
        if not jed: g.add_edge(b, a, w=l, od=od)
rogi = [(150, 235), (1690, 600), (1225, 1150), (75, 925)]              # NW, NE, SE, SW na podglądzie 0,5 m/px
rogi = [z_px([[x * 5, y * 5]])[0] for x, y in rogi] if not MIASTO else [(-225, -650), (205, -905), (440, -980), (-20, -706)]      # Kwiatka, Kolegialna i powrót Sienkiewicza
def petla(kol):
    def okoliczne(c): return sorted((n for n in g if math.dist(nd[n], c) < 80), key=lambda n: math.dist(nd[n], c))[:40]
    kr = [okoliczne(c) for c in kol]; naj = None
    for s in kr[0]:
        stan = {s: (0, [s])}
        for nast in kr[1:] + [[s]]:
            nowy = {}
            for a, (k, sc) in stan.items():
                d, pp = nx.single_source_dijkstra(g, a, weight="w", cutoff=1500)
                for b in nast:
                    if b in d and d[b] > 60 and (b not in nowy or k + d[b] < nowy[b][0]): nowy[b] = (k + d[b], sc + pp[b][1:])
            stan = nowy
        if s in stan and (naj is None or stan[s][0] < naj[0]): naj = stan[s]
    return naj
trasy = []
for kol in (rogi, rogi[::-1]) if not MIASTO else (rogi,):
    n = petla(kol)
    if not n:                                       # przebudowa zamyka jeden kierunek: jedź pod prąd tylko tam, gdzie trzeba
        for a, b, e in list(g.edges(data=True)):
            if not g.has_edge(b, a): g.add_edge(b, a, w=e["w"] * 4, od=1.7)
        n = petla(kol)
    ids = n[1]; pk = []
    for i, (a, b) in enumerate(zip(ids, ids[1:])):
        pa, pb = np.array(nd[a]), np.array(nd[b]); t = (pb - pa) / max(.01, math.dist(pa, pb)); nr = np.array([t[1], -t[0]]) * g[a][b]["od"]
        L_ = math.dist(pa, pb)
        for q in np.arange(min(1.5, L_ / 2), L_, 4): pk.append(pa + t * q + nr)
    pk = np.array(pk); okno = np.array([1, 2, 3, 2, 1]) / 9
    for _ in range(2): pk = np.stack([np.convolve(np.r_[pk[-2:, j], pk[:, j], pk[:2, j]], okno, "valid") for j in (0, 1)], 1)
    trasy.append(np.vstack([pk, pk[:1]]).round(2).tolist()); print("petla", round(n[0]), "m", len(pk))

if MIASTO:
    import opis_miasta
    opis = opis_miasta.zloz(nd, dr, tg, rel, w_obszarze, r2, dict(sciany=sciany, barwy=barwy, budynki=budynki, linie=linie, przejscia=przejscia, ploty=ploty, zywoploty=zywoploty, slupy=slupy, drzewa=drzewa, auta=auta, trasy=trasy))
    json.dump(opis, open("dane/opis_miasto.json", "w", encoding="utf8"), ensure_ascii=False)
    print("ściany", collections.Counter(k.split("_")[0] for k, _ in sciany)); print("budynki", len(budynki), "drzewa", ile_foto, len(drzewa), "auta", ziarna, len(auta), {k: len(v) for k, v in slupy.items()}, "przejścia", len(przejscia))
    im, _ = podglad("miasto")
    for k, p in sciany:
        if k == "kostka": cv2.polylines(im, [px(p).astype(np.int32)], True, (255, 120, 0), 1)
    cv2.imwrite("dane/kontrola_miasto.jpg", im); sys.exit()

# ---- Cmentarz Stary: teren leży poza pobranym wycinkiem zdjęcia, więc drzewa i kraniec kwater są odczytane z podglądu
import cmentarz
pl_podgladu = lambda x, y: z_pl([[545934 + (x - 269) * 208 / 674, 520828 - y * 280 / 908]])[0]
OBRYS_C = CMENTARZE[0][:-1] if np.allclose(CMENTARZE[0][0], CMENTARZE[0][-1]) else CMENTARZE[0]
bramy = [nd[i] for i, t in tn.items() if t.get("barrier") == "gate" and i in nd and abs(cv2.pointPolygonTest(CMENTARZE[0], tuple(map(float, nd[i])), True)) < .5]
aleja_c = next([nd[i] for i in dr[w]] for w, t in tg.items() if t.get("highway") == "pedestrian" and sum(na_cmentarzu(nd[i]) for i in dr[w] if i in nd) > 8)
glowna = max(bramy, key=lambda p: p[1]); w_ = np.array(glowna) - np.array(aleja_c[8]); w_ /= np.hypot(*w_)
CMENTARZ = dict(p=[[round(float(v), 3) for v in q] for q in OBRYS_C], brama=[round(v, 3) for v in glowna], boczne=[[round(v, 3) for v in b] for b in bramy if b != glowna], kierunek=[round(float(v), 5) for v in w_],
                granica=[[round(float(v), 2) for v in pl_podgladu(*q)] for q in cmentarz.GRANICA_PX])
barwa = np.random.default_rng(7)
for x, y, r in cmentarz.DRZEWA_PX:
    p = pl_podgladu(x, y); m = int(barwa.integers(-14, 15)); drzewa.append([round(float(p[0]), 2), round(float(p[1]), 2), r, 168 + m, 186 + m, 122 + m])

# ---- Teren: NMT wygładzony, zero przy ul. Dąbrówki
nmt = cv2.GaussianBlur(cv2.imread("dane/nmt.tif", -1), (0, 0), 7)
def teren(p):
    q = do_pl(p); return cv2.remap(nmt, np.float32(q[:, 0] - 545950)[:, None], np.float32(521380 - q[:, 1])[:, None], cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)[:, 0]
z0 = float(teren([[0, 0]])[0]); krok = 10; gx, gy = np.arange(-800, 701, krok), np.arange(-900, 501, krok)
siat = np.stack(np.meshgrid(gx, gy), -1).reshape(-1, 2).astype(float); zz = teren(siat) - z0
zp = float(teren([BOISKO])[0] - z0)
d = np.hypot(np.maximum(0, np.maximum(STREFA[0] - siat[:, 0], siat[:, 0] - STREFA[2])), np.maximum(0, np.maximum(STREFA[1] - siat[:, 1], siat[:, 1] - STREFA[3])))
u = np.clip((d - 12) / 45, 0, 1); u = u * u * (3 - 2 * u); zz = zp * (1 - u) + zz * u

rogi_kadru = r2(z_px([[0, 0], [9600, 0], [9600, 7200], [0, 7200]]))
opis = dict(przes=PRZES.tolist(), strefa=list(STREFA), z_parku=zp, kadr=rogi_kadru,
            cmentarz=CMENTARZ, teren=dict(x0=-800, y0=-900, krok=krok, nx=len(gx), ny=len(gy), z=[round(float(v), 3) for v in zz]),
            sciany=[(k, r2(p)) for k, p in sciany], barwy=barwy, budynki=[{**b, "p": r2(b["p"])} for b in budynki],
            linie=[{**l, "p": r2(l["p"])} for l in linie], przejscia=[{**l, "p": r2(l["p"])} for l in przejscia],
            ploty=[{**l, "p": r2(l["p"])} for l in ploty], zywoploty=[r2(p) for p in zywoploty], slupy=slupy, drzewa=drzewa, auta=auta, trasy=trasy)
json.dump(opis, open("dane/opis.json", "w", encoding="utf8"), ensure_ascii=False)
print("ściany", collections.Counter(k.split("_")[0] for k, _ in sciany)); print("budynki", len(budynki), "drzewa", ile_foto, len(drzewa), "auta", ziarna, len(auta), {k: len(v) for k, v in slupy.items()}, "przejścia", len(przejscia), "strefa", [round(v) for v in STREFA], "z", round(zp, 2))

# Podgląd kontrolny
im, _ = podglad("osiedle")
for t in trasy: cv2.polylines(im, [px(t).astype(np.int32)], True, (255, 0, 255), 2)
cv2.imwrite("dane/kontrola.jpg", im)
