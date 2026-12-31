# RowerPlock

Gra w Unity: jazda rowerem, hulajnogą, hulajnogą elektryczną i deskorolką po Osiedlu Tysiąclecia w Płocku, samemu lub ze znajomymi.

**[Zagraj w przeglądarce](https://sebek53.github.io/RowerPlock/)** albo [pobierz wersję na Windows](https://github.com/sebek53/RowerPlock/releases/latest).

![Osiedle](strona/img/osiedle.jpg)

## Skąd jest mapa

| Element | Źródło |
|---|---|
| budynki, ulice, chodniki, adresy | OpenStreetMap |
| teren | NMT, geoportal.gov.pl |
| trawniki, drzewa, auta na parkingach | odczytane z ortofotomapy 10 cm, geoportal.gov.pl |

Kolory elewacji, część pięter i gatunki drzew są przybliżone. Skatepark i góra są zmyślone.

## Jak zbudować

Potrzebne: Unity 6000.6.10f1 (moduł WebGL), Blender 5.2, Python 3 z `numpy`, `opencv-python`, `pillow`, `networkx`. Duże pliki pośrednie nie są w repozytorium, tworzą je skrypty. Polecenia uruchamiaj w Git Bash z katalogu projektu.

1. Pobierz dane: `cd Narzedzia && python pobierz.py`
2. Przygotuj opis osiedla i tekstury: `python przygotuj.py && python tekstury.py`
3. Wymodeluj osiedle i wróć do katalogu projektu: `blender -b -P osiedle.py -- --bez-podgladu && cd ..`
4. Złóż scenę i wersję na Windows (`Gra/`): `bash Narzedzia/unity.sh Budowa.Wszystko`
5. Zbuduj wersję do przeglądarki (`WebGL/`): `bash Narzedzia/unity.sh Budowa.Przegladarka webgl -buildTarget WebGL`
6. Opublikuj stronę (gałąź `gh-pages`): `bash Narzedzia/publikuj.sh`

Unity w trybie bez okna wymaga zalogowanego i uruchomionego Unity Huba.

## Testy

`bash Narzedzia/test.sh nazwa:pojazd` uruchamia grę, która sama jedzie i zapisuje zrzuty oraz log w `Logi/`. Przykłady: `osiedle:1`, `wieza`, `quarter`, `gora`, `upadek`, `auto`, `bok:3`. Pojazdy: 0 rower, 1 hulajnoga, 2 elektryczna, 3 deskorolka.

Test gry wspólnej to dwie kopie z tym samym pokojem: `OPCJE="-nick A -pokoj proba" SUFIKS=A bash Narzedzia/test.sh siec:1`.

## Co jest w kodzie

| Plik | Rola |
|---|---|
| `Assets/Skrypty/Rower.cs` | fizyka: koła na sprężynach, tarcie opon, skok, triki, upadki |
| `Assets/Skrypty/Jazda.cs` | parametry czterech pojazdów i stan wspólny dla gracza lokalnego i zdalnego |
| `Assets/Skrypty/Jezdziec.cs` | postawa jeźdźca (IK) i bezwładne ciało po upadku |
| `Assets/Skrypty/Gra.cs` | sterowanie, menu, punkty, ekran |
| `Assets/Skrypty/Siec.cs`, `Mqtt.cs`, `Gniazdo.cs`, `Zdalny.cs` | gra wspólna |
| `Assets/Skrypty/Las.cs`, `Trawnik.cs`, `Napisy.cs` | drzewa, trawa, tabliczki |
| `Assets/Skrypty/Jakosc.cs`, `Ekran.cs` | poziomy jakości z automatem, wygładzanie obrazu |
| `Assets/Editor/Budowa.cs`, `Siatki.cs` | składanie sceny i budowanie |

## Gra wspólna

Nie ma własnego serwera. Gracze w tym samym pokoju wymieniają dane przez publiczne brokery MQTT (`broker.emqx.io`, `broker.hivemq.com`). Każdy, kto zna nazwę pokoju, widzi pseudonimy i ruch pojazdów. Nic więcej nie jest wysyłane.

## Licencje danych

Dane mapy © OpenStreetMap contributors, [ODbL](https://www.openstreetmap.org/copyright). Ortofotomapa i NMT: Główny Urząd Geodezji i Kartografii.
