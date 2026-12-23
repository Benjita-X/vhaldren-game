// Shader triplanar del mundo de Vhaldren (pipeline integrado).
// Proyecta la textura segun la posicion en el mundo, de modo que el suelo de 92 m,
// un muro largo y un bloque pequeño comparten la misma escala sin estirarse.
// Mezcla los tres ejes por la normal y añade relieve con el mapa normal.
Shader "Vhaldren/Triplanar"
{
    Properties
    {
        _MainTex ("Color", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _Color ("Tinte", Color) = (1,1,1,1)
        _Tile ("Metros por repeticion", Float) = 4
        _BumpScale ("Relieve", Range(0, 2)) = 1
        _Glossiness ("Suavidad", Range(0, 1)) = 0.12
        _Sharpness ("Nitidez de mezcla", Range(1, 8)) = 4
        _Musgo ("Musgo en lo que mira al cielo", Range(0, 1)) = 0
        _MusgoColor ("Color del musgo", Color) = (0.30,0.38,0.16,1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 250

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        fixed4 _Color;
        float _Tile;
        float _BumpScale;
        half _Glossiness;
        float _Sharpness;
        half _Musgo;
        fixed4 _MusgoColor;

        float Azar(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
        float Manchas(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3 - 2 * f);
            return lerp(lerp(Azar(i), Azar(i + float2(1, 0)), f.x),
                        lerp(Azar(i + float2(0, 1)), Azar(i + float2(1, 1)), f.x), f.y);
        }

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        // Los modelos del kit no traen UV ni tangentes: se inventa una tangente cualquiera
        // perpendicular a la normal y el relieve se calcula en ejes del mundo.
        void vert(inout appdata_full v)
        {
            float3 eje = abs(v.normal.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0);
            v.tangent = float4(normalize(cross(eje, v.normal)), 1);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 posicion = IN.worldPos;
            float3 n = normalize(WorldNormalVector(IN, float3(0, 0, 1)));
            float3 weights = pow(abs(n), _Sharpness);
            weights /= max(dot(weights, float3(1, 1, 1)), 0.0001);

            float scale = 1.0 / max(_Tile, 0.05);
            float2 uvX = posicion.zy * scale;
            float2 uvY = posicion.xz * scale;
            float2 uvZ = posicion.xy * scale;

            fixed4 color = tex2D(_MainTex, uvX) * weights.x +
                           tex2D(_MainTex, uvY) * weights.y +
                           tex2D(_MainTex, uvZ) * weights.z;

            float3 nX = UnpackScaleNormal(tex2D(_BumpMap, uvX), _BumpScale);
            float3 nY = UnpackScaleNormal(tex2D(_BumpMap, uvY), _BumpScale);
            float3 nZ = UnpackScaleNormal(tex2D(_BumpMap, uvZ), _BumpScale);
            // Relieve triplanar en ejes del mundo (mezcla "whiteout"), devuelto a tangente.
            nX = float3(nX.xy + n.zy, abs(nX.z) * n.x);
            nY = float3(nY.xy + n.xz, abs(nY.z) * n.y);
            nZ = float3(nZ.xy + n.xy, abs(nZ.z) * n.z);
            float3 relieve = normalize(nX.zyx * weights.x + nY.xzy * weights.y + nZ.xyz * weights.z);
            float3x3 aTangente = float3x3(WorldNormalVector(IN, float3(1, 0, 0)),
                WorldNormalVector(IN, float3(0, 1, 0)), WorldNormalVector(IN, float3(0, 0, 1)));
            o.Normal = normalize(mul(aTangente, relieve));

            fixed3 tono = color.rgb * _Color.rgb;
            // Musgo: crece arriba y en las repisas, a manchas; la textura le da grano.
            float2 q = posicion.xz + posicion.y * 0.37;
            float mancha = Manchas(q * 0.55) * 0.6 + Manchas(q * 2.1) * 0.4;
            float musgo = _Musgo * saturate((n.y + mancha * 0.9 - 0.62) * 2.6);
            fixed grano = dot(color.rgb, fixed3(0.3, 0.59, 0.11));
            o.Albedo = lerp(tono, _MusgoColor.rgb * (0.55 + grano * 0.95), musgo);
            o.Metallic = 0;
            o.Smoothness = _Glossiness * (1 - musgo * 0.6);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
