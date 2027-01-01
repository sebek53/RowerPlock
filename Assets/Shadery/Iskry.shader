// Iskry, błyski, dym i osmalenia petard: jedna siatka kart. UV.z: 0 światło (dodawane), 1 dym z nierównym brzegiem, 2 strzęp papieru
Shader "Rower/Iskry"
{
    Properties { _MainTex ("Nierówności dymu", 2D) = "gray" {} }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
        Blend One OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct app { float4 p : POSITION; float3 uv : TEXCOORD0; fixed4 k : COLOR; };
            struct v2f { float4 poz : SV_POSITION; float3 uv : TEXCOORD0; fixed4 k : COLOR; };
            v2f vert(app v) { v2f o; o.poz = UnityObjectToClipPos(v.p); o.uv = v.uv; o.k = v.k; return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 d = i.uv.xy * 2 - 1; half r = length(d);
                half4 swiatlo = half4(i.k.rgb * pow(saturate(1 - r), 2.2) * 1.6, 0);
                half n = tex2D(_MainTex, i.uv.xy * .35 + i.k.r).r, dym = saturate((1 - r) * 1.7 - (1 - n) * .9) * i.k.a;
                half a = i.uv.z > 1.5 ? i.k.a : dym; half3 k = i.k.rgb * .62 * (i.uv.z > 1.5 ? 1 : .8 + .35 * i.uv.y);
                return i.uv.z < .5 ? swiatlo : half4(k * a, a);
            }
            ENDCG
        }
    }
}
