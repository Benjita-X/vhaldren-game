using UnityEngine;
using Vhaldren.Gameplay.World;

namespace Vhaldren.Gameplay.Visual
{
    /// <summary>
    /// Ultimo paso de la imagen: resplandor de fuegos y magia, color, viñeta y bordes suaves.
    /// Va despues de <see cref="CamaraVisual"/>, cuando ya se dibujo todo menos la interfaz.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera), typeof(CamaraVisual))]
    public sealed class AcabadoVisual : MonoBehaviour
    {
        private const int Niveles = 5;
        private readonly RenderTexture[] cadena = new RenderTexture[Niveles];
        private CamaraVisual visual;

        private void OnEnable() => visual = GetComponent<CamaraVisual>();

        private void OnRenderImage(RenderTexture origen, RenderTexture destino)
        {
            Material m = visual != null ? visual.Imagen : null;
            if (m == null)
            {
                Graphics.Blit(origen, destino);
                return;
            }
            float noche = 1f - DayNightCycle.Daylight;
            m.SetVector("_Umbral", new Vector4(Mathf.Lerp(1.05f, 0.72f, noche), 0.25f, Mathf.Lerp(0.10f, 0.20f, noche), noche));
            m.SetVector("_Grado", new Vector4(Mathf.Lerp(0.22f, 0.30f, noche), Mathf.Lerp(1.06f, 1.14f, noche),
                Mathf.Lerp(0.35f, 0.85f, noche), Mathf.Lerp(1f, 1.12f, noche)));

            int ancho = origen.width / 2, alto = origen.height / 2;
            RenderTextureFormat formato = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float)
                ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.ARGBHalf;
            RenderTexture anterior = origen;
            int usados = 0;
            for (int i = 0; i < Niveles && ancho > 8 && alto > 8; i++, usados++)
            {
                cadena[i] = RenderTexture.GetTemporary(ancho, alto, 0, formato);
                cadena[i].filterMode = FilterMode.Bilinear;
                Graphics.Blit(anterior, cadena[i], m, i == 0 ? 1 : 2);
                anterior = cadena[i];
                ancho /= 2;
                alto /= 2;
            }
            RenderTexture brillo = usados > 0 ? cadena[usados - 1] : null;
            RenderTexture suelta = null;
            for (int i = usados - 2; i >= 0; i--)
            {
                RenderTexture subida = RenderTexture.GetTemporary(cadena[i].width, cadena[i].height, 0, formato);
                subida.filterMode = FilterMode.Bilinear;
                m.SetTexture("_Brillo", cadena[i]);
                Graphics.Blit(brillo, subida, m, 3);
                if (suelta != null)
                    RenderTexture.ReleaseTemporary(suelta);
                suelta = subida;
                brillo = subida;
            }
            m.SetTexture("_Brillo", brillo != null ? (Texture)brillo : Texture2D.blackTexture);
            RenderTexture color = RenderTexture.GetTemporary(origen.width, origen.height, 0, RenderTextureFormat.ARGB32);
            color.filterMode = FilterMode.Bilinear;
            Graphics.Blit(origen, color, m, 4);
            Graphics.Blit(color, destino, m, 5);

            RenderTexture.ReleaseTemporary(color);
            if (suelta != null)
                RenderTexture.ReleaseTemporary(suelta);
            for (int i = 0; i < usados; i++)
            {
                RenderTexture.ReleaseTemporary(cadena[i]);
                cadena[i] = null;
            }
        }
    }
}
