// Skóra i ubranie postaci: tekstura, wypukłości, miękkie światło na skórze. Alfa tekstury to maska koszulki, której kolor można zmienić
Shader "Rower/Postac"
{
    Properties
    {
        _MainTex ("Tekstura (alfa: koszulka)", 2D) = "white" {}
        [NoScaleOffset] _Normalna ("Wypukłości", 2D) = "bump" {}
        _Kolor ("Kolor koszulki (alfa: ile)", Color) = (1,1,1,0)
        _Skora ("Skóra", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Cialo noforwardadd nolightmap nodynlightmap nolppv noshadowmask novertexlights nodirlightmap nometa exclude_path:deferred exclude_path:prepass
        #pragma target 3.0
        sampler2D _MainTex, _Normalna; fixed4 _Kolor; half _Skora;
        struct Input { float2 uv_MainTex; float3 viewDir; float3 worldNormal; INTERNAL_DATA };
        half4 LightingCialo(SurfaceOutput s, half3 l, half3 v, half at)
        {
            half n = dot(s.Normal, l), d = saturate(n);
            // Światło wnika w skórę: granica cienia jest miękka i czerwonawa
            half3 miekko = saturate((n + half3(.38, .16, .10)) / half3(1.38, 1.16, 1.10));
            half3 r = lerp(d.xxx, miekko, _Skora); half b = pow(saturate(dot(s.Normal, normalize(l + v))), lerp(18, 26, _Skora)) * s.Gloss * d;
            return half4((s.Albedo * r + b) * _LightColor0.rgb * at, 1);
        }
        void surf(Input i, inout SurfaceOutput o)
        {
            fixed4 t = tex2D(_MainTex, i.uv_MainTex); half j = dot(t.rgb, half3(.3, .55, .15));
            o.Albedo = lerp(t.rgb, _Kolor.rgb * j * 7, t.a * _Kolor.a * (1 - _Skora));     // twarz nie ma maski, więc koloru koszulki nie dostaje
            o.Normal = UnpackNormal(tex2D(_Normalna, i.uv_MainTex)); o.Gloss = lerp(.03, .10, _Skora); o.Alpha = 1;
            // Światło otoczenia, bo własny model oświetlenia go nie dolicza
            half3 nieba = ShadeSH9(half4(WorldNormalVector(i, o.Normal), 1));
            // Jasna obwódka oddziela postać od tła
            half p = 1 - saturate(dot(normalize(i.viewDir), o.Normal)); o.Emission = o.Albedo * nieba * (1 + p * p * p * .8);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
