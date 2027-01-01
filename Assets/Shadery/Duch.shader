// Podgląd stawianego elementu bazy: półprzezroczysty, zielony albo czerwony
Shader "Rower/Duch"
{
    Properties { _Color ("Kolor", Color) = (.3,1,.4,.45) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite On
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color; struct v2f { float4 pos : SV_POSITION; fixed s : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.s = .75 + .25 * dot(UnityObjectToWorldNormal(v.normal), normalize(float3(.3, 1, .5))); return o; }
            fixed4 frag(v2f i) : SV_Target { return fixed4(_Color.rgb * i.s * .62, _Color.a); }
            ENDCG
        }
    }
}
