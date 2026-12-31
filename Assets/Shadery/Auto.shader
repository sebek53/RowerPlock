// Lakier, szyby i plastiki w jednym materiale. Alfa wierzchołka: 1 lakier w kolorze auta, 0.5 błyszcząca, 0 matowa
Shader "Rower/Auto"
{
    Properties { _Kolor ("Lakier", Color) = (1,1,1,1) }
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
        UNITY_INSTANCING_BUFFER_START(Dane)
            UNITY_DEFINE_INSTANCED_PROP(fixed4, _Kolor)
        UNITY_INSTANCING_BUFFER_END(Dane)
        struct Input { float3 worldPos; fixed4 kol; };
        void vert(inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.kol = fixed4(GammaToLinearSpace(v.color.rgb), v.color.a); }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            half lakier = saturate(i.kol.a * 2 - 1), polysk = saturate(i.kol.a * 2);
            o.Albedo = i.kol.rgb * lerp(fixed3(1, 1, 1), UNITY_ACCESS_INSTANCED_PROP(Dane, _Kolor).rgb, lakier);
            o.Smoothness = lerp(.15, lerp(.9, .8, lakier), polysk); o.Metallic = .12 * polysk; o.Alpha = 1;
        }
        ENDCG
    }
    // Wersja dla słabszych kart: światło rozproszone i udawane odbicie nieba
    SubShader
    {
        LOD 100
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert vertex:vert noforwardadd nolightmap nodynlightmap nolppv noshadowmask novertexlights nodirlightmap nometa exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        #pragma instancing_options forcemaxcount:40 nolightprobe nolodfade nolightmap
        #pragma target 3.0
        UNITY_INSTANCING_BUFFER_START(Dane)
            UNITY_DEFINE_INSTANCED_PROP(fixed4, _Kolor)
        UNITY_INSTANCING_BUFFER_END(Dane)
        struct Input { float3 worldPos; float3 nor; fixed4 kol; };
        void vert(inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.nor = UnityObjectToWorldNormal(v.normal); o.kol = fixed4(GammaToLinearSpace(v.color.rgb), v.color.a); }
        void surf(Input i, inout SurfaceOutput o)
        {
            half lakier = saturate(i.kol.a * 2 - 1), g = saturate(i.kol.a * 2) * .7;
            fixed3 k = i.kol.rgb * lerp(fixed3(1, 1, 1), UNITY_ACCESS_INSTANCED_PROP(Dane, _Kolor).rgb, lakier);
            float3 v = normalize(_WorldSpaceCameraPos - i.worldPos), n = normalize(i.nor), w = reflect(-v, n); half p = 1 - saturate(dot(n, v));
            half od = g * (.12 + .75 * p * p * p); half4 kostka = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, w, 1.5); half3 nie = DecodeHDR(kostka, unity_SpecCube0_HDR);
            o.Albedo = k * (1 - od); o.Alpha = 1;
            o.Emission = nie * od + _LightColor0.rgb * g * pow(saturate(dot(w, _WorldSpaceLightPos0.xyz)), 60) * .8;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
