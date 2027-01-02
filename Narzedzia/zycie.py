# Odcinki zastawione ławkami i słupkami podaje gra: bash Narzedzia/test.sh chodniki, potem ten skrypt jeszcze raz.
# Dane do życia na osiedlu: sieć chodników dla przechodniów, trasy wyzwań, kapsle i stada gołębi. Wynik: Assets/Modele/zycie.json
import json
import math
from pathlib import Path

import networkx as nx
import numpy as np

import cmentarz
import miasto

TU = Path(__file__).parent
D = json.loads((TU / "dane" / "opis.json").read_text(encoding="utf-8"))
miasto.dolacz(D)
os_ = json.loads((TU.parent / "Assets/Modele/osiedle.json").read_text(encoding="utf-8"))
SRODEK, ZASIEG = (-250, -110), 330
PIESZE = {"footway", "pedestrian", "path", "living_street", "cycleway"}
JEZDNE = PIESZE | {"service", "residential"}
ULICE = {"service", "residential", "living_street", "unclassified", "tertiary", "secondary", "secondary_link"}


def wczytaj_zastawione():
    p = TU / "../Logi/chodniki0/zastawione.csv"
    w = p.read_text().split() if p.exists() else []
    return [{tuple(round(float(x), 2) for x in o.removeprefix("auto,").split(",")) for o in w if o.startswith("auto") == auto} for auto in (False, True)]


ZASTAWIONE, ZASTAWIONE_AUTO = wczytaj_zastawione()
AUTA = [(-p[0], -p[2], math.radians(p[3]), os_["auta"][int(p[4])]) for p in zip(*[iter(os_["parking"])] * 8)]
PNIE = [(-t[0], -t[2]) for t in zip(*[iter(os_["drzewa"])] * 8)]


def w_kratki(lista, bok=8):
    """Dzieli punkty na kwadraty, żeby przy każdym odcinku nie przeglądać całego miasta."""
    k = {}
    for e in lista:
        k.setdefault((int(e[0] // bok), int(e[1] // bok)), []).append(e)
    return lambda x, y: [e for a in (-1, 0, 1) for b in (-1, 0, 1) for e in k.get((int(x // bok) + a, int(y // bok) + b), ())]


auta_przy, pnie_przy = w_kratki(AUTA), w_kratki(PNIE)


def wolny(p, q, luz=.6):
    """Czy da się przejechać: bez zaparkowanych aut, pni i przeszkód wykrytych przez grę. Luz to połowa szerokości pojazdu."""
    if tuple(gra(p) + gra(q)) in ZASTAWIONE or tuple(gra(q) + gra(p)) in ZASTAWIONE:
        return False
    sx, sy = (p[0] + q[0]) / 2, (p[1] + q[1]) / 2
    probki = [(p[0] + (q[0] - p[0]) * i / 6, p[1] + (q[1] - p[1]) * i / 6) for i in range(7)]
    for x, y, kat, a in auta_przy(sx, sy):
        if abs(x - sx) < 7 and abs(y - sy) < 7:
            for u, v in probki:
                dx, dz = x - u, y - v                       # w grze obie osie są odwrócone
                if abs(dx * math.sin(kat) + dz * math.cos(kat)) < a["l"] / 2 + luz and abs(dx * math.cos(kat) - dz * math.sin(kat)) < a["w"] / 2 + luz:
                    return False
    return not any(abs(x - sx) < 5 and abs(y - sy) < 5 and min(math.dist((x, y), s) for s in probki) < luz + .25 for x, y in pnie_przy(sx, sy))


def gra(p):
    return [round(-p[0], 2), round(-p[1], 2)]


def graf(rodzaje, wszystkie=False, luz=.6, zasieg=ZASIEG, szerokie=99, zachod=False, srodmiescie=False):
    """Punkty bliższe niż 1,5 m to jedno skrzyżowanie; długie odcinki dzielone co 6 m. Inne drogi wchodzą, gdy są szerokie."""
    g, kratka = nx.Graph(), {}; w_zasiegu = lambda p: math.dist(p, SRODEK) < zasieg or zachod and cmentarz.w_zachodzie(p) or srodmiescie and (miasto.w_miescie(p, D) or miasto.wewn(p, D["kadr"]))

    def wezel(p):
        i, j = round(p[0] / 1.5), round(p[1] / 1.5)
        for a in (0, -1, 1):
            for b in (0, -1, 1):
                w = kratka.get((i + a, j + b))
                if w and math.dist(w, p) < 1.5:
                    return w
        kratka[i, j] = p
        return p

    for l in D["linie"]:
        if l["schody"] or l["rodzaj"] not in rodzaje and (l["rodzaj"] not in PIESZE or l["s"] < szerokie):
            continue
        for a, b in zip(l["p"], l["p"][1:]):
            n = max(1, math.ceil(math.dist(a, b) / 6))
            pp = [wezel((a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n)) for i in range(n + 1)]
            for p, q in zip(pp, pp[1:]):
                if p != q and (wszystkie or wolny(p, q, luz)) and w_zasiegu(p) and w_zasiegu(q):
                    g.add_edge(p, q, w=math.dist(p, q) * (1 if l["rodzaj"] in PIESZE else 1.6))
    return g.subgraph(max(nx.connected_components(g), key=len)).copy()


def bliski(g, x, z):
    return min(g, key=lambda p: math.dist(p, (-x, -z)))


def trasa(g, punkty):
    w = []
    for a, b in zip(punkty, punkty[1:]):
        s = nx.shortest_path(g, bliski(g, *a), bliski(g, *b), weight="w")
        w += s if not w else s[1:]
    return w


def odchylka(a, b, p):
    dl = math.dist(a, b) or 1
    return abs((b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0])) / dl


def prosto(w, i, j):
    """Czy z punktu i do j da się jechać na wprost: trasa nie odbiega od prostej i nie stoi na niej auto ani drzewo."""
    a, b = w[i], w[j]
    n = max(1, round(math.dist(a, b) / 4))
    pp = [(a[0] + (b[0] - a[0]) * k / n, a[1] + (b[1] - a[1]) * k / n) for k in range(n + 1)]
    return all(odchylka(a, b, p) < 2 for p in w[i:j]) and all(wolny(p, q) for p, q in zip(pp, pp[1:]))


def bramki(w, co=34):
    """Od bramki do bramki można jechać prosto, więc droga jest jednoznaczna i wolna od przeszkód."""
    b = [0]
    while b[-1] < len(w) - 1:
        i = b[-1]
        dalej = [j for j in range(i + 1, min(i + 30, len(w))) if math.dist(w[i], w[j]) < co and prosto(w, i, j)]
        b.append(max(dalej, default=i + 1))
    # Bramki tuż obok siebie zlewają się w jedną, o ile po drodze nic nie stoi
    for k in range(len(b) - 2, 0, -1):
        if math.dist(w[b[k]], w[b[k - 1]]) < 7 and (prosto(w, b[k - 1], b[k + 1]) or math.dist(w[b[k]], w[b[k - 1]]) < 4):
            del b[k]
    return [w[k] for k in b]


def skroty(g):
    """Krótkie przejazdy po trawie tam, gdzie chodnik jest zastawiony albo urwany."""
    kosze = {}
    for p in g:
        kosze.setdefault((int(p[0] // 12), int(p[1] // 12)), []).append(p)
    w = []
    for p in g:
        i, j = int(p[0] // 12), int(p[1] // 12)
        w += [(p, q) for a in (-1, 0, 1) for b in (-1, 0, 1) for q in kosze.get((i + a, j + b), []) if p < q and math.dist(p, q) < 12 and not g.has_edge(p, q)]
    return w


calosc = graf(JEZDNE, True)
cale_miasto = graf(JEZDNE, True, srodmiescie=True)
trawa = skroty(calosc)
(TU.parent / "Logi/odcinki.csv").write_text("\n".join(",".join(map(str, gra(p) + gra(q))) for p, q in [*cale_miasto.edges, *trawa]))
piesze, jezdne, piesze_miasta = graf(PIESZE), calosc.copy(), graf(PIESZE, srodmiescie=True)
jezdne.remove_edges_from([e for e in calosc.edges if not wolny(*e)])
jezdne.add_edges_from([(p, q, dict(w=2.5 * math.dist(p, q) + 4)) for p, q in trawa if wolny(p, q)])
jezdne = jezdne.subgraph(max(nx.connected_components(jezdne), key=len)).copy()
st = {s["nazwa"]: (s["p"][0], s["p"][2]) for s in os_["starty"]}
aleja, skwer, wieze = (next(v for k, v in st.items() if k.startswith(n)) for n in ("Aleja", "Skwer", "Wie"))
boisko = next((b["p"][0], b["p"][2]) for b in os_["boiska"] if b["noga"])
wyzwania = []
for nazwa, punkty in (("Sprint aleją", [aleja, skwer]), ("Na boiska", [skwer, boisko]), ("Do wieżowców", [aleja, wieze]), ("Wielka pętla", [skwer, aleja, wieze, (150, 230), boisko, skwer])):
    w = trasa(jezdne, punkty)
    # Start kawałek dalej niż miejsce pojawiania się gracza, żeby wyzwanie nie włączało się samo
    while math.dist(w[0], (-punkty[0][0], -punkty[0][1])) < 24:
        del w[0]
    b = bramki(w)
    dl = sum(math.dist(p, q) for p, q in zip(w, w[1:]))
    wyzwania.append(dict(nazwa=nazwa, dlugosc=round(dl), p=[c for p in b for c in gra(p)]))
    print("WYZWANIE", nazwa, round(dl), "m, bramek", len(b))

# Kapsle: zawsze najdalej od już położonych, więc rozkładają się po całym osiedlu
kandydaci = [p for p in piesze if math.dist(p, SRODEK) < 290]
kapsle = [bliski(piesze, *aleja)]
while len(kapsle) < 25:
    kapsle.append(max(kandydaci, key=lambda p: min(math.dist(p, q) for q in kapsle)))
del kapsle[0]
# Sześć w skateparku i na boiskach: dno bowla, pumptrack, hopy
px, pz = D["przes"]
park = [(24.5, 113), (-82.5, 135), (-48, 150), (0, 100), (-56, 95)]
kapsle = [gra(p) for p in kapsle] + [[round(x - px, 2), round(z - pz, 2)] for x, z in park] + [[boisko[0], boisko[1]]]

golebie = [gra(bliski(piesze, *p)) for p in (skwer, (skwer[0] - 14, skwer[1] + 9), (aleja[0] + 6, aleja[1] + 25), (250, 150), (120, 170), wieze, (330, 10), (400, 40))]

# Policja: radiowóz jeździ ulicami i szerokimi alejami, policjanci biegają wszędzie, gdzie da się przejść
ulice = graf(ULICE, luz=1.05, zasieg=470, szerokie=3.9, srodmiescie=True)
(TU.parent / "Logi/odcinki_auto.csv").write_text("\n".join(",".join(map(str, gra(p) + gra(q))) for p, q in graf(ULICE, True, zasieg=470, szerokie=3.9, srodmiescie=True).edges))
ulice.remove_edges_from([(p, q) for p, q in list(ulice.edges) if {tuple(gra(p) + gra(q)), tuple(gra(q) + gra(p))} & ZASTAWIONE_AUTO])
ulice = ulice.subgraph(max(nx.connected_components(ulice), key=len)).copy()
biegowe = graf(JEZDNE | ULICE, True, zasieg=400, zachod=True, srodmiescie=True)
biegowe.remove_edges_from([e for e in list(biegowe.edges) if not wolny(*e, .35) or any(cmentarz.odleglosc(b, *e) < 1.5 for b in D["cmentarz"]["boczne"])])
biegowe.add_edges_from([(p, q, dict(w=1.3 * math.dist(p, q))) for p, q in skroty(biegowe) if wolny(p, q, .35) and not any(cmentarz.wewn(e, D["cmentarz"]["p"]) for e in (p, q))])
biegowe = biegowe.subgraph(max(nx.connected_components(biegowe), key=len)).copy()

# Studzienki: równomiernie po osiedlu, z dala od kapsli i wyzwań. Kanał łączy dwie studzienki, gdy żadna trzecia nie leży między nimi.
zajete = [(-x, -z) for x, z in kapsle] + [(-w["p"][i], -w["p"][i + 1]) for w in wyzwania for i in range(0, len(w["p"]), 2)]
wolne = [p for p in piesze if math.dist(p, SRODEK) < 275 and min(math.dist(p, q) for q in zajete) > 5]
wlazy = [min(wolne, key=lambda p: abs(math.dist(p, (-aleja[0], -aleja[1])) - 20))]
while len(wlazy) < 16:
    wlazy.append(max(wolne, key=lambda p: min(math.dist(p, q) for q in wlazy)))


def sasiedzi(w):
    return [(i, j) for i, p in enumerate(w) for j, q in enumerate(w) if i < j and not any(max(math.dist(p, r), math.dist(q, r)) < math.dist(p, q) for r in w)]


tunele = sasiedzi(wlazy); tunele_osiedla = len(tunele)

# Stare Miasto i łącznik z osiedlem. Dopisane na końcu, bo zapisane u graczy lampy i hale mają numery po kolei.
TEREN = np.array(os_["terenZ"]).reshape(os_["terenNy"], os_["terenNx"])


def teren(x, y):
    a, b = (x - os_["terenX"]) / os_["terenKrok"], (y - os_["terenY"]) / os_["terenKrok"]
    i, j = min(max(int(a), 0), TEREN.shape[1] - 2), min(max(int(b), 0), TEREN.shape[0] - 2); a -= i; b -= j
    return float((TEREN[j, i] * (1 - a) + TEREN[j, i + 1] * a) * (1 - b) + (TEREN[j + 1, i] * (1 - a) + TEREN[j + 1, i + 1] * a) * b)


def zapas(p, q, bok=9):
    """O ile metrów teren wystaje nad prostą łączącą studzienki; ujemne to niecka, w której tunel byłby za płytko. Sprawdza też pas zakrętów."""
    l = math.dist(p, q); n = ((q[1] - p[1]) / l, (p[0] - q[0]) / l); zp, zq = teren(*p), teren(*q); ile = int(l / 5) + 1
    return min(teren(p[0] + (q[0] - p[0]) * i / ile + n[0] * w, p[1] + (q[1] - p[1]) * i / ile + n[1] * w) - (zp + (zq - zp) * i / ile) for i in range(ile + 1) for w in (-bok, 0, bok))


def pod_kanal(p):
    """Płaskie miejsce nad skarpą, w śródmieściu albo w pasie między osiedlem a ulicą Bielską; nie pod autem ani drzewem."""
    if abs(p[0]) > 450 or not (-1235 < p[1] < -560 or -560 <= p[1] < -290 and abs(p[0] + 25 + (p[1] + 267) * -.12) < 45) or teren(*p) < -7: return False
    return min(teren(p[0] + a, p[1] + b) for a in (-12, 0, 12) for b in (-12, 0, 12)) - teren(*p) > -1 and all(math.dist(p, a[:2]) > 3.2 for a in AUTA) and all(math.dist(p, d) > 1.5 for d in PNIE)


miejskie = [p for p in biegowe if pod_kanal(p)]
RYNEK, POD_KATEDRA = (-160, -930), (170, -1190)
wlazy += [min(miejskie, key=lambda p: math.dist(p, q)) for q in (RYNEK, POD_KATEDRA)]
while len(wlazy) < 40:
    wlazy.append(max(miejskie, key=lambda p: min(math.dist(p, q) for q in wlazy)))
tunele += [(i, j) for i, j in sasiedzi(wlazy) if j >= 16 and math.dist(wlazy[i], wlazy[j]) < 260 and zapas(wlazy[i], wlazy[j]) > -1.2]
assert nx.is_connected(nx.Graph(tunele)) and len(nx.Graph(tunele)) == len(wlazy), "kanały rozpadły się na osobne części"


def miejsce(p):
    """Nazwa najbliższej ulicy, do tabliczki w kanale."""
    return min(((min(math.dist(p, q) for q in l["p"]), l["nazwa"]) for l in D["linie"] if l.get("nazwa")))[1]


def siec(g):
    k = {p: i for i, p in enumerate(g)}
    return dict(w=[c for p in g for c in gra(p)], k=[k[x] for e in g.edges for x in e])


# Dozwolona prędkość: główne ulice 50, osiedlowe 30, strefy zamieszkania i parkingi 20 km/h
PREDKOSC = {"secondary": 50, "secondary_link": 50, "tertiary": 50, "unclassified": 40, "residential": 30}
odcinki = [(a, b, PREDKOSC.get(l["rodzaj"], 20)) for l in D["linie"] if l["rodzaj"] in ULICE for a, b in zip(l["p"], l["p"][1:])]


def do_odcinka(p, a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]; u = min(1, max(0, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / max(1e-6, dx * dx + dy * dy)))
    return math.dist(p, (a[0] + dx * u, a[1] + dy * u))


limity = [min(odcinki, key=lambda o: do_odcinka(p, *o[:2]))[2] for p in ulice]

# Miejsca do odkrycia: z nazw budynków i z tego, co zbudowaliśmy sami
kx, ky = ([p[i] for p in D["kadr"] + D["cmentarz"]["p"] + D["miasto"]["obszar"]] for i in (0, 1))
DO_ODKRYCIA = {"Urząd Miasta": "Ratusz", "Kościół pw. Świętego Bart": "Fara św. Bartłomieja", "Katedra pw": "Katedra Płocka", "Muzeum Diec": "Muzeum Diecezjalne", "Odwach": None, "Amfiteatr": None, "Molo Cafe": "Molo", "NoveKino": "Kino Przedwiośnie",
               "Kościół św. Dom": "Kościół św. Dominika", "Muzeum Żyd": "Muzeum Żydów Mazowieckich", "Hotel Tumski": None, "Archiwum": "Archiwum Państwowe", "Książnica": "Książnica Płocka", "C.H. Tayger": "Galeria Tayger",
               "SDK Spółdzielczy": "Spółdzielczy Dom Kultury", "Top Market": None, "Galeria Mosty": None, "Bricomarché": None, "Hotel Płock": "Hotel Płock", "Cortez": None, "Biedronka": None, "Urząd Pocztowy": "Poczta", "Teatr Dramatyczny": "Teatr Dramatyczny",
               "Zespół Szkół Centrum": "Centrum Edukacji", "Omni Centrum": None, "PKO BP": None, "Świątynia": "Świątynia Miłosierdzia", "Petromedika": None, "Aldi": None, "Aquapark": None, "Delikatesy": "Delikatesy Centrum", "Przychodnia": None}


def w_kadrze(p):
    k = D["kadr"]; return miasto.w_miescie(p, D) or len({(b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]) > 0 for a, b in zip(k, k[1:] + k[:1])}) == 1


miejsca, uzyte = [], set()
for b in D["budynki"]:
    klucz = next((k for k in DO_ODKRYCIA if (b.get("nazwa") or "").startswith(k)), None); c = [sum(q[i] for q in b["p"]) / len(b["p"]) for i in (0, 1)]
    if klucz and w_kadrze(c):
        nazwa = DO_ODKRYCIA[klucz] or klucz; r = max(math.dist(c, q) for q in b["p"]) + 14
        if nazwa in uzyte:
            continue
        uzyte.add(nazwa); miejsca.append(dict(nazwa=nazwa, x=round(-c[0], 1), z=round(-c[1], 1), r=round(r, 1)))
mapa_ = json.loads((TU.parent / "Assets/Modele/mapa.json").read_text(encoding="utf-8"))["starty"]; ox, _, oz = os_["przesuniecie"]
inne = [("Ogródek Jordanowski", -352, -183, 30), ("Cmentarz Stary", *D["cmentarz"]["brama"], 22)] + [(n, -(mapa_[i]["p"][0] + ox), -(mapa_[i]["p"][2] + oz), r) for n, i, r in (("Skatepark", 1, 32), ("Wieża startowa", 2, 14), ("Góra", 3, 30))]
miejsca += [dict(nazwa=n, x=round(-x, 1), z=round(-y, 1), r=r) for n, x, y, r in inne]
miejsca += [dict(nazwa=s["nazwa"], x=s["p"][0], z=s["p"][2], r=16) for s in os_["starty"] + os_["startyMiasta"]] + [dict(nazwa="Boisko piłkarskie" if b["noga"] else f"Boisko do kosza {i}" if i > 1 else "Boisko do kosza", x=b["p"][0], z=b["p"][2], r=20) for i, b in enumerate(sorted(os_["boiska"], key=lambda b: not b["noga"]))]


def rysuj_mape(bok=1536):
    """Plan osiedla na obrazku; zwraca jego rogi w metrach mapy."""
    from PIL import Image, ImageDraw
    xs, ys = kx + [-m["x"] for m in miejsca], ky + [-m["z"] for m in miejsca]; x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys); w = max(x1 - x0, y1 - y0) + 20; cx, cy = (x0 + x1) / 2, (y0 + y1) / 2; x0, y0 = cx - w / 2, cy - w / 2; sk = bok * 2 / w
    ob = Image.new("RGB", (bok * 2, bok * 2), (118, 146, 92)); r = ImageDraw.Draw(ob); P = lambda p: ((p[0] - x0) * sk, (w - (p[1] - y0)) * sk)
    barwy = {"chodnik": (214, 200, 188), "aleja": (232, 222, 204), "rower": (196, 132, 118), "asfalt": (150, 152, 158), "rdzen": (150, 152, 158), "parking": (172, 172, 174), "kostka": (202, 192, 182), "zwir": (206, 194, 166), "kwatery": (172, 176, 160), "boisko": (176, 104, 84), "plac": (226, 170, 90), "bieznia": (176, 104, 84), "woda": (110, 170, 205), "trawa": (128, 158, 98), "luka": (128, 158, 98), "wyspa": (202, 192, 182), "plaza": (236, 220, 176), "rynek": (226, 220, 210)}
    for k in ("trawa", "kostka", "luka", "wyspa", "plaza", "parking", "asfalt", "rdzen", "zwir", "bieznia", "boisko", "plac", "chodnik", "rower", "aleja", "woda", "rynek"):
        for s in D["sciany"]:
            if s[0].split("_")[0] == k and len(s[1]) > 2:
                r.polygon([P(q) for q in s[1]], fill=barwy[k])
    t = D["teren"]                                       # Wisła: wszystko poniżej poziomu wody
    for j in range(t["ny"] - 1):
        for i in range(t["nx"] - 1):
            if t["z"][j * t["nx"] + i] < D["miasto"]["woda"]:
                x, y = t["x0"] + i * t["krok"], t["y0"] + j * t["krok"]; x = x if i else x - 300; r.polygon([P(q) for q in ((x - 5, y - 5), (t["x0"] + i * t["krok"] + 5.5, y - 5), (t["x0"] + i * t["krok"] + 5.5, y + 5.5), (x - 5, y + 5.5))], fill=(104, 142, 168))
    for m in D["miasto"]["mola"]:
        if len(m["p"]) > 7:
            r.polygon([P(q) for q in m["p"]], fill=(226, 220, 210))
    g = D["cmentarz"]; r.polygon([P(q) for q in g["p"]], fill=(150, 166, 132), outline=(96, 104, 92), width=4)
    for l in D["linie"]:
        if any(cmentarz.wewn(q, g["p"]) for q in l["p"]):
            r.line([P(q) for q in l["p"]], fill=(222, 214, 198), width=3)
        if l["rodzaj"] in PREDKOSC:
            r.line([P(q) for q in l["p"]], fill=(246, 226, 160) if PREDKOSC[l["rodzaj"]] > 30 else (238, 238, 234), width=max(3, int(l["s"] * sk)), joint="curve")
    for t in zip(*[iter(os_["drzewa"])] * 8):
        x, y = P((-t[0], -t[2])); q = max(2, t[3] * sk * .5); r.ellipse((x - q, y - q, x + q, y + q), fill=(92, 126, 72))
    for b in D["budynki"]:
        r.polygon([P(q) for q in b["p"]], fill=(226, 186, 150) if b.get("nazwa") else (198, 176, 158), outline=(120, 96, 82), width=3)
    r.polygon([P(q) for q in ((-403, -150), (-403, -191), (-376, -191), (-376, -206), (-303, -208), (-302, -166), (-371, -163), (-371, -151))], fill=(240, 196, 84), outline=(190, 70, 50), width=4)
    cel = TU.parent / "Assets/Tekstury/mapa.png"; ob.resize((bok, bok), Image.LANCZOS).save(cel); return [round(v, 2) for v in (x0, y0, x0 + w, y0 + w)]


# Najpierw punkty osiedla, potem śródmieście: gra losuje znaleziska tylko z pierwszej części
punkty = [p for p in piesze_miasta if p in piesze] + [p for p in piesze_miasta if p not in piesze]
nr = {p: i for i, p in enumerate(punkty)}
dane = dict(wezly=[c for p in punkty for c in gra(p)], naOsiedlu=sum(p in piesze for p in piesze_miasta), krawedzie=[nr[x] for e in piesze_miasta.edges for x in e], wyzwania=wyzwania, kapsle=[c for p in kapsle for c in p], golebie=[c for p in golebie for c in p],
            ulice=siec(ulice) | dict(v=limity), biegowe=siec(biegowe), miejsca=miejsca, mapa=rysuj_mape(), wlazy=[c for p in wlazy for c in gra(p)], tunele=[x for e in tunele for x in e], tuneleOsiedla=tunele_osiedla, nazwyWlazow=[miejsce(p) for p in wlazy])
(TU.parent / "Assets/Modele/zycie.json").write_text(json.dumps(dane, ensure_ascii=False), encoding="utf-8")
print("MIEJSCA", [(m["nazwa"], m["x"], m["z"]) for m in miejsca], "LIMITY", {v: limity.count(v) for v in set(limity)})
print("CHODNIKI", len(piesze), "wezlow, kapsli", len(kapsle))
print("ULICE", len(ulice), "BIEGOWE", len(biegowe), "STUDZIENKI", list(zip(dane["nazwyWlazow"], map(gra, wlazy))), "TUNELE", [(a, b, round(math.dist(wlazy[a], wlazy[b]))) for a, b in tunele])
