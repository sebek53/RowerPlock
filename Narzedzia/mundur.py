"""Tekstury munduru policjantów i ubrań ratowników z ubrań zwykłych postaci: zostają fałdy materiału, zmienia się kolor, dochodzą pasy odblaskowe i napisy.

Kanał alfa oryginału to maska koszulki. Wynik: {Chlopiec,Dziewczyna}_mundur.png i {Chlopiec,Dziewczyna}_ratownik.png.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

TU = Path(__file__).parent.parent / "Assets" / "Tekstury"
SREBRO, ZOLTY = (206, 212, 216), (196, 216, 40)
# Nazwa pliku: kolor koszuli, spodni i kamizelki, napis z tyłu
WZORY = {"mundur": ((30, 40, 74), (24, 29, 46), (17, 21, 36), "POLICJA"), "ratownik": ((196, 28, 24), (190, 30, 26), (206, 32, 26), "RATOWNIK")}
# Położenie części na teksturze 1024 x 1024: nogawki, plecy i przód (x0, y0, x1, y1), pasy na rękawach
UKLAD = {
    "Chlopiec": dict(nogawki=[(0, 0, 314, 476), (712, 0, 1024, 476)], plecy=(372, 70, 650, 440), przod=(372, 520, 650, 840), rekawy=[("h", 0, 312, 690), ("h", 706, 1024, 690)], nogi_pas=[(0, 312, 330), (712, 1024, 330)], buty=(210, 700, 820, 1024), pasek=[(0, 20, 314, 62), (712, 20, 1024, 62)]),
    "Dziewczyna": dict(nogawki=[(0, 540, 344, 1024), (680, 540, 1024, 1024)], plecy=(372, 70, 650, 370), przod=(372, 470, 650, 756), rekawy=[("v", 264, 530, 130), ("v", 264, 530, 894)], nogi_pas=[(0, 344, 870), (680, 1024, 870)], buty=(110, 0, 910, 292), pasek=[(0, 582, 344, 626), (680, 582, 1024, 626)]),
}


def czcionka(rozmiar): return ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", rozmiar)


def zabarw(rgb, maska, kolor):
    """Kolor razy jasność materiału względem średniej, żeby fałdy były widoczne."""
    j = rgb.mean(2); sr = np.median(j[maska]); f = np.clip(j / max(1, sr), .45, 1.7)[..., None]; rgb[maska] = np.clip(np.array(kolor) * f, 0, 255)[maska]


def napis(ob, tekst, sr, wys, kolor, odwroc=False):
    f = czcionka(wys); w = ImageDraw.Draw(ob).textbbox((0, 0), tekst, font=f); t = Image.new("RGBA", (w[2] + 8, w[3] + 8)); ImageDraw.Draw(t).text((4, 2), tekst, font=f, fill=kolor)
    if odwroc: t = t.rotate(180)
    ob.paste(t, (int(sr[0] - t.width / 2), int(sr[1] - t.height / 2)), t)


def mundur(kto, wzor):
    koszula_k, spodnie_k, kamizelka_k, tekst = WZORY[wzor]; policja = wzor == "mundur"; u = UKLAD[kto]; z = np.array(Image.open(TU / f"{kto}_cialo.png").convert("RGBA")).astype(float); rgb, alfa = z[..., :3].copy(), z[..., 3]; yy, xx = np.mgrid[:1024, :1024]
    w = lambda p: (xx >= p[0]) & (xx < p[2]) & (yy >= p[1]) & (yy < p[3]); skora = (rgb[..., 0] > rgb[..., 2] + 18) & (rgb[..., 0] > 90)
    koszula = alfa > 128 if kto == "Chlopiec" else (alfa > 128) & w((330, 0, 694, 1024)) | w((0, 264, 344, 530)) & ~skora & (yy > 292 - 28 * (xx < 230)) | w((680, 264, 1024, 530)) & ~skora & (yy > 292 - 28 * (xx > 794)) | w((330, 20, 694, 900)) & (rgb.sum(2) > 12)
    nogi = w(u["nogawki"][0]) | w(u["nogawki"][1]); buty = w(u["buty"]) & ~koszula & ~nogi & ~skora & (rgb.sum(2) > 12)
    # Nadruk na koszulce znika: zamiast niego sąsiednia jasność materiału
    gladkie = np.array(Image.fromarray(rgb.mean(2).astype(np.uint8)).filter(ImageFilter.MedianFilter(41))).astype(float)
    nadruk = w((450, 540, 580, 710)) if kto == "Chlopiec" else w((590, 715, 630, 756)); rgb[nadruk] = gladkie[nadruk][:, None]; koszula |= nadruk
    zabarw(rgb, koszula, koszula_k); zabarw(rgb, nogi, spodnie_k); zabarw(rgb, buty, (26, 26, 29))
    for p in (u["plecy"], u["przod"]): m = w((p[0] + 16, p[1], p[2] - 16, p[3])) & koszula; zabarw(rgb, m, kamizelka_k)
    ob = Image.fromarray(rgb.astype(np.uint8)); r = ImageDraw.Draw(ob)
    def pas(x0, y0, x1, y1):
        """Odblask: srebro w żółtych brzegach."""
        r.rectangle((x0, y0, x1, y1), fill=ZOLTY); d = 4; r.rectangle((x0 + (0 if x1 - x0 > y1 - y0 else d), y0 + (d if x1 - x0 > y1 - y0 else 0), x1 - (0 if x1 - x0 > y1 - y0 else d), y1 - (d if x1 - x0 > y1 - y0 else 0)), fill=SREBRO)
    a, b = u["plecy"], u["przod"]; sr = (a[0] + a[2]) / 2
    pas(330, a[1] + 62, 694, a[1] + 84); pas(330, b[3] - 86, 694, b[3] - 64)
    for os, p, k, gdzie in u["rekawy"]:
        if os == "h": pas(p, gdzie, k, gdzie + 20)
        else: pas(gdzie, p, gdzie + 20, k)
    for x0, x1, y in u["nogi_pas"]: pas(x0, y, x1, y + 20)
    for p in u["pasek"]: r.rectangle(p, fill=(12, 12, 14)); r.rectangle((p[0], p[1] + 4, p[2], p[1] + 6), fill=(46, 46, 50))
    napis(ob, tekst, (sr, a[1] + 158), 54 if policja else 46, (240, 242, 244), True); napis(ob, tekst, (sr + 62, b[1] + 96), 24 if policja else 18, (240, 242, 244))
    # Odznaka, suwak i kieszenie kamizelki
    x, y = sr - 62, b[1] + 92
    if not policja:                                     # znak ratownictwa: biały krzyż na niebieskim kole
        r.ellipse((x - 20, y - 20, x + 20, y + 20), fill=(24, 84, 176)); r.rectangle((x - 5, y - 14, x + 5, y + 14), fill=(240, 242, 244)); r.rectangle((x - 14, y - 5, x + 14, y + 5), fill=(240, 242, 244))
    else: r.polygon([(x - 17, y - 20), (x + 17, y - 20), (x + 15, y + 8), (x, y + 22), (x - 15, y + 8)], fill=(216, 182, 74)); r.ellipse((x - 9, y - 12, x + 9, y + 6), fill=(232, 236, 240)); r.ellipse((x - 4, y - 7, x + 4, y + 1), fill=(170, 30, 36))
    r.line((sr, b[1] + 30, sr, b[3]), fill=(60, 64, 76), width=4)
    for zn in (-1, 1): q = sr + zn * 62; r.rectangle((q - 42, b[1] + 132, q + 42, b[1] + 196), outline=(44, 50, 70), width=4); r.line((q - 42, b[1] + 150, q + 42, b[1] + 150), fill=(44, 50, 70), width=4)
    wyj = np.array(ob); poza = z[..., :3].sum(2) < 1; wyj[poza] = 0
    Image.fromarray(np.dstack([wyj, np.zeros((1024, 1024), np.uint8)]), "RGBA").save(TU / f"{kto}_{wzor}.png")


for k in UKLAD:
    for w in WZORY: mundur(k, w)
print("MUNDUR gotowe")
