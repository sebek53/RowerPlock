// Ostatni krok obrazu: wygładzenie schodków na krawędziach (uproszczone FXAA), nasycenie, kontrast i lekkie przyciemnienie rogów
Shader "Rower/Ekran"
{
    Properties { _MainTex ("Obraz", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            float Jasn(float3 c) { return dot(sqrt(c), float3(.299, .587, .114)); }
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 p = _MainTex_TexelSize.xy; float3 c = tex2D(_MainTex, i.uv).rgb;
                float a = Jasn(tex2D(_MainTex, i.uv + p * float2(-.5, -.5)).rgb), b = Jasn(tex2D(_MainTex, i.uv + p * float2(.5, -.5)).rgb);
                float d = Jasn(tex2D(_MainTex, i.uv + p * float2(-.5, .5)).rgb), e = Jasn(tex2D(_MainTex, i.uv + p * float2(.5, .5)).rgb);
                float mn = min(min(a, b), min(d, e)), mx = max(max(a, b), max(d, e));
                if (mx - mn > .06)
                {
                    // Rozmycie wzdłuż krawędzi, nie w poprzek
                    float2 k = float2(-((a + b) - (d + e)), (a + d) - (b + e));
                    k = clamp(k / (min(abs(k.x), abs(k.y)) + .02), -4, 4) * p;
                    float3 r = .5 * (tex2D(_MainTex, i.uv - k / 6).rgb + tex2D(_MainTex, i.uv + k / 6).rgb);
                    float3 s = r * .5 + .25 * (tex2D(_MainTex, i.uv - k * .5).rgb + tex2D(_MainTex, i.uv + k * .5).rgb); float j = Jasn(s);
                    c = j < mn || j > mx ? r : s;
                }
                float sz = dot(c, float3(.2126, .7152, .0722)); c = max(0, lerp(sz.xxx, c, 1.08));
                float3 g = sqrt(c); g = lerp(g, g * g * (3 - 2 * g), .10); c = g * g;
                float2 r2 = i.uv - .5; c *= 1 - dot(r2, r2) * .25;
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
