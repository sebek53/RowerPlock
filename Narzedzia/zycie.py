# Odcinki zastawione ławkami i słupkami podaje gra: bash Narzedzia/test.sh chodniki, potem ten skrypt jeszcze raz.
# Dane do życia na osiedlu: sieć chodników dla przechodniów, trasy wyzwań, kapsle i stada gołębi. Wynik: Assets/Modele/zycie.json
import json
import math
from pathlib import Path

import networkx as nx

TU = Path(__file__).parent
D = json.loads((TU / "dane" / "opis.json").read_text(encoding="utf-8"))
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


def wolny(p, q, luz=.6):
    """Czy da się przejechać: bez zaparkowanych aut, pni i przeszkód wykrytych przez grę. Luz to połowa szerokości pojazdu."""
    if tuple(gra(p) + gra(q)) in ZASTAWIONE or tuple(gra(q) + gra(p)) in ZASTAWIONE:
        return False
    sx, sy = (p[0] + q[0]) / 2, (p[1] + q[1]) / 2
    probki = [(p[0] + (q[0] - p[0]) * i / 6, p[1] + (q[1] - p[1]) * i / 6) for i in range(7)]
    for x, y, kat, a in AUTA:
        if abs(x - sx) < 7 and abs(y - sy) < 7:
            for u, v in probki:
                dx, dz = x - u, y - v                       # w grze obie osie są odwrócone
                if abs(dx * math.sin(kat) + dz * math.cos(kat)) < a["l"] / 2 + luz and abs(dx * math.cos(kat) - dz * math.sin(kat)) < a["w"] / 2 + luz:
                    return False
    return not any(abs(x - sx) < 5 and abs(y - sy) < 5 and min(math.dist((x, y), s) for s in probki) < luz + .25 for x, y in PNIE)


def gra(p):
    return [round(-p[0], 2), round(-p[1], 2)]


def graf(rodzaje, wszystkie=False, luz=.6, zasieg=ZASIEG, szerokie=99):
    """Punkty bliższe niż 1,5 m to jedno skrzyżowanie; długie odcinki dzielone co 6 m. Inne drogi wchodzą, gdy są szerokie."""
    g, kratka = nx.Graph(), {}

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
                if p != q and (wszystkie or wolny(p, q, luz)) and math.dist(p, SRODEK) < zasieg and math.dist(q, SRODEK) < zasieg:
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
trawa = skroty(calosc)
(TU.parent / "Logi/odcinki.csv").write_text("\n".join(",".join(map(str, gra(p) + gra(q))) for p, q in [*calosc.edges, *trawa]))
piesze, jezdne = graf(PIESZE), calosc.copy()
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
ulice = graf(ULICE, luz=1.05, zasieg=470, szerokie=3.9)
(TU.parent / "Logi/odcinki_auto.csv").write_text("\n".join(",".join(map(str, gra(p) + gra(q))) for p, q in graf(ULICE, True, zasieg=470, szerokie=3.9).edges))
ulice.remove_edges_from([(p, q) for p, q in list(ulice.edges) if {tuple(gra(p) + gra(q)), tuple(gra(q) + gra(p))} & ZASTAWIONE_AUTO])
ulice = ulice.subgraph(max(nx.connected_components(ulice), key=len)).copy()
biegowe = graf(JEZDNE | ULICE, True, zasieg=400)
biegowe.remove_edges_from([e for e in list(biegowe.edges) if not wolny(*e, .35)])
biegowe.add_edges_from([(p, q, dict(w=1.3 * math.dist(p, q))) for p, q in skroty(biegowe) if wolny(p, q, .35)])
biegowe = biegowe.subgraph(max(nx.connected_components(biegowe), key=len)).copy()

# Studzienki: równomiernie po osiedlu, z dala od kapsli i wyzwań. Kanał łączy dwie studzienki, gdy żadna trzecia nie leży między nimi.
zajete = [(-x, -z) for x, z in kapsle] + [(-w["p"][i], -w["p"][i + 1]) for w in wyzwania for i in range(0, len(w["p"]), 2)]
wolne = [p for p in piesze if math.dist(p, SRODEK) < 275 and min(math.dist(p, q) for q in zajete) > 5]
wlazy = [min(wolne, key=lambda p: abs(math.dist(p, (-aleja[0], -aleja[1])) - 20))]
while len(wlazy) < 16:
    wlazy.append(max(wolne, key=lambda p: min(math.dist(p, q) for q in wlazy)))
tunele = [(i, j) for i, p in enumerate(wlazy) for j, q in enumerate(wlazy) if i < j and not any(max(math.dist(p, r), math.dist(q, r)) < math.dist(p, q) for r in wlazy)]


def miejsce(p):
    """Nazwa najbliższej ulicy, do tabliczki w kanale."""
    return min(((min(math.dist(p, q) for q in l["p"]), l["nazwa"]) for l in D["linie"] if l.get("nazwa")))[1]


def siec(g):
    k = {p: i for i, p in enumerate(g)}
    return dict(w=[c for p in g for c in gra(p)], k=[k[x] for e in g.edges for x in e])


nr = {p: i for i, p in enumerate(piesze)}
dane = dict(wezly=[c for p in piesze for c in gra(p)], krawedzie=[nr[x] for e in piesze.edges for x in e], wyzwania=wyzwania, kapsle=[c for p in kapsle for c in p], golebie=[c for p in golebie for c in p],
            ulice=siec(ulice), biegowe=siec(biegowe), wlazy=[c for p in wlazy for c in gra(p)], tunele=[x for e in tunele for x in e], nazwyWlazow=[miejsce(p) for p in wlazy])
(TU.parent / "Assets/Modele/zycie.json").write_text(json.dumps(dane, ensure_ascii=False), encoding="utf-8")
print("CHODNIKI", len(piesze), "wezlow, kapsli", len(kapsle))
print("ULICE", len(ulice), "BIEGOWE", len(biegowe), "STUDZIENKI", list(zip(dane["nazwyWlazow"], map(gra, wlazy))), "TUNELE", [(a, b, round(math.dist(wlazy[a], wlazy[b]))) for a, b in tunele])
