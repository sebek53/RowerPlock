// Świecący słup bramki: przy ziemi pełny kolor, ku górze zanika
Shader "Rower/Znacznik"
{
    Properties { _Color ("Kolor", Color) = (1,.55,.1,.8) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha One ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct v2f { float4 poz : SV_POSITION; float2 d : TEXCOORD0; };
            // Walec Unity ma wysokość od -1 do 1
            v2f vert(appdata_base v) { v2f o; o.poz = UnityObjectToClipPos(v.vertex); o.d = float2(v.vertex.y * .5 + .5, abs(dot(normalize(ObjSpaceViewDir(v.vertex)), v.normal))); return o; }
            fixed4 frag(v2f i) : SV_Target { float g = 1 - i.d.x; return fixed4(_Color.rgb, _Color.a * g * g * (.35 + .65 * i.d.y) * (.85 + .15 * sin(_Time.y * 4 - i.d.x * 14))); }
            ENDCG
        }
    }
}
