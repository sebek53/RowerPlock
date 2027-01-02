"""Krok 0b: dane dla Starego Miasta: OSM, model terenu i ortofotomapa 20 cm, do katalogu dane/.

Uruchomienie: python pobierz_miasto.py
Źródła: (c) OpenStreetMap contributors (ODbL); NMT i ortofotomapa: GUGiK, geoportal.gov.pl.
"""
import urllib.parse
import urllib.request
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import cv2
import numpy as np

KAT = Path("dane")
GEO = "https://mapy.geoportal.gov.pl/wss/service/PZGIK"
OSM = "52.5330,19.6700,52.5480,19.7080"
X0, Y0, BOK, KOLUMNY, WIERSZE, PIX = 545600, 519240, 320, 5, 5, 5   # kafle w PL-1992, piksele na metr
ZAPAS = 200                                                          # teren sięga dalej niż zdjęcie


def pobierz(adres, dane=None):
    z = urllib.request.Request(adres, data=dane, headers={"User-Agent": "osm-map-tool/1.0"})
    with urllib.request.urlopen(z, timeout=100) as o: return o.read()


def osm():
    q = f'[out:json][timeout:80];(way({OSM});rel({OSM})["type"="multipolygon"];node({OSM})[~"."~"."];);out body;>;out skel qt;'
    (KAT / "miasto.json").write_bytes(pobierz("https://overpass-api.de/api/interpreter", urllib.parse.urlencode({"data": q}).encode()))


def teren():
    x, y = X0 - ZAPAS, Y0 - ZAPAS; q = f"SERVICE=WCS&VERSION=2.0.1&REQUEST=GetCoverage&COVERAGEID=DTM_PL-KRON86-NH_TIFF&FORMAT=image/tiff&SUBSET=x({x},{X0 + BOK * KOLUMNY + ZAPAS})&SUBSET=y({y},{Y0 + BOK * WIERSZE + ZAPAS})"
    (KAT / "nmt_miasto.tif").write_bytes(pobierz(f"{GEO}/NMT/GRID1/WCS/DigitalTerrainModelFormatTIFF?{q}"))


def kafel(ij):
    x, y = X0 + ij[0] * BOK, Y0 + ij[1] * BOK
    q = f"SERVICE=WMS&VERSION=1.1.1&REQUEST=GetMap&LAYERS=Raster&STYLES=&SRS=EPSG:2180&FORMAT=image/jpeg&WIDTH={BOK * PIX}&HEIGHT={BOK * PIX}&BBOX={x},{y},{x + BOK},{y + BOK}"
    return cv2.imdecode(np.frombuffer(pobierz(f"{GEO}/ORTO/WMS/HighResolution?{q}"), np.uint8), cv2.IMREAD_COLOR)


if __name__ == "__main__":
    with ThreadPoolExecutor(5) as w:
        zadania = [w.submit(teren)] + ([] if (KAT / "miasto.json").exists() else [w.submit(osm)])
        kafle = {(i, j): w.submit(kafel, (i, j)) for i in range(KOLUMNY) for j in range(WIERSZE)}
        for z in zadania: z.result()
        obraz = np.vstack([np.hstack([kafle[i, j].result() for i in range(KOLUMNY)]) for j in reversed(range(WIERSZE))])
    cv2.imwrite(str(KAT / "orto_miasto.png"), obraz); print("pobrano", obraz.shape)
