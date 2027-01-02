"""Opis Starego Miasta: składa dane z OSM, zdjęcia i modelu terenu w ten sam schemat co opis osiedla.

Wywołuje go przygotuj.py w trybie "miasto". Wynik (dane/opis_miasto.json) dokłada do osiedla skrypt osiedle.py.
"""
import json
import math

import cv2
import numpy as np

from dane import OBSZAR_MIASTA, do_pl

WODA = 57.45                                            # poziom Wisły w modelu terenu
LEWO, GORA = 545400, 521040                             # narożnik pliku nmt_miasto.tif
POLUDNIE = -1700                                        # dokąd sięga siatka terenu


def wysokosci(x0, x1, krok, stare, nx):
    """Siatka terenu od POLUDNIE do starej siatki; stary fragment dostaje prawdziwe wartości tam, gdzie brakowało danych."""
    nmt = cv2.imread("dane/nmt_miasto.tif", -1).astype(np.float32)
    # Dno schodzi od brzegu w głąb rzeki, żeby dało się wjechać do wody, a nie po niej jeździć
    woda = cv2.morphologyEx((nmt < WODA + .17).astype(np.uint8), cv2.MORPH_OPEN, np.ones((25, 25)))
    glab = cv2.distanceTransform(woda, cv2.DIST_L2, 5)
    nmt = cv2.GaussianBlur(nmt, (0, 0), 4) - np.clip(glab * .12, 0, 2.5)
    def teren(p):
        q = do_pl(p)
        return cv2.remap(nmt, np.float32(q[:, 0] - LEWO)[:, None], np.float32(GORA - q[:, 1])[:, None], cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)[:, 0]
    gx, gy = np.arange(x0, x1 + 1, krok), np.arange(POLUDNIE, stare["y0"], krok)
    dol = teren(np.stack(np.meshgrid(gx, gy), -1).reshape(-1, 2).astype(float)).reshape(len(gy), len(gx))
    z = np.array(stare["z"]).reshape(stare["ny"], nx)
    gy2 = stare["y0"] + np.arange(stare["ny"]) * krok
    nowe = teren(np.stack(np.meshgrid(gx, gy2), -1).reshape(-1, 2).astype(float)).reshape(z.shape)
    # Poziom zera ze starego opisu: mediana różnicy w pasie, który mają oba pliki
    pas = np.s_[(gy2 > -560) & (gy2 < -420)]; z0 = float(np.median((nowe - z)[pas][:, 30:120]))
    u = np.clip((-480 - gy2) / 120, 0, 1)[:, None]      # łagodne przejście starych wysokości w nowe
    return dict(x0=x0, y0=POLUDNIE, krok=krok, nx=nx, ny=len(gy) + len(gy2), z0=z0), np.vstack([dol - z0, z * (1 - u) + (nowe - z0) * u])


def zloz(nd, dr, tg, rel, w_obszarze, r2, c):
    stary = json.load(open("dane/opis.json", encoding="utf8")); T = stary["teren"]
    teren, z = wysokosci(T["x0"], T["x0"] + (T["nx"] - 1) * T["krok"], T["krok"], T, T["nx"])
    sx0, sy0, sx1, sy1 = stary["strefa"]; gx = teren["x0"] + np.arange(teren["nx"]) * 10; gy = teren["y0"] + np.arange(teren["ny"]) * 10
    X, Y = np.meshgrid(gx, gy); d = np.hypot(np.maximum(0, np.maximum(sx0 - X, X - sx1)), np.maximum(0, np.maximum(sy0 - Y, Y - sy1)))
    u = np.clip((d - 12) / 45, 0, 1); u = u * u * (3 - 2 * u); z = stary["z_parku"] * (1 - u) + z * u     # wokół skateparku zostaje stary poziom
    place = []                                          # place z relacji: Stary Rynek
    for r in rel:
        if r["tags"].get("highway") == "pedestrian":
            for m in r["members"]:
                if m["role"] == "outer" and m["ref"] in dr: place.append(r2([nd[i] for i in dr[m["ref"]] if i in nd]))
    mola = [dict(p=r2([nd[i] for i in dr[w] if i in nd]), nazwa=t.get("name", "")) for w, t in tg.items() if t.get("man_made") == "pier" and any(w_obszarze(nd[i]) for i in dr[w] if i in nd)]
    plaze = [r2([nd[i] for i in dr[w] if i in nd]) for w, t in tg.items() if t.get("natural") == "beach"]
    return dict(obszar=[list(p) for p in OBSZAR_MIASTA], woda=WODA + .12 - teren["z0"], teren={**teren, "z": [round(float(v), 3) for v in z.ravel()]}, place=place, mola=mola, plaze=plaze,
                sciany=[(k, r2(p)) for k, p in c["sciany"]], barwy=c["barwy"], budynki=[{**b, "p": r2(b["p"])} for b in c["budynki"]], **{k: [{**l, "p": r2(l["p"])} for l in c[k]] for k in ("linie", "przejscia", "ploty")},
                zywoploty=[r2(p) for p in c["zywoploty"]], slupy=c["slupy"], drzewa=c["drzewa"], auta=c["auta"], trasy=c["trasy"])
