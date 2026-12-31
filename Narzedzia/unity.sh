#!/bin/bash
# Uruchamia metodę edytora Unity bez okna i pokazuje tylko istotne linie: unity.sh Klasa.Metoda [log] [dodatkowe opcje]
cd "$(dirname "$0")/.." || exit 1
UNITY="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"; LOG="Logi/${2:-unity}.log"; mkdir -p Logi
"$UNITY" -batchmode -quit -projectPath "$(pwd -W)" -executeMethod "$1" -logFile "$LOG" "${@:3}"; kod=$?
grep -E "error CS|No valid|Shader error|error X|BUDOWA\] (wynik|brak|info)|Exception|Build Finished" "$LOG" | sort -u | cut -c1-280 | head -40
echo "kod=$kod"
