// Kanał pod ziemią: światło lamp policzone w wierzchołkach, cegły i beton rysowane wzorem. Alfa: 0 cegła, 0.5 beton, 1 woda
Shader "Rower/Kanal"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 sw : TEXCOORD1; fixed4 kol : COLOR; };
            v2f vert(appdata_full v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; o.sw = mul(unity_ObjectToWorld, v.vertex).xyz; o.kol = v.color; return o; }
            float4 _Lampki[8];       // lampki postawione w bazach: miejsce i siła
            float4 _Latarka, _LatarkaKier;       // latarka gracza: miejsce i moc, kierunek
            float los(float2 p) { return frac(sin(dot(p, float2(12.99, 78.23))) * 43758.5); }
            float szum(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(los(i), los(i + float2(1, 0)), f.x), lerp(los(i + float2(0, 1)), los(i + 1), f.x), f.y); }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 k; float d = distance(_WorldSpaceCameraPos, i.sw), ostro = saturate(1.4 - d * .07);
                if (i.kol.a < .25)
                {
                    // Cegła 25 x 7,5 cm z fugą, co drugi rząd przesunięty
                    float2 c = i.uv / float2(.25, .075); c.x += .5 * fmod(floor(c.y), 2); float2 f = abs(frac(c) - .5); float fuga = max(smoothstep(.455, .485, f.x), smoothstep(.40, .46, f.y)) * ostro;
                    k = lerp(float3(.34, .17, .115) * (.72 + .5 * los(floor(c)) * ostro + .25 * (1 - ostro)), float3(.25, .235, .21), fuga); k *= .62 + .5 * szum(i.uv * 1.3); k = lerp(k, float3(.10, .14, .07), saturate(szum(i.uv * .6 + 7) * 1.6 - .95));
                }
                else if (i.kol.a < .75) k = float3(.27, .265, .245) * (.6 + .35 * szum(i.uv * 2.1) + .2 * szum(i.uv * 11) * ostro);
                else
                {
                    float f = szum(i.uv * 3 + float2(0, _Time.y * .7)) * .6 + szum(i.uv * 7 - float2(_Time.y * .4, _Time.y * .9)) * .4; k = float3(.07, .10, .075) + float3(.55, .52, .40) * smoothstep(.62, .80, f) * .55;
                }
                float3 lampy = 0; for (int n = 0; n < 8; n++) { float3 r = _Lampki[n].xyz - i.sw; lampy += float3(1.0, .74, .42) * (_Lampki[n].w / (1 + .8 * dot(r, r))); }
                // Snop latarki: jasny środek, miękki brzeg i słaba poświata dookoła
                float3 l = i.sw - _Latarka.xyz; float odl = length(l), c = dot(l / max(.01, odl), _LatarkaKier.xyz);
                float snop = smoothstep(.80, .97, c) * .75 + smoothstep(.955, .992, c) * .55; lampy += float3(1, .93, .78) * (_Latarka.w * (snop * 1.5 / (1 + .012 * odl * odl) + .15 / (1 + .5 * odl * odl)));
                k *= (i.kol.rgb * .33 + lampy) * 2.1; k = lerp(float3(.002, .003, .003), k, exp(-d * .045)); return fixed4(k, 1);
            }
            ENDCG
        }
    }
}
