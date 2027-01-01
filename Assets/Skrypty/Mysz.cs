using UnityEngine;

/// <summary>
/// Sterowanie myszą: ruch obraca widok, lewy przycisk jedzie tam, gdzie gracz patrzy, prawy hamuje.
/// W czasie jazdy kursor jest schowany. Menu, plan, plecak i czat go oddają.
/// </summary>
public class Mysz
{
    const float Czulosc = 1.25f, NajwiekszySkok = 20;
    float ruszona = -99, zlapanaOd; bool chciala, czekaNaPuszczenie;

    public bool Wlaczona { get; private set; } = PlayerPrefs.GetInt("mysz", 1) == 1;
    /// <summary>Obrót widoku w tej klatce, w stopniach.</summary>
    public Vector2 Ruch { get; private set; }
    /// <summary>Do testów: ruch i przyciski zamiast prawdziwej myszy.</summary>
    public (Vector2 ruch, bool lewy, bool prawy)? Udawana;

#if UNITY_WEBGL && !UNITY_EDITOR
    // Bez tego gra nie wie, że przeglądarka oddała kursor po Esc
    public Mysz() => WebGLInput.stickyCursorLock = false;
#endif

    static bool Zlapana => Cursor.lockState == CursorLockMode.Locked;
    /// <summary>Czy gracz ruszał myszą w ostatnich sekundach. Jeśli nie, kamera sama podąża za ruchem.</summary>
    public bool Ruszana(float sekundy) => Time.unscaledTime - ruszona < sekundy;

    public void Przelacz() { Wlaczona = !Wlaczona; PlayerPrefs.SetInt("mysz", Wlaczona ? 1 : 0); PlayerPrefs.Save(); ruszona = -99; }

    /// <summary>Wołane raz na klatkę. Zwraca true, gdy przeglądarka zabrała mysz klawiszem Esc, czyli gracz chce do menu.</summary>
    public bool Krok(bool gra)
    {
        Ruch = Vector2.zero;
        if (Udawana is (Vector2 r, _, _)) { Ruch = r; if (r != Vector2.zero) ruszona = Time.unscaledTime; return false; }
        if (Test.Uruchomiony) return false;
        bool chce = gra && Wlaczona, klik = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1), uciekla = chce && chciala && !Zlapana && zlapanaOd > 0 && Time.unscaledTime - zlapanaOd > .7f;
        if (!chce) { if (chciala) Cursor.lockState = CursorLockMode.None; zlapanaOd = 0; }
        else if (!Zlapana) { zlapanaOd = 0; if (!chciala || klik) { Cursor.lockState = CursorLockMode.Locked; czekaNaPuszczenie = true; } }
        else if (zlapanaOd == 0) zlapanaOd = Time.unscaledTime;
        chciala = chce; if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1)) czekaNaPuszczenie = false; if (!chce || !Zlapana) return uciekla;
        // Przy chwytaniu kursora przeglądarka podaje drogę od kliknięcia do środka ekranu, co obracało widok
        if (Time.unscaledTime - zlapanaOd < .25f) return false;
        Ruch = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * Czulosc; if (Ruch.magnitude > NajwiekszySkok) Ruch = Vector2.zero;      // ręka tak nie potrafi, to błąd przeglądarki
        if (Ruch.sqrMagnitude > .002f) ruszona = Time.unscaledTime; return false;
    }

    /// <summary>Przycisk w grze. Kliknięcie, które dopiero chwyta kursor, się nie liczy.</summary>
    public bool Przycisk(int i) => Udawana is (_, bool lewy, bool prawy) ? i == 0 ? lewy : prawy : !czekaNaPuszczenie && Input.GetMouseButton(i);
    public bool Klikniety(int i) => Udawana == null && !czekaNaPuszczenie && Input.GetMouseButtonDown(i);
    /// <summary>Jazda myszą działa tylko przy włączonym sterowaniu myszą.</summary>
    public bool Jazda(int i) => (Wlaczona || Udawana != null) && Przycisk(i);
}
