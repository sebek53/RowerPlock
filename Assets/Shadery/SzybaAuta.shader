// Szyba jadącego auta: przyciemniona, widać przez nią ludzi, a pod kątem odbija niebo
Shader "Rower/SzybaAuta"
{
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 sw : TEXCOORD0; float3 nor : TEXCOORD1; UNITY_FOG_COORDS(2) };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.sw = mul(unity_ObjectToWorld, v.vertex).xyz; o.nor = UnityObjectToWorldNormal(v.normal); UNITY_TRANSFER_FOG(o, o.pos); return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.nor), v = normalize(_WorldSpaceCameraPos - i.sw), w = reflect(-v, n); float p = 1 - saturate(dot(n, v)), od = .06 + .74 * p * p * p;
                half3 nieb = DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, w, 1), unity_SpecCube0_HDR); float a = saturate(.30 + od);
                fixed4 k = fixed4(lerp(float3(.010, .014, .016), nieb, od / a), a); UNITY_APPLY_FOG(i.fogCoord, k); return k;
            }
            ENDCG
        }
    }
}
