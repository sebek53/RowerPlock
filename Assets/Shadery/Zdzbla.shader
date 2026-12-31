// Kępki trawy rysowane wokół gracza; na brzegu zasięgu chowają się w ziemi
Shader "Rower/Zdzbla"
{
    Properties { _Dol ("Kolor przy ziemi", Color) = (0.115,0.18,0.045,1) _Gora ("Kolor końcówek", Color) = (0.36,0.52,0.15,1) _Zasieg ("Zasięg", Float) = 26 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Lambert vertex:vert noforwardadd nolightmap nodynlightmap nolppv noshadowmask novertexlights nodirlightmap nometa exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        // Stały rozmiar grupy: inaczej przeglądarka kompiluje osobny shader dla każdej liczby kopii i gra się przycina
        #pragma instancing_options forcemaxcount:250
        #pragma target 3.0
        fixed4 _Dol, _Gora; float _Zasieg; float4 _SrodekTrawy;
        struct Input { float h; float odc; float kwiat; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 s = mul(unity_ObjectToWorld, float4(0,0,0,1)).xyz; o.h = v.color.r; o.kwiat = v.color.g;
            float zn = saturate((_Zasieg - distance(s.xz, _SrodekTrawy.xz)) / 6); v.vertex.y *= zn;
            float f = _Time.y * 2.1 + s.x * 0.6 + s.z * 0.45; v.vertex.xz += float2(sin(f), cos(f * 0.8)) * 0.035 * o.h * o.h;
            v.normal = mul((float3x3)unity_WorldToObject, float3(0,1,0)); o.odc = frac(sin(dot(s.xz, float2(12.9898, 78.233))) * 43758.5);
        }
        void surf(Input i, inout SurfaceOutput o) { 
            // Jedne kępki żółtawe, inne ciemnozielone; płatki białe albo żółte
            float3 t = lerp(_Dol.rgb, _Gora.rgb, i.h) * lerp(float3(.72, .86, .80), float3(1.28, 1.10, .85), i.odc);
            o.Albedo = i.kwiat > .75 ? float3(.95, .72, .06) : i.kwiat > .25 ? float3(.92, .92, .88) : t; o.Alpha = 1;
        }
        ENDCG
    }
}
