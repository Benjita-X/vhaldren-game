// Imagen final del mundo: bruma por profundidad (0), brillo de las luces (1-3),
// color, viñeta (4) y suavizado de bordes (5). La usa CamaraVisual.
Shader "Hidden/Vhaldren/Imagen"
{
    Properties { _MainTex ("Imagen", 2D) = "white" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex; float4 _MainTex_TexelSize; half4 _MainTex_ST;
    sampler2D _Brillo;
    sampler2D_float _CameraDepthTexture;
    float4x4 _CamAMundo;
    float4 _Proy;          // 1/m00, 1/m11, plano lejano, altura de referencia
    float4 _Bruma;         // densidad, inicio, densidad de la capa baja, espesor de la capa
    float4 _BrumaColor, _BrumaBaja, _BrumaLuna, _LunaDir;
    float4 _Umbral;        // umbral, rodilla, intensidad, noche
    float4 _Grado;         // contraste, saturacion, viñeta, exposicion

    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 uvD : TEXCOORD1; };
    v2f vert (appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord.xy;
        o.uvD = v.texcoord.xy;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0) o.uvD.y = 1 - o.uvD.y;
        #endif
        return o;
    }

    float ruido (float2 p)
    {
        float2 i = floor(p), f = frac(p);
        f = f * f * (3 - 2 * f);
        float4 h = frac(sin(float4(dot(i, float2(12.99, 78.23)), dot(i + float2(1, 0), float2(12.99, 78.23)),
            dot(i + float2(0, 1), float2(12.99, 78.23)), dot(i + 1, float2(12.99, 78.23)))) * 4375.85);
        return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
    }

    half4 fragBruma (v2f i) : SV_Target
    {
        half4 c = tex2D(_MainTex, i.uv);
        float crudo = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uvD);
        float ojo = LinearEyeDepth(crudo);
        // El cielo ya trae su propio horizonte.
        if (ojo > _Proy.z * 0.98) return c;
        float3 rayo = float3((i.uvD * 2 - 1) * _Proy.xy, -1);
        float3 dirMundo = mul((float3x3)_CamAMundo, rayo);
        float3 camara = float3(_CamAMundo._m03, _CamAMundo._m13, _CamAMundo._m23);
        float3 mundo = camara + dirMundo * ojo;
        float dist = ojo * length(rayo);
        float lejos = max(0, dist - _Bruma.y);
        float capa = saturate((_Proy.w - mundo.y) / _Bruma.w + 0.25);
        float n = ruido(mundo.xz * 0.045 + _Time.y * float2(0.05, 0.03)) * 0.65 + ruido(mundo.xz * 0.13 - _Time.y * 0.04) * 0.35;
        float general = 1 - exp(-lejos * _Bruma.x);
        float baja = 1 - exp(-lejos * _Bruma.z * capa * (0.35 + 1.3 * n));
        float haciaLuna = pow(saturate(dot(normalize(dirMundo), -_LunaDir.xyz) * 0.5 + 0.5), 3);
        half3 color = lerp(_BrumaColor.rgb, _BrumaLuna.rgb, haciaLuna * _BrumaLuna.a);
        c.rgb = lerp(c.rgb, _BrumaBaja.rgb, saturate(baja) * _BrumaBaja.a);
        c.rgb = lerp(c.rgb, color, saturate(general));
        return c;
    }

    half3 caja (float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(-d, -d, d, d);
        return (tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb +
                tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb) * 0.25;
    }
    half4 fragUmbral (v2f i) : SV_Target
    {
        half3 c = min(caja(i.uv, 1), 12);
        half b = max(c.r, max(c.g, c.b));
        half s = clamp(b - _Umbral.x + _Umbral.y, 0, 2 * _Umbral.y);
        s = s * s / (4 * _Umbral.y + 1e-4);
        return half4(c * max(s, b - _Umbral.x) / max(b, 1e-4), 1);
    }
    half4 fragBajar (v2f i) : SV_Target { return half4(caja(i.uv, 1), 1); }
    half4 fragSubir (v2f i) : SV_Target { return half4(caja(i.uv, 0.5) + tex2D(_Brillo, i.uvD).rgb, 1); }

    half4 fragFinal (v2f i) : SV_Target
    {
        half3 c = tex2D(_MainTex, i.uv).rgb + tex2D(_Brillo, i.uvD).rgb * _Umbral.z;
        c *= _Grado.w;
        // Compresion suave: lo que pasa de 0.75 se acerca a 1 sin quemarse.
        c = c < 0.75 ? c : 0.75 + 0.25 * (1 - exp(-(c - 0.75) * 1.6));
        half l = dot(c, half3(0.30, 0.59, 0.11));
        c = lerp(l.xxx, c, _Grado.y);
        c = lerp(c, c * c * (3 - 2 * c), _Grado.x);
        // Sombras hacia el azul verdoso, luces hacia el ambar.
        half sombra = 1 - smoothstep(0, 0.55, l);
        c += sombra * half3(-0.006, 0.006, 0.014) * (0.4 + _Umbral.w);
        c *= lerp(half3(1, 1, 1), half3(1.05, 1.0, 0.93), smoothstep(0.35, 0.95, l));
        float2 q = (i.uvD - 0.5) * float2(1.05, 1.0);
        c *= lerp(1, saturate(1.16 - dot(q, q) * 1.9), _Grado.z);
        c += (frac(sin(dot(i.uv, float2(12.9898, 78.233))) * 43758.5453) - 0.5) / 255.0;
        return half4(saturate(c), 1);
    }

    half luma (half3 c) { return dot(c, half3(0.30, 0.59, 0.11)); }
    half4 fragBordes (v2f i) : SV_Target
    {
        float2 t = _MainTex_TexelSize.xy;
        half3 m = tex2D(_MainTex, i.uv).rgb;
        half nw = luma(tex2D(_MainTex, i.uv + t * float2(-1, -1)).rgb), ne = luma(tex2D(_MainTex, i.uv + t * float2(1, -1)).rgb);
        half sw = luma(tex2D(_MainTex, i.uv + t * float2(-1, 1)).rgb), se = luma(tex2D(_MainTex, i.uv + t * float2(1, 1)).rgb);
        half lm = luma(m);
        half mn = min(lm, min(min(nw, ne), min(sw, se))), mx = max(lm, max(max(nw, ne), max(sw, se)));
        if (mx - mn < max(0.03, mx * 0.10)) return half4(m, 1);
        float2 dir = float2(-((nw + ne) - (sw + se)), (nw + sw) - (ne + se));
        float red = max((nw + ne + sw + se) * 0.03125, 0.0078125);
        dir = clamp(dir / (min(abs(dir.x), abs(dir.y)) + red), -8, 8) * t;
        half3 a = 0.5 * (tex2D(_MainTex, i.uv + dir * (1.0 / 3 - 0.5)).rgb + tex2D(_MainTex, i.uv + dir * (2.0 / 3 - 0.5)).rgb);
        half3 b = a * 0.5 + 0.25 * (tex2D(_MainTex, i.uv - dir * 0.5).rgb + tex2D(_MainTex, i.uv + dir * 0.5).rgb);
        half lb = luma(b);
        return half4(lb < mn || lb > mx ? a : b, 1);
    }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBruma
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragUmbral
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBajar
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragSubir
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragFinal
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBordes
            #pragma target 3.0
            ENDCG }
    }
    Fallback Off
}
