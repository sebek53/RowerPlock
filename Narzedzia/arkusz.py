# Skleja zrzuty z testów w jeden obraz do szybkiego przeglądu: arkusz.py wynik.jpg kolumny plik...
import sys
from PIL import Image
im = [Image.open(p).convert('RGB') for p in sys.argv[3:]]; k = int(sys.argv[2]); w, h = im[0].size
o = Image.new('RGB', (w * k, h * -(-len(im) // k)))
for i, x in enumerate(im): o.paste(x.resize((w, h)), (i % k * w, i // k * h))
s = 1900 / o.width; o.resize((1900, int(o.height * s)), Image.LANCZOS).save(sys.argv[1], quality=88)
