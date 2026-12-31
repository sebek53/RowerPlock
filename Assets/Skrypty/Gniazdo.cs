using System;
using System.Collections.Generic;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
#endif

/// <summary>WebSocket dla obu wersji gry: w przeglądarce przez JavaScript, w Windows przez .NET.</summary>
public class Gniazdo : IDisposable
{
    public enum Faza { Laczy, Otwarte, Zamkniete }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int GniazdoOtworz(string adres);
    [DllImport("__Internal")] static extern int GniazdoStan(int i);
    [DllImport("__Internal")] static extern void GniazdoWyslij(int i, byte[] d, int ile);
    [DllImport("__Internal")] static extern int GniazdoOdbierz(int i, byte[] d, int max);
    [DllImport("__Internal")] static extern void GniazdoZamknij(int i);
    readonly int nr; static readonly byte[] bufor = new byte[65536];

    public Gniazdo(string adres) => nr = GniazdoOtworz(adres);
    public Faza Stan { get { int s = GniazdoStan(nr); return s == 0 ? Faza.Laczy : s == 1 ? Faza.Otwarte : Faza.Zamkniete; } }
    public void Wyslij(byte[] d) => GniazdoWyslij(nr, d, d.Length);
    public bool Odbierz(List<byte> cel)
    {
        int n = GniazdoOdbierz(nr, bufor, bufor.Length); if (n == 0) return false;
        for (int i = 0; i < n; i++) cel.Add(bufor[i]);
        return true;
    }
    public void Dispose() => GniazdoZamknij(nr);
#else
    readonly ClientWebSocket ws = new ClientWebSocket(); readonly CancellationTokenSource stop = new CancellationTokenSource();
    readonly ConcurrentQueue<byte[]> przyszlo = new ConcurrentQueue<byte[]>(); readonly BlockingCollection<byte[]> wyjdzie = new BlockingCollection<byte[]>(256);
    volatile bool koniec, otwarte;

    public Gniazdo(string adres) { ws.Options.AddSubProtocol("mqtt"); Task.Run(() => Pracuj(new Uri(adres))); }
    public Faza Stan => koniec ? Faza.Zamkniete : otwarte ? Faza.Otwarte : Faza.Laczy;
    public void Wyslij(byte[] d) { if (!koniec) wyjdzie.TryAdd(d); }
    public bool Odbierz(List<byte> cel) { if (!przyszlo.TryDequeue(out var d)) return false; cel.AddRange(d); return true; }

    async Task Pracuj(Uri u)
    {
        try
        {
            await ws.ConnectAsync(u, stop.Token); otwarte = true;
            _ = Task.Run(Wysylaj);
            var b = new byte[16384];
            while (!stop.IsCancellationRequested)
            {
                var r = await ws.ReceiveAsync(new ArraySegment<byte>(b), stop.Token);
                if (r.MessageType == WebSocketMessageType.Close) break;
                var d = new byte[r.Count]; Array.Copy(b, d, r.Count); if (przyszlo.Count < 2000) przyszlo.Enqueue(d);
            }
        }
        catch (Exception) { /* zerwane połączenie: Siec połączy się ponownie */ }
        koniec = true;
    }

    async Task Wysylaj()
    {
        try { foreach (var d in wyjdzie.GetConsumingEnumerable(stop.Token)) await ws.SendAsync(new ArraySegment<byte>(d), WebSocketMessageType.Binary, true, stop.Token); }
        catch (Exception) { koniec = true; }
    }

    public void Dispose() { koniec = true; stop.Cancel(); ws.Abort(); }
#endif
}
