"""Krok 0: pobiera dane źródłowe do katalogu dane/ (OSM, model terenu, ortofotomapa 10 cm).

Uruchomienie: python pobierz.py [katalog]
Źródła: (c) OpenStreetMap contributors (ODbL); NMT i ortofotomapa: GUGiK, geoportal.gov.pl.
"""
import sys
import urllib.parse
import urllib.request
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import cv2
import numpy as np

KAT = Path(sys.argv[1] if len(sys.argv) > 1 else "dane")
GEO = "https://mapy.geoportal.gov.pl/wss/service/PZGIK"
OSM = "52.5470,19.6780,52.5560,19.6990"
X0, Y0, BOK, KOLUMNY, WIERSZE = 546230, 520540, 240, 4, 3          # kafle ortofotomapy w PL-1992


def pobierz(adres, dane=None):
    z = urllib.request.Request(adres, data=dane, headers={"User-Agent": "osm-map-tool/1.0"})
    with urllib.request.urlopen(z, timeout=100) as o:
        return o.read()


def osm():
    q = f'[out:json][timeout:80];(way({OSM});rel({OSM})["type"="multipolygon"];node({OSM})[~"."~"."];);out body;>;out skel qt;'
    (KAT / "osiedle.json").write_bytes(pobierz("https://overpass-api.de/api/interpreter", urllib.parse.urlencode({"data": q}).encode()))


def teren():
    q = "SERVICE=WCS&VERSION=2.0.1&REQUEST=GetCoverage&COVERAGEID=DTM_PL-KRON86-NH_TIFF&FORMAT=image/tiff&SUBSET=x(545950,547390)&SUBSET=y(520330,521380)"
    (KAT / "nmt.tif").write_bytes(pobierz(f"{GEO}/NMT/GRID1/WCS/DigitalTerrainModelFormatTIFF?{q}"))


def kafel(ij):
    x, y = X0 + ij[0] * BOK, Y0 + ij[1] * BOK
    q = f"SERVICE=WMS&VERSION=1.1.1&REQUEST=GetMap&LAYERS=Raster&STYLES=&SRS=EPSG:2180&FORMAT=image/jpeg&WIDTH={BOK * 10}&HEIGHT={BOK * 10}&BBOX={x},{y},{x + BOK},{y + BOK}"
    return cv2.imdecode(np.frombuffer(pobierz(f"{GEO}/ORTO/WMS/HighResolution?{q}"), np.uint8), cv2.IMREAD_COLOR)


KAT.mkdir(parents=True, exist_ok=True)
with ThreadPoolExecutor(6) as w:
    zadania = [w.submit(osm), w.submit(teren)]
    kafle = {(i, j): w.submit(kafel, (i, j)) for i in range(KOLUMNY) for j in range(WIERSZE)}
    for z in zadania: z.result()
    obraz = np.vstack([np.hstack([kafle[i, j].result() for i in range(KOLUMNY)]) for j in reversed(range(WIERSZE))])
cv2.imwrite(str(KAT / "orto10.png"), obraz)
print("pobrano do", KAT, obraz.shape)
