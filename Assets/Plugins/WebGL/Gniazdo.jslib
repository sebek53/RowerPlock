// WebSocket dla wersji przeglądarkowej: C# odpytuje kolejkę odebranych ramek
mergeInto(LibraryManager.library, {
  // Rozdzielczość obrazu względem ekranu; mniejsza odciąża słabe karty graficzne
  UstawPiksele: function (ile) { Module.devicePixelRatio = Math.min(window.devicePixelRatio || 1, ile); },
  $Gniazda: { lista: [] },
  GniazdoOtworz__deps: ['$Gniazda'],
  GniazdoOtworz: function (adres) {
    var g = { kolejka: [], ws: null };
    try {
      g.ws = new WebSocket(UTF8ToString(adres), 'mqtt');
      g.ws.binaryType = 'arraybuffer';
      g.ws.onmessage = function (e) { if (g.kolejka.length < 2000) g.kolejka.push(new Uint8Array(e.data)); };
    } catch (e) { g.ws = null; }
    return Gniazda.lista.push(g) - 1;
  },
  GniazdoStan__deps: ['$Gniazda'],
  GniazdoStan: function (i) { var g = Gniazda.lista[i]; return g && g.ws ? g.ws.readyState : 3; },
  GniazdoWyslij__deps: ['$Gniazda'],
  GniazdoWyslij: function (i, dane, ile) { var g = Gniazda.lista[i]; if (g && g.ws && g.ws.readyState === 1) g.ws.send(HEAPU8.slice(dane, dane + ile)); },
  GniazdoOdbierz__deps: ['$Gniazda'],
  GniazdoOdbierz: function (i, bufor, max) {
    var g = Gniazda.lista[i]; if (!g || !g.kolejka.length) return 0;
    var d = g.kolejka.shift(); if (d.length > max) return -1;
    HEAPU8.set(d, bufor); return d.length;
  },
  GniazdoZamknij__deps: ['$Gniazda'],
  GniazdoZamknij: function (i) { var g = Gniazda.lista[i]; if (g && g.ws) { g.ws.onmessage = null; g.ws.close(); g.kolejka = []; } }
});
