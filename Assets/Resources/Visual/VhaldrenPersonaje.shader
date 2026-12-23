Shader "Vhaldren/Personaje"
{
    // Personajes de los linajes: color por vértice. uv = (emisión, vuelo de la tela, metal, brillo).
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _EmissionColor ("Emission", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert
        #pragma target 3.0
        fixed4 _Color;
        half4 _EmissionColor;

        struct Input
        {
            float4 tinte;
            float4 datos;
            float3 viewDir;
            fixed cara : VFACE;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.tinte = v.color;
            o.datos = v.texcoord;
            // Capa, bufanda, pelo y cola se mueven con el viento; el cuerpo tiene vuelo 0.
            float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
            float t = _Time.y;
            float onda = sin(t * 3.1 + w.y * 4.0 + w.x * 1.3) + 0.5 * sin(t * 5.7 + w.z * 3.0);
            w += float3(onda * 0.6, sin(t * 4.3 + w.x * 3.0) * 0.35, onda * 0.45) * v.texcoord.y * 0.055;
            v.vertex = mul(unity_WorldToObject, float4(w, 1.0));
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed3 c = IN.tinte.rgb * _Color.rgb;
            o.Albedo = c;
            o.Normal = float3(0, 0, IN.cara > 0 ? 1 : -1);
            o.Metallic = IN.datos.z;
            o.Smoothness = IN.datos.w;
            // Contraluz suave para que la figura se recorte de noche.
            half borde = pow(1.0 - saturate(abs(normalize(IN.viewDir).z)), 3.0);
            o.Emission = c * IN.datos.x * 1.6 + c * borde * 0.22 + _EmissionColor.rgb;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
