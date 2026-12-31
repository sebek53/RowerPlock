// Ostatni krok obrazu: wygładzenie schodków na krawędziach (uproszczone FXAA), wyostrzenie, krzywa filmowa, barwy i lekkie przyciemnienie rogów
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
                float3 ca = tex2D(_MainTex, i.uv + p * float2(-.5, -.5)).rgb, cb = tex2D(_MainTex, i.uv + p * float2(.5, -.5)).rgb, cd = tex2D(_MainTex, i.uv + p * float2(-.5, .5)).rgb, ce = tex2D(_MainTex, i.uv + p * float2(.5, .5)).rgb;
                float a = Jasn(ca), b = Jasn(cb), d = Jasn(cd), e = Jasn(ce);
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
                else c = max(0, c + (c - .25 * (ca + cb + cd + ce)) * .5);      // drobne szczegóły: faktura kostki, tynku i liści
                // Krzywa filmowa (ACES): jasny beton nie przepala się do bieli, a cienie mają głębię. Scena jest na nią przyciemniona o .62
                c *= 1.32; c = saturate(c * (2.51 * c + .03) / (c * (2.43 * c + .59) + .14) * 1.14);
                // Barwy jak w aparacie: mniej jaskrawo, ciepłe światła i chłodne cienie
                float sz = dot(c, float3(.2126, .7152, .0722)); c = max(0, lerp(sz.xxx, c, .88)) * lerp(float3(.95, .99, 1.06), float3(1.03, 1.0, .95), saturate(sz * 1.6));
                float2 r2 = i.uv - .5; c *= 1 - dot(r2, r2) * .25;
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
