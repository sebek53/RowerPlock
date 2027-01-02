using UnityEngine;

/// <summary>Przekazuje shaderowi osiedla własności wszystkich nawierzchni. Unity nie zapisuje tablic w materiale, więc trzeba je ustawić po starcie.</summary>
public class MaterialOsiedla : MonoBehaviour
{
    public Material material; public Vector4[] wlasnosci, barwy;

    void Awake() => Ustaw();
    public void Ustaw() { material.SetVectorArray("_Wlasnosci", wlasnosci); material.SetVectorArray("_Barwy", barwy); }
}
