// Klatka schodowa: światło lamp policzone w wierzchołkach. Alfa: 0 ściana z lamperią, 0.25 lastryko, 0.5 gładkie, 1 świecące
Shader "Rower/Klatka"
{
    Properties { _Lamperia ("Lamperia", Color) = (.30, .42, .34, 1) }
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
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 sw : TEXCOORD1; float2 sila : TEXCOORD2; fixed4 kol : COLOR; };
            v2f vert(appdata_full v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; o.sila = v.texcoord1; o.sw = mul(unity_ObjectToWorld, v.vertex).xyz; o.kol = v.color; return o; }
            fixed4 _Lamperia; float4 _Latarka, _LatarkaKier;
            float los(float2 p) { return frac(sin(dot(p, float2(12.99, 78.23))) * 43758.5); }
            float szum(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(los(i), los(i + float2(1, 0)), f.x), lerp(los(i + float2(0, 1)), los(i + 1), f.x), f.y); }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 k = i.kol.rgb; if (i.kol.a > .9) return fixed4(k, 1);
                float d = distance(_WorldSpaceCameraPos, i.sw), ostro = saturate(1.5 - d * .12);
                if (i.kol.a < .1)
                {
                    // Lamperia do 1,4 m z paskiem na górze, wyżej biała farba; przy podłodze cokolik i brud
                    float h = i.uv.y, m = fwidth(h) + .002; float3 farba = float3(.66, .64, .58) * (.93 + .09 * szum(i.uv * 3));
                    k = lerp(_Lamperia.rgb * (.92 + .12 * szum(i.uv * 2.3)), farba, smoothstep(1.40 - m, 1.40 + m, h)); k *= 1 - .55 * smoothstep(.016 + m, .016, abs(h - 1.40)); k *= 1 - .45 * step(h, .09) * step(0, h);
                    k *= 1 - .22 * smoothstep(.5, 0, h) * szum(i.uv * 5); k *= 1 - .10 * smoothstep(.62, .8, szum(i.uv * 1.1 + 9));
                }
                else if (i.kol.a < .35)
                {
                    // Lastryko: jasne i ciemne ziarna, fugi co 30 cm
                    float2 c = i.uv / .3, f = abs(frac(c) - .5); float z = los(floor(i.uv * 95)); k *= .86 + .22 * szum(i.uv * 2) + ostro * (z > .80 ? .30 : z < .16 ? -.28 : 0); k *= 1 - .35 * smoothstep(.478, .492, max(f.x, f.y)) * ostro;
                }
                float3 l = i.sw - _Latarka.xyz; float odl = length(l), c = dot(l / max(.01, odl), _LatarkaKier.xyz), snop = smoothstep(.80, .97, c) * .75 + smoothstep(.955, .992, c) * .55;
                float3 sw = lerp(float3(1, .90, .74), float3(.86, .94, 1), i.sila.y) * i.sila.x + float3(1, .93, .78) * (_Latarka.w * snop / (1 + .05 * odl * odl) * .5);
                return fixed4(k * sw * .52, 1);
            }
            ENDCG
        }
    }
}
