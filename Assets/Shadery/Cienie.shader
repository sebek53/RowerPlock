// Przyciemnienie zakamarków (AO) z głębi obrazu: 0 liczy w połowie rozdzielczości, 1 wygładza, 2 mnoży obraz. Działa na wysokiej i najwyższej jakości
Shader "Rower/Cienie"
{
    Properties { _MainTex ("Obraz", 2D) = "white" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex; float4 _MainTex_TexelSize; sampler2D_float _CameraDepthTexture; float4 _CameraDepthTexture_TexelSize;
    float Glebia(float2 uv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0))); }
    float3 Miejsce(float2 uv, float z) { return float3((uv * 2 - 1) / float2(unity_CameraProjection._m00, unity_CameraProjection._m11) * z, z); }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            float4 frag(v2f_img i) : SV_Target
            {
                float z = Glebia(i.uv); if (z > 70) return 1;
                float2 px = _CameraDepthTexture_TexelSize.xy; float3 p = Miejsce(i.uv, z);
                // Normalna z sąsiadów o bliższej głębi, żeby krawędzie nie dawały obwódek
                float zl = Glebia(i.uv - float2(px.x, 0)), zp = Glebia(i.uv + float2(px.x, 0)), zd = Glebia(i.uv - float2(0, px.y)), zg = Glebia(i.uv + float2(0, px.y));
                float3 dx = abs(zl - z) < abs(zp - z) ? p - Miejsce(i.uv - float2(px.x, 0), zl) : Miejsce(i.uv + float2(px.x, 0), zp) - p;
                float3 dy = abs(zd - z) < abs(zg - z) ? p - Miejsce(i.uv - float2(0, px.y), zd) : Miejsce(i.uv + float2(0, px.y), zg) - p;
                float3 n = normalize(cross(dy, dx)); if (dot(n, p) > 0) n = -n;
                float szum = frac(52.9829189 * frac(dot(i.pos.xy, float2(.06711056, .00583715)))) * 6.2832, suma = 0;
                float2 zasieg = .75 * float2(unity_CameraProjection._m00, unity_CameraProjection._m11) * .5 / z; zasieg = min(zasieg, .12);
                for (int k = 0; k < 14; k++)
                {
                    float a = szum + k * 2.39996, r = sqrt((k + .5) / 14); float2 uv = i.uv + float2(cos(a), sin(a)) * r * zasieg;
                    float3 d = Miejsce(uv, Glebia(uv)) - p; float l = length(d); suma += saturate(dot(n, d) / (l + .001) - .12) * saturate(1.3 - l / .95);
                }
                float ao = saturate(1 - suma / 14 * 2.1); return lerp(ao, 1, smoothstep(40, 70, z));
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            float4 frag(v2f_img i) : SV_Target
            {
                float z = Glebia(i.uv), s = 0, w = 0;
                for (int x = -2; x < 2; x++) for (int y = -2; y < 2; y++) { float2 uv = i.uv + (float2(x, y) + .5) * _MainTex_TexelSize.xy; float q = saturate(1 - abs(Glebia(uv) - z) / (.04 * z + .05)) + .001; s += tex2Dlod(_MainTex, float4(uv, 0, 0)).r * q; w += q; }
                return s / w;
            }
            ENDCG
        }
        Pass
        {
            Blend DstColor Zero
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target { float a = tex2D(_MainTex, i.uv).r; return float4(lerp(float3(.10, .11, .15), 1, a), 1); }
            ENDCG
        }
    }
}
