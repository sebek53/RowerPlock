#!/bin/bash
# Uruchamia jeden lub kilka testów gry po kolei: test.sh nazwa[:pojazd] ... Zrzuty i logi trafiają do Logi/
cd "$(dirname "$0")/.." || exit 1
for t in "$@"; do
  n=${t%%:*}; p=${t#*:}; [ "$p" = "$t" ] && p=0; k="$n$p"; mkdir -p "Logi/$k"
  timeout 90 ./Gra/RowerPlock.exe -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -test "$n" -pojazd "$p" -zrzuty "$(pwd -W)/Logi/$k" -logFile "$(pwd -W)/Logi/$k.log"
  grep -v UnityMemory "Logi/$k.log" | grep -E "KONIEC|UPADEK|META|Exception|\bError|error:" | sort -u | cut -c1-230 | head -${LINIE:-8}
done
