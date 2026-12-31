#!/bin/bash
# Uruchamia testy gry po kolei: test.sh nazwa[:pojazd] ... Zrzuty i logi trafiają do Logi/. Dodatkowe opcje gry: OPCJE="-nick A", limit czasu: LIMIT=180
cd "$(dirname "$0")/.." || exit 1
for t in "$@"; do
  n=${t%%:*}; p=${t#*:}; [ "$p" = "$t" ] && p=0; k="$n$p$SUFIKS"; mkdir -p "Logi/$k"
  timeout ${LIMIT:-90} ./Gra/RowerPlock.exe -screen-width ${W:-1280} -screen-height ${H:-720} -screen-fullscreen 0 -test "$n" -pojazd "$p" $OPCJE -zrzuty "$(pwd -W)/Logi/$k" -logFile "$(pwd -W)/Logi/$k.log" >/dev/null 2>&1
  grep -E "KONIEC|UPADEK|META|SIEC|Exception" "Logi/$k.log" | sort -u | cut -c1-230 | head -8
done
