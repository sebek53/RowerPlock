// Niebo z chmurami; przy horyzoncie przechodzi w kolor mgły, więc krawędź mapy się nie odcina
Shader "Rower/Niebo"
{
    Properties
    {
        _Chmury ("Chmury", 2D) = "gray" {}
        _Gora ("Kolor nad głową", Color) = (0.20,0.42,0.78,1)
        _Dol ("Kolor niżej", Color) = (0.55,0.73,0.92,1)
        _Pokrycie ("Zachmurzenie", Range(0,1)) = 0.45
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            sampler2D _Chmury; fixed4 _Gora, _Dol; half _Pokrycie;
            struct v2f { float4 poz : SV_POSITION; float3 kier : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.poz = UnityObjectToClipPos(v.vertex); o.kier = v.vertex.xyz; return o; }
            half Gestosc(float2 uv) { return tex2Dlod(_Chmury, float4(uv, 0, 0)).r; }
            half4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.kier); float w = saturate(d.y);
                half3 k = lerp(_Dol.rgb, _Gora.rgb, pow(w, .55));
                float slonce = saturate(dot(d, _WorldSpaceLightPos0.xyz));
                k += _LightColor0.rgb * (pow(slonce, 12) * .10 + pow(slonce, 1800) * 6);
                if (d.y > .02)
                {
                    float2 uv = d.xz / (d.y + .12) * .11 + _Time.y * float2(.0012, .0005);
                    half g = Gestosc(uv), prog = 1 - _Pokrycie, ch = smoothstep(prog - .04, prog + .20, g);
                    // Strona chmury odwrócona od słońca jest ciemniejsza
                    half cien = saturate((g - Gestosc(uv + _WorldSpaceLightPos0.xz * .018)) * 3 + .62);
                    k = lerp(k, lerp(half3(.50, .56, .66), half3(1.05, 1.02, .98), cien), ch * smoothstep(.02, .22, d.y) * .92);
                }
                k = lerp(unity_FogColor.rgb, k * .62, smoothstep(0, .16, d.y));
                return half4(k, 1);
            }
            ENDCG
        }
    }
}
