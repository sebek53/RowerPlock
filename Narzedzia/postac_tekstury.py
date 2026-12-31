# Tekstury postaci: 1024 px, w alfie ciała maska koszulki, żeby gra mogła zmieniać jej kolor.
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

TU = Path(__file__).parent
ZR, CEL = TU / "dane" / "postacie", TU.parent / "Assets" / "Tekstury"
# Odcień koszulki w skali OpenCV (0-180), najmniejsze nasycenie
KOSZULKI = {"cm001": ("Chlopiec", 92, 114, 105), "cf001": ("Dziewczyna", 138, 162, 90)}


def wczytaj(n):
    return np.array(Image.open(ZR / n).convert("RGB"))[:, :, ::-1].copy()          # OpenCV nie czyta TGA


for kod, (nazwa, od, do, nas) in KOSZULKI.items():
    for cz, pl in (("body", "cialo"), ("head", "glowa")):
        k = wczytaj(f"{kod}_{cz}_color.tga")
        alfa = np.zeros(k.shape[:2], np.uint8)
        if cz == "body":
            h, s, v = cv2.split(cv2.cvtColor(k, cv2.COLOR_BGR2HSV))
            m = ((h >= od) & (h <= do) & (s >= nas) & (v > 12)).astype(np.uint8) * 255
            m = cv2.morphologyEx(cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8)), cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
            # Tylko duże płaty materiału: drobne plamy to niebieskie nitki dżinsów albo nadruk
            n, plamy, stat, _ = cv2.connectedComponentsWithStats(m)
            for i in range(1, n):
                if stat[i, cv2.CC_STAT_AREA] > 9000:
                    alfa[plamy == i] = 255
            alfa = cv2.GaussianBlur(alfa, (0, 0), 1.2)
            sr = cv2.cvtColor(k, cv2.COLOR_BGR2GRAY)[alfa > 200].mean()
            print("MASKA", nazwa, f"{(alfa > 128).mean() * 100:.0f}% tekstury, jasnosc {sr:.0f}")
        w = cv2.resize(np.dstack([k, alfa]), (1024, 1024), interpolation=cv2.INTER_AREA)
        cv2.imwrite(str(CEL / f"{nazwa}_{pl}.png"), w if cz == "body" else w[:, :, :3])
        cv2.imwrite(str(CEL / f"{nazwa}_{pl}_n.png"), cv2.resize(wczytaj(f"{kod}_{cz}_normal.tga"), (1024, 1024) if cz == "body" else (512, 512), interpolation=cv2.INTER_AREA))
