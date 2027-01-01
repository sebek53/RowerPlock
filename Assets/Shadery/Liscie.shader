// Karty liści: wycięcie po alfie, kolor osobny dla każdego drzewa, lekki ruch od wiatru
Shader "Rower/Liscie"
{
    Properties
    {
        _MainTex ("Tekstura", 2D) = "white" {}
        _Odciecie ("Odcięcie", Range(0,1)) = 0.4
        _Wiatr ("Wiatr", Float) = 0.05
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Lisc vertex:vert addshadow noforwardadd nolightmap nodynlightmap nolppv noshadowmask novertexlights nodirlightmap nometa exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        // Stały rozmiar grupy: inaczej przeglądarka kompiluje osobny shader dla każdej liczby kopii i gra się przycina.
        // Mały, bo do karty idzie zawsze pełna grupa, nawet dla kilku kopii
        #pragma instancing_options forcemaxcount:40 nolightprobe nolodfade nolightmap
        #pragma target 3.0
        sampler2D _MainTex; half _Odciecie; float _Wiatr, _Podmuch;
        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(fixed4, _Kolor)
        UNITY_INSTANCING_BUFFER_END(Props)
        struct Input { float2 uv_MainTex; float3 worldPos; fixed4 kol; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
            float f = _Time.y * 1.6 + w.x * 0.35 + w.z * 0.27;
            v.vertex.xyz += float3(sin(f), sin(f * 1.7 + w.y) * 0.4, cos(f * 0.8)) * _Wiatr * (1 + 2.2 * _Podmuch) * saturate(v.vertex.y * 0.25);
            // Przy podmuchu cała korona wychyla się razem
            float fala = sin(w.x * .05 + w.z * .04 - _Time.y * 1.3) * .5 + .5; v.vertex.xz += float2(.84, .54) * (.22 * _Podmuch * fala * saturate(v.vertex.y * .12));
            o.kol = v.color;
        }
        // Światło przechodzi przez liście, więc strona zacieniona nie jest czarna
        half4 LightingLisc(SurfaceOutput s, half3 l, half3 v, half at)
        {
            half d = saturate(dot(s.Normal, l) * 0.5 + 0.5);
            half pod = pow(saturate(dot(-v, l)), 3) * .9;      // pod słońce korona świeci na żółtozielono
            return half4(s.Albedo * _LightColor0.rgb * (d + pod * half3(1.1, 1, .45)) * at, 1);
        }
        void surf(Input i, inout SurfaceOutput o)
        {
            fixed4 t = tex2D(_MainTex, i.uv_MainTex);
            #ifndef UNITY_PASS_SHADOWCASTER
            // Karta oglądana z boku dawałaby rozciągnięte smugi, więc znika
            float3 n = normalize(cross(ddx(i.worldPos), ddy(i.worldPos)));
            t.a *= smoothstep(0.08, 0.35, abs(dot(n, normalize(_WorldSpaceCameraPos - i.worldPos))));
            #endif
            #ifndef UNITY_PASS_SHADOWCASTER
            // Liście tuż przed kamerą znikają: inaczej przy wjeździe pod koronę migają na całym ekranie
            t.a *= smoothstep(1.5, 5, distance(_WorldSpaceCameraPos, i.worldPos));
            #endif
            clip(t.a - _Odciecie);
            o.Albedo = t.rgb * i.kol.rgb * UNITY_ACCESS_INSTANCED_PROP(Props, _Kolor).rgb; o.Alpha = 1;
            // Prawdziwe liście są mniej jaskrawe niż na teksturze
            o.Albedo = lerp(dot(o.Albedo, half3(.3, .59, .11)).xxx, o.Albedo, .80) * half3(1.04, 1, .98);
            // Światło nieba przebija przez koronę, więc od spodu liście nie są czarne
            o.Emission = o.Albedo * half3(.25, .28, .17);
        }
        ENDCG
    }
    FallBack "Transparent/Cutout/VertexLit"
}
