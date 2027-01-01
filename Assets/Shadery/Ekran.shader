// Przebiegi 1-3 robią z jasnych miejsc miękką poświatę i smugi słońca w małym obrazie. Przebieg 0 to ostatni krok: wygładzenie schodków na krawędziach (uproszczone FXAA), wyostrzenie, krzywa filmowa, barwy i lekkie przyciemnienie rogów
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
            sampler2D _MainTex, _Poswiata; float4 _MainTex_TexelSize; half _SilaPoswiaty;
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
                else c = max(c * .8, c + (c - .25 * (ca + cb + cd + ce)) * .5);      // drobne szczegóły: faktura kostki, tynku i liści
                // Poświata wokół jasnych miejsc, dodana przed krzywą filmową jak w obiektywie
                c += tex2D(_Poswiata, i.uv).rgb * _SilaPoswiaty;
                // Krzywa filmowa (ACES): jasny beton nie przepala się do bieli, a cienie mają głębię. Scena jest na nią przyciemniona o .62
                c *= 1.32; c = saturate(c * (2.51 * c + .03) / (c * (2.43 * c + .59) + .14) * 1.14);
                // Barwy jak w aparacie: mniej jaskrawo, ciepłe światła i chłodne cienie
                float sz = dot(c, float3(.2126, .7152, .0722)); c = max(0, lerp(sz.xxx, c, .93)) * lerp(float3(.95, .99, 1.06), float3(1.03, 1.0, .95), saturate(sz * 1.6));
                float2 r2 = i.uv - .5; c *= 1 - dot(r2, r2) * .25;
                return fixed4(c, 1);
            }
            ENDCG
        }
        // 1: jasne miejsca w ćwiartce rozdzielczości
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            half3 Jasne(float2 uv) { half3 c = tex2D(_MainTex, uv).rgb; half j = max(c.r, max(c.g, c.b)); return c * saturate((j - .48) / .4); }
            fixed4 frag(v2f_img i) : SV_Target { float2 p = _MainTex_TexelSize.xy; return fixed4(.25 * (Jasne(i.uv + p * float2(-1, -1)) + Jasne(i.uv + p * float2(1, -1)) + Jasne(i.uv + p * float2(-1, 1)) + Jasne(i.uv + p)), 1); }
            ENDCG
        }
        // 2: rozmycie w jednym kierunku
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _Krok;
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 k = _Krok.xy; half3 c = tex2D(_MainTex, i.uv).rgb * .227;
                c += (tex2D(_MainTex, i.uv + k * 1.385).rgb + tex2D(_MainTex, i.uv - k * 1.385).rgb) * .316 + (tex2D(_MainTex, i.uv + k * 3.231).rgb + tex2D(_MainTex, i.uv - k * 3.231).rgb) * .0703;
                return fixed4(c, 1);
            }
            ENDCG
        }
        // 3: dwie szerokości poświaty razem, a pod słońce smugi światła między koronami
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Szeroka; float4 _Slonce;
            fixed4 frag(v2f_img i) : SV_Target
            {
                half3 c = tex2D(_MainTex, i.uv).rgb * .5 + tex2D(_Szeroka, i.uv).rgb * .6, s = 0;
                if (_Slonce.z > 0)
                {
                    float2 k = (_Slonce.xy - i.uv) * .055; float2 uv = i.uv; half w = 1;
                    for (int q = 0; q < 14; q++) { uv += k; s += tex2D(_MainTex, uv).rgb * w; w *= .92; }
                    c += s * half3(.085, .074, .054) * _Slonce.z * saturate(1.25 - length((_Slonce.xy - i.uv) * half2(1, .7)));
                }
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
