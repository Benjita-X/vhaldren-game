// Hojas, flores y hierba del mundo. El color va en los vertices (pie oscuro, punta clara);
// alfa de vertice = cuanto lo mueve el viento. Opaco, sin transparencias, con instancias.
Shader "Vhaldren/Planta"
{
    Properties
    {
        _Color ("Tinte", Color) = (1,1,1,1)
        _Viento ("Fuerza del viento", Range(0,0.4)) = 0.09
        _Trasluz ("Luz que atraviesa la hoja", Range(0,1)) = 0.22
        _Glossiness ("Suavidad", Range(0,1)) = 0.22
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="LODFading" }
        LOD 200
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard vertex:vert addshadow fullforwardshadows
        #pragma target 3.0
        #pragma multi_compile_instancing
        fixed4 _Color; half _Viento, _Trasluz, _Glossiness;
        struct Input { fixed4 color : COLOR; float cara : VFACE; };
        void vert (inout appdata_full v)
        {
            float3 m = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
            float fase = m.x * 0.35 + m.z * 0.27;
            float racha = 0.6 + 0.4 * sin(_Time.y * 0.7 + fase * 0.25);
            float2 mov = float2(sin(_Time.y * 1.9 + fase), cos(_Time.y * 1.5 + fase * 1.3)) * _Viento * racha * v.color.a;
            v.vertex.xyz += mul((float3x3)unity_WorldToObject, float3(mov.x, 0, mov.y));
        }
        void surf (Input i, inout SurfaceOutputStandard o)
        {
            fixed3 c = i.color.rgb * _Color.rgb;
            o.Albedo = c;
            o.Emission = c * _Trasluz * 0.35;
            o.Smoothness = _Glossiness;
            o.Metallic = 0;
            o.Normal = float3(0, 0, i.cara >= 0 ? 1 : -1);
        }
        ENDCG
    }
    Fallback "Diffuse"
}
