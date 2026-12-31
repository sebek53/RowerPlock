#!/bin/bash
# Wysyła stronę (strona/) i grę (WebGL/) na gałąź gh-pages. Gałąź ma zawsze jeden commit, żeby repozytorium nie rosło.
set -e
cd "$(dirname "$0")/.."
test -f WebGL/index.html || { echo "Najpierw zbuduj wersję do przeglądarki."; exit 1; }
ADRES=$(git remote get-url origin); NAZWA=$(git config user.name); MAIL=$(git config user.email); T=$(mktemp -d)
cp -r strona/. "$T/"; mkdir "$T/gra"; cp -r WebGL/. "$T/gra/"; touch "$T/.nojekyll"
cd "$T"; git init -q -b gh-pages; git config core.autocrlf false; git config user.name "$NAZWA"; git config user.email "$MAIL"
git add -A; git commit -qm "Strona i gra"; git push -qf "$ADRES" gh-pages; cd - >/dev/null; rm -rf "$T"
echo "Wysłano. Strona odświeży się w ciągu paru minut."
