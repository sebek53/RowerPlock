// Budynki, drogi i mała architektura jednym materiałem. Osobny materiał na każdą nawierzchnię oznaczał setki poleceń
// rysowania w klatce i to one, a nie karta graficzna, spowalniały grę w przeglądarce. Wygląd jak w Rower/Kolor.
Shader "Rower/Osiedle"
{
    Properties
    {
        [NoScaleOffset] _Faktury ("Faktury", 2DArray) = "" {}
        [NoScaleOffset] _Wypuklosci ("Wypukłości", 2DArray) = "" {}
    }
    SubShader
    {
        LOD 300
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert nolightmap nodynlightmap
        #pragma target 3.5
        #include "Osiedle.cginc"
        UNITY_DECLARE_TEX2DARRAY(_Wypuklosci);
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            // Styczna wzdłuż osi świata, po której biegnie tekstura, żeby działała mapa wypukłości
            float3 n = UnityObjectToWorldNormal(v.normal), a = abs(n); bool poziom = a.y > a.x && a.y > a.z, zx = !poziom && a.x > a.z;
            float3 t = zx ? float3(0,0,1) : float3(1,0,0), b = poziom ? float3(0,0,1) : float3(0,1,0);
            v.tangent = float4(mul((float3x3)unity_WorldToObject, t), dot(cross(n, t), b) < 0 ? -1 : 1);
            o.nor = n; o.kol = v.color; o.kol.rgb = GammaToLinearSpace(v.color.rgb);
        }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            int nr = NrMaterialu(i); float3 a = abs(i.nor); float2 uv = Uv(i, a); float4 w = _Wlasnosci[nr];
            half4 m = UNITY_SAMPLE_TEX2DARRAY(_Wypuklosci, float3(uv * w.x, nr)); half3 n; n.xy = m.ag * 2 - 1; n.z = sqrt(1 - saturate(dot(n.xy, n.xy))); n.xy *= w.w; o.Normal = normalize(n);
            o.Albedo = Albedo(i, nr, a, uv); o.Smoothness = w.y; o.Metallic = w.z; o.Alpha = 1;
        }
        ENDCG
    }
    // Wersja dla słabszych kart: samo światło rozproszone
    SubShader
    {
        LOD 100
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert vertex:vert noforwardadd nolightmap nodynlightmap nolppv noshadowmask novertexlights nodirlightmap nometa exclude_path:deferred exclude_path:prepass
        #pragma target 3.5
        #include "Osiedle.cginc"
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.nor = UnityObjectToWorldNormal(v.normal); o.kol = v.color; o.kol.rgb = GammaToLinearSpace(v.color.rgb);
        }
        void surf(Input i, inout SurfaceOutput o)
        {
            int nr = NrMaterialu(i); float3 a = abs(i.nor); half gladko = _Wlasnosci[nr].y;
            o.Albedo = Albedo(i, nr, a, Uv(i, a)); o.Alpha = 1; if (gladko < .3) return;      // ściany i chodniki nie płacą za odbicia
            // Szyby i lakier odbijają niebo i słońce, bez kosztu pełnego oświetlenia
            float3 v = normalize(_WorldSpaceCameraPos - i.worldPos), n = normalize(i.nor); half g = gladko * gladko, p = 1 - saturate(dot(n, v));
            half od = g * (.12 + .75 * p * p * p); half3 w = reflect(-v, n); half4 kostka = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, w, 1.5); half3 nie = DecodeHDR(kostka, unity_SpecCube0_HDR);
            o.Albedo *= 1 - od; o.Emission = nie * od + _LightColor0.rgb * g * pow(saturate(dot(w, _WorldSpaceLightPos0.xyz)), 60) * .8;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
