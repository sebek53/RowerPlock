#!/bin/bash
# Wysyła stronę (strona/) i grę (WebGL/) na gałąź gh-pages. Gałąź ma zawsze jeden commit, żeby repozytorium nie rosło.
set -e
cd "$(dirname "$0")/.."
test -f WebGL/index.html || { echo "Najpierw zbuduj wersję do przeglądarki."; exit 1; }
ADRES=$(git remote get-url origin); NAZWA=$(git config user.name); MAIL=$(git config user.email); T=$(mktemp -d)
cp -r strona/. "$T/"; mkdir "$T/gra"; cp -r WebGL/. "$T/gra/"; touch "$T/.nojekyll"
# Suma kontrolna w nazwie: bez niej przeglądarka łączy stare pliki z pamięci podręcznej z nowymi i gra nie wstaje
for f in "$T"/gra/Build/*; do
  stara=$(basename "$f"); nowa="$(md5sum < "$f" | cut -c1-10).${stara#WebGL.}"
  grep -qF "Build/$stara" "$T/gra/index.html" || { echo "Brak $stara w index.html."; exit 1; }
  mv "$f" "$T/gra/Build/$nowa"; sed -i "s#Build/$stara#Build/$nowa#g" "$T/gra/index.html"
done
cd "$T"; git init -q -b gh-pages; git config core.autocrlf false; git config user.name "$NAZWA"; git config user.email "$MAIL"
git add -A; git commit -qm "Strona i gra"; git push -qf "$ADRES" gh-pages; cd - >/dev/null; rm -rf "$T"
echo "Wysłano. Strona odświeży się w ciągu paru minut."
