// Kępki trawy rysowane wokół gracza; na brzegu zasięgu chowają się w ziemi
Shader "Rower/Zdzbla"
{
    Properties { _Dol ("Kolor przy ziemi", Color) = (0.112,0.152,0.05,1) _Gora ("Kolor końcówek", Color) = (0.35,0.44,0.17,1) _Zasieg ("Zasięg", Float) = 26 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Lambert vertex:vert noforwardadd nolightmap nodynlightmap nolppv noshadowmask novertexlights nodirlightmap nometa exclude_path:deferred exclude_path:prepass
        #pragma target 3.0
        fixed4 _Dol, _Gora; float _Zasieg, _Podmuch; float4 _SrodekTrawy, _Depcze;
        // Kępki jednego kafla (Trawnik.cs): położenie i wysokość; numer kępki jest w UV
        float4 _Kepki[196];
        struct Input { float h; float odc; float kwiat; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float4 k = _Kepki[(int)(v.texcoord.x + 0.5)]; float3 s = k.xyz; o.h = v.color.r; o.kwiat = v.color.g;
            float los = frac(sin(dot(s.xz, float2(39.346, 11.135))) * 24634.63), kat = los * 6.283, skala = k.w > 0 ? 0.85 + 0.5 * frac(los * 7.13) : 0, co = cos(kat) * skala, si = sin(kat) * skala;
            float zn = saturate((_Zasieg - distance(s.xz, _SrodekTrawy.xz)) / 6);
            v.vertex.xyz = s + float3(v.vertex.x * co + v.vertex.z * si, v.vertex.y * k.w * zn, v.vertex.z * co - v.vertex.x * si);
            float f = _Time.y * 2.1 + s.x * 0.6 + s.z * 0.45; float h2 = o.h * o.h;
            // Podmuch idzie przez trawnik falami: źdźbła kładą się i wracają
            float fala = sin(dot(s.xz, float2(.21, .13)) - _Time.y * 2.3 + sin(s.z * .17) * 1.3) * .5 + .5; fala *= fala;
            v.vertex.xz += (float2(sin(f), cos(f * 0.8)) * (0.03 + .03 * _Podmuch) + float2(.84, .54) * (.02 + .17 * _Podmuch * fala)) * h2; v.vertex.y -= .05 * _Podmuch * fala * h2;
            // Trawa ugina się pod stopami i kołami gracza
            float2 od = s.xz - _Depcze.xz; float bl = saturate(1 - dot(od, od) / .42) * saturate(1.2 - abs(s.y - _Depcze.y)); v.vertex.xz += normalize(od + .001) * (.16 * bl * h2); v.vertex.y -= (v.vertex.y - s.y) * .6 * bl;
            v.normal = float3(0,1,0); o.odc = frac(sin(dot(s.xz, float2(12.9898, 78.233))) * 43758.5);
        }
        void surf(Input i, inout SurfaceOutput o) { 
            // Jedne kępki żółtawe, inne ciemnozielone; płatki białe albo żółte
            float3 t = lerp(_Dol.rgb, _Gora.rgb, i.h) * lerp(float3(.72, .86, .80), float3(1.28, 1.10, .85), i.odc);
            o.Albedo = i.kwiat > .75 ? float3(.95, .72, .06) : i.kwiat > .25 ? float3(.92, .92, .88) : t; o.Alpha = 1;
        }
        ENDCG
    }
}
