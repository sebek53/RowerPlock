// Wspólna część shadera osiedla: numer materiału siedzi w alfie wierzchołka, a faktury w tablicy tekstur
UNITY_DECLARE_TEX2DARRAY(_Faktury);
#define ILE_MATERIALOW 16
float4 _Wlasnosci[ILE_MATERIALOW];      // powtórzeń na metr, gładkość, metal, siła wypukłości
float4 _Barwy[ILE_MATERIALOW];          // barwa liniowo, zacieki
struct Input { float3 worldPos; float3 nor; fixed4 kol; };

int NrMaterialu(Input i) { return (int)(i.kol.a * 255 / 16 + .5); }

float2 Uv(Input i, float3 a) { return a.y > a.x && a.y > a.z ? i.worldPos.xz : a.x > a.z ? i.worldPos.zy : i.worldPos.xy; }

fixed3 Albedo(Input i, int nr, float3 a, float2 uv)
{
    fixed3 t = UNITY_SAMPLE_TEX2DARRAY(_Faktury, float3(uv * _Wlasnosci[nr].x, nr)).rgb; float zacieki = _Barwy[nr].w;
    UNITY_BRANCH if (zacieki > 0 && a.y < .5)
    {
        // Deszcz zostawia pionowe smugi, a tynk ma większe plamy. Rozmycie z odległości, bo w gałęzi shader nie policzy go sam
        float d = distance(_WorldSpaceCameraPos, i.worldPos);
        fixed s1 = UNITY_SAMPLE_TEX2DARRAY_LOD(_Faktury, float3(uv.x * .31, uv.y * .012, nr), max(0, log2(d * .24 + .01))).r, s2 = UNITY_SAMPLE_TEX2DARRAY_LOD(_Faktury, float3(uv * .043 + .31, nr), max(0, log2(d * .033 + .01))).r;
        t *= lerp(1, saturate(.62 + (s1 * .9 + s2 * .55) * .52), zacieki);
    }
    return t * i.kol.rgb * _Barwy[nr].rgb;
}
