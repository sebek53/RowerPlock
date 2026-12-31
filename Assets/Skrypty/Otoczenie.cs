using UnityEngine;

/// <summary>Wczytuje dane osiedla raz i udostępnia je drzewom, trawie i napisom.</summary>
[DefaultExecutionOrder(-100)]
public class Otoczenie : MonoBehaviour
{
    public TextAsset json, maska; public Rower gracz;
    public static DaneOsiedla Dane { get; private set; }
    public static bool Slaby => Application.platform == RuntimePlatform.WebGLPlayer;

    void Awake()
    {
        Dane = DaneOsiedla.Wczytaj(json, maska);
        QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1);
        if (!Slaby) return;
        // W przeglądarce mniej cieni i krótszy zasięg
        QualitySettings.shadowDistance = 60; QualitySettings.shadowCascades = 2; QualitySettings.shadowResolution = ShadowResolution.High; QualitySettings.antiAliasing = 2;
        Camera.main.farClipPlane = 650;
    }
}
