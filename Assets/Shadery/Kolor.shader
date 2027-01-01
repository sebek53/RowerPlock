// Kolor z wierzchołków razy tekstura; UV liczone z położenia w świecie, więc wzór ma stałą skalę w metrach
Shader "Rower/Kolor"
{
    Properties
    {
        _MainTex ("Tekstura", 2D) = "white" {}
        _Color ("Kolor", Color) = (1,1,1,1)
        [NoScaleOffset] _Normalna ("Wypukłości", 2D) = "bump" {}
        _Sila ("Siła wypukłości", Float) = 1
        _Skala ("Powtórzeń na metr", Float) = 0.5
        _Glossiness ("Gładkość", Range(0,1)) = 0.2
        _Metallic ("Metal", Range(0,1)) = 0
        _Emisja ("Emisja", Float) = 0
        _Plamy ("Plamy trawy", Range(0,1)) = 0
        _Zacieki ("Zacieki na ścianach", Range(0,1)) = 0
    }
    SubShader
    {
        LOD 300
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma multi_compile_instancing
        // Stały rozmiar grupy: inaczej przeglądarka kompiluje osobny shader dla każdej liczby kopii i gra się przycina
        #pragma instancing_options forcemaxcount:40 nolightprobe nolodfade nolightmap
        #pragma target 3.0
        sampler2D _MainTex, _Normalna; half _Sila; half _Glossiness, _Metallic, _Emisja, _Plamy, _Zacieki; float _Skala; fixed4 _Color;
        struct Input { float3 worldPos; float3 nor; fixed4 kol; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            // Styczna wzdłuż osi świata, po której biegnie tekstura (patrz uv w surf), żeby działała mapa wypukłości
            float3 n = UnityObjectToWorldNormal(v.normal), a = abs(n); bool poziom = a.y > a.x && a.y > a.z, zx = !poziom && a.x > a.z;
            float3 t = zx ? float3(0,0,1) : float3(1,0,0), b = poziom ? float3(0,0,1) : float3(0,1,0);
            v.tangent = float4(mul((float3x3)unity_WorldToObject, t), dot(cross(n, t), b) < 0 ? -1 : 1);
            o.nor = n; o.kol = v.color; o.kol.rgb = GammaToLinearSpace(v.color.rgb);
        }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float3 a = abs(i.nor);
            float2 uv = a.y > a.x && a.y > a.z ? i.worldPos.xz : a.x > a.z ? i.worldPos.zy : i.worldPos.xy;
            fixed3 t = tex2D(_MainTex, uv * _Skala).rgb;
            if (_Plamy > 0)
            {
                // Dwie skale tej samej tekstury ukrywają powtarzanie się trawnika
                fixed3 d = tex2D(_MainTex, uv.yx * _Skala * 0.13).rgb;
                t = lerp(t, t * d * 1.8, _Plamy);
                fixed e = saturate(tex2D(_MainTex, uv * _Skala * 0.021 + 0.37).r * 2.4 - 0.8);
                t *= lerp(fixed3(1.20, 1.00, 0.85), fixed3(0.85, 1.00, 0.95), e);
            }
            if (_Zacieki > 0 && a.y < .5)
            {
                // Deszcz zostawia pionowe smugi, a tynk ma większe plamy
                fixed s1 = tex2D(_MainTex, float2(uv.x * .31, uv.y * .012)).r, s2 = tex2D(_MainTex, uv * .043 + .31).r;
                t *= lerp(1, saturate(.62 + (s1 * .9 + s2 * .55) * .52), _Zacieki);
            }
            half3 w = UnpackNormal(tex2D(_Normalna, uv * _Skala)); w.xy *= _Sila; o.Normal = normalize(w);
            o.Albedo = t * i.kol.rgb * _Color.rgb; o.Smoothness = _Glossiness; o.Metallic = _Metallic; o.Emission = i.kol.rgb * _Emisja * .62; o.Alpha = 1;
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
        #pragma multi_compile_instancing
        // Stały rozmiar grupy: inaczej przeglądarka kompiluje osobny shader dla każdej liczby kopii i gra się przycina
        #pragma instancing_options forcemaxcount:40 nolightprobe nolodfade nolightmap
        #pragma target 3.0
        sampler2D _MainTex; half _Glossiness, _Metallic, _Emisja, _Plamy, _Zacieki; float _Skala; fixed4 _Color;
        struct Input { float3 worldPos; float3 nor; fixed4 kol; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.nor = UnityObjectToWorldNormal(v.normal); o.kol = v.color; o.kol.rgb = GammaToLinearSpace(v.color.rgb);
        }
        void surf(Input i, inout SurfaceOutput o)
        {
            float3 a = abs(i.nor);
            float2 uv = a.y > a.x && a.y > a.z ? i.worldPos.xz : a.x > a.z ? i.worldPos.zy : i.worldPos.xy;
            fixed3 t = tex2D(_MainTex, uv * _Skala).rgb;
            if (_Plamy > 0)
            {
                // Dwie skale tej samej tekstury ukrywają powtarzanie się trawnika
                fixed3 d = tex2D(_MainTex, uv.yx * _Skala * 0.13).rgb;
                t = lerp(t, t * d * 1.8, _Plamy);
                fixed e = saturate(tex2D(_MainTex, uv * _Skala * 0.021 + 0.37).r * 2.4 - 0.8);
                t *= lerp(fixed3(1.20, 1.00, 0.85), fixed3(0.85, 1.00, 0.95), e);
            }
            if (_Zacieki > 0 && a.y < .5)
            {
                // Deszcz zostawia pionowe smugi, a tynk ma większe plamy
                fixed s1 = tex2D(_MainTex, float2(uv.x * .31, uv.y * .012)).r, s2 = tex2D(_MainTex, uv * .043 + .31).r;
                t *= lerp(1, saturate(.62 + (s1 * .9 + s2 * .55) * .52), _Zacieki);
            }
            o.Albedo = t * i.kol.rgb * _Color.rgb; o.Alpha = 1;
            // Szyby i lakier odbijają niebo i słońce, bez kosztu pełnego oświetlenia
            o.Emission = i.kol.rgb * _Emisja * .62; if (_Glossiness < .3) return;      // ściany i chodniki nie płacą za odbicia
            float3 v = normalize(_WorldSpaceCameraPos - i.worldPos), n = normalize(i.nor); half g = _Glossiness * _Glossiness, p = 1 - saturate(dot(n, v));
            half od = g * (.12 + .75 * p * p * p); half3 w = reflect(-v, n); half4 kostka = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, w, 1.5); half3 nie = DecodeHDR(kostka, unity_SpecCube0_HDR);
            o.Albedo *= 1 - od; o.Emission += nie * od + _LightColor0.rgb * g * pow(saturate(dot(w, _WorldSpaceLightPos0.xyz)), 60) * .8;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
