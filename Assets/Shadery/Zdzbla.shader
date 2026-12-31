// Kępki trawy rysowane wokół gracza; na brzegu zasięgu chowają się w ziemi
Shader "Rower/Zdzbla"
{
    Properties { _Dol ("Kolor przy ziemi", Color) = (0.10,0.17,0.04,1) _Gora ("Kolor końcówek", Color) = (0.34,0.50,0.14,1) _Zasieg ("Zasięg", Float) = 26 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Lambert vertex:vert
        #pragma multi_compile_instancing
        #pragma target 3.0
        fixed4 _Dol, _Gora; float _Zasieg; float4 _SrodekTrawy;
        struct Input { float h; float odc; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 s = mul(unity_ObjectToWorld, float4(0,0,0,1)).xyz; o.h = v.color.r;
            float zn = saturate((_Zasieg - distance(s.xz, _SrodekTrawy.xz)) / 6); v.vertex.y *= zn;
            float f = _Time.y * 2.1 + s.x * 0.6 + s.z * 0.45; v.vertex.xz += float2(sin(f), cos(f * 0.8)) * 0.035 * o.h * o.h;
            v.normal = mul((float3x3)unity_WorldToObject, float3(0,1,0)); o.odc = frac(sin(dot(s.xz, float2(12.9898, 78.233))) * 43758.5);
        }
        void surf(Input i, inout SurfaceOutput o) { o.Albedo = lerp(_Dol.rgb, _Gora.rgb, i.h) * (0.75 + 0.5 * i.odc); o.Alpha = 1; }
        ENDCG
    }
}
