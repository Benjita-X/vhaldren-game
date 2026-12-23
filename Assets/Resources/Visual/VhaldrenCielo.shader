// Cielo del mundo: degradado que nace del color de la bruma, estrellas y luna.
Shader "Vhaldren/Cielo"
{
    Properties
    {
        _Horizonte ("Horizonte", Color) = (0.6,0.65,0.7,1)
        _Cenit ("Cenit", Color) = (0.3,0.45,0.7,1)
        _Luna ("Luna", Color) = (0.9,0.95,1,1)
        _LunaDir ("Direccion de la luna", Vector) = (0,0.5,1,0)
        _Noche ("Noche", Range(0,1)) = 0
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
            half4 _Horizonte, _Cenit, _Luna; float4 _LunaDir; half _Noche;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o; }
            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 c = lerp(_Horizonte.rgb, _Cenit.rgb, pow(saturate(d.y * 1.4), 0.55));
                float3 celda = floor(d * 140);
                float h = frac(sin(dot(celda, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                c += step(0.9965, h) * saturate(d.y * 3) * _Noche * (0.35 + 0.35 * sin(_Time.y * 2 + h * 900));
                float a = dot(d, normalize(_LunaDir.xyz));
                float disco = smoothstep(0.99955, 0.99970, a);
                float halo = pow(saturate(a), 900) * 0.8 + pow(saturate(a), 120) * 0.30 + pow(saturate(a), 14) * 0.18;
                c += _Luna.rgb * (disco * 2.2 + halo) * _Noche;
                return half4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
