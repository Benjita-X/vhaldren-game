using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Vhaldren.Gameplay.Exploration;
using Vhaldren.Gameplay.World;

namespace Vhaldren.Gameplay.Visual
{
    /// <summary>
    /// Pone la imagen final del mundo abierto: luz diferida (cientos de faroles baratos),
    /// bruma por profundidad y cielo con luna. Se añade sola a la camara principal cuando la
    /// escena tiene un <see cref="WorldAtlas"/>; las demas escenas no cambian.
    /// Si la tarjeta grafica no puede con algo, vuelve al dibujado normal del juego.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class CamaraVisual : MonoBehaviour
    {
        public const string RutaImagen = "Visual/VhaldrenImagen";
        public const string RutaCielo = "Visual/VhaldrenCielo";

        private Camera camara;
        private Material imagen;
        private Material cielo;
        private Material cieloAnterior;
        private CameraClearFlags limpiezaAnterior;
        private RenderingPath rutaAnterior;
        private bool hdrAnterior;
        private Light astro;
        private Transform foco;
        private bool listo;

        /// <summary>Material compartido con <see cref="AcabadoVisual"/>; nulo si no se pudo activar.</summary>
        public Material Imagen => listo ? imagen : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Arrancar()
        {
            SceneManager.sceneLoaded -= AlCargar;
            SceneManager.sceneLoaded += AlCargar;
            Preparar();
        }

        private static void AlCargar(Scene escena, LoadSceneMode modo) => Preparar();

        private static void Preparar()
        {
            if (FindFirstObjectByType<WorldAtlas>() == null)
                return;
            Camera principal = Camera.main;
            if (principal != null && principal.GetComponent<CamaraVisual>() == null)
                principal.gameObject.AddComponent<CamaraVisual>();
            LucesCalidas.Asegurar();
            Luciernagas.Asegurar();
        }

        private void OnEnable()
        {
            camara = GetComponent<Camera>();
            Shader sombreador = Resources.Load<Shader>(RutaImagen);
            Shader sombreadorCielo = Resources.Load<Shader>(RutaCielo);
            if (sombreador == null || !sombreador.isSupported || sombreadorCielo == null || !sombreadorCielo.isSupported)
            {
                Debug.LogWarning("Vhaldren: faltan los sombreadores de imagen; se usa el dibujado normal.");
                enabled = false;
                return;
            }
            rutaAnterior = camara.renderingPath;
            hdrAnterior = camara.allowHDR;
            limpiezaAnterior = camara.clearFlags;
            cieloAnterior = RenderSettings.skybox;
            imagen = new Material(sombreador) { hideFlags = HideFlags.HideAndDontSave };
            cielo = new Material(sombreadorCielo) { hideFlags = HideFlags.HideAndDontSave };

            camara.allowHDR = true;
            camara.renderingPath = RenderingPath.DeferredShading;
            camara.depthTextureMode |= DepthTextureMode.Depth;
            camara.clearFlags = CameraClearFlags.Skybox;
            RenderSettings.skybox = cielo;
            // La diferida no funciona en todas las tarjetas: entonces la niebla normal ya basta.
            listo = camara.actualRenderingPath == RenderingPath.DeferredShading;
            if (GetComponent<AcabadoVisual>() == null)
                gameObject.AddComponent<AcabadoVisual>();
        }

        private void OnDisable()
        {
            if (imagen == null)
                return;
            camara.renderingPath = rutaAnterior;
            camara.allowHDR = hdrAnterior;
            camara.clearFlags = limpiezaAnterior;
            if (RenderSettings.skybox == cielo)
                RenderSettings.skybox = cieloAnterior;
            Destroy(imagen);
            Destroy(cielo);
            imagen = null;
            cielo = null;
            listo = false;
        }

        private void LateUpdate()
        {
            if (cielo == null)
                return;
            if (astro == null)
                astro = RenderSettings.sun;
            float noche = 1f - DayNightCycle.Daylight;
            bool carmesi = DayNightCycle.Active != null && DayNightCycle.Active.IsCrimsonMoon;
            Color bruma = RenderSettings.fogColor;
            Color cenit = Color.Lerp(new Color(0.36f, 0.52f, 0.74f),
                carmesi ? new Color(0.16f, 0.04f, 0.08f) : new Color(0.035f, 0.065f, 0.15f), noche);
            cielo.SetColor("_Horizonte", Color.Lerp(bruma, bruma * 1.25f, noche));
            cielo.SetColor("_Cenit", cenit);
            cielo.SetColor("_Luna", carmesi ? new Color(1f, 0.42f, 0.36f) : new Color(0.86f, 0.94f, 1f));
            cielo.SetFloat("_Noche", noche);
            // La luna se ve baja, sobre las montañas; la luz viene del mismo lado pero mas alta.
            Vector3 haciaLuna = astro != null ? -astro.transform.forward : new Vector3(0f, 0.4f, 1f);
            haciaLuna.y = Mathf.Lerp(haciaLuna.y, 0.085f, noche);
            cielo.SetVector("_LunaDir", haciaLuna.normalized);
        }

        // Solo lo opaco: agua, magia y humo se dibujan despues con la niebla normal de Unity.
        [ImageEffectOpaque]
        private void OnRenderImage(RenderTexture origen, RenderTexture destino)
        {
            if (!listo || imagen == null)
            {
                Graphics.Blit(origen, destino);
                return;
            }
            float noche = 1f - DayNightCycle.Daylight;
            Matrix4x4 proyeccion = camara.projectionMatrix;
            imagen.SetMatrix("_CamAMundo", camara.cameraToWorldMatrix);
            imagen.SetVector("_Proy", new Vector4(1f / proyeccion.m00, 1f / proyeccion.m11, camara.farClipPlane, AlturaDelFoco()));
            float densidad = RenderSettings.fog ? RenderSettings.fogDensity : 0f;
            imagen.SetVector("_Bruma", new Vector4(densidad, 14f, Mathf.Lerp(0.003f, 0.011f, noche), 9f));
            Color bruma = RenderSettings.fogColor;
            imagen.SetColor("_BrumaColor", bruma);
            Color baja = Color.Lerp(bruma, new Color(0.13f, 0.25f, 0.30f), noche * 0.7f);
            baja.a = Mathf.Lerp(0.35f, 0.6f, noche);
            imagen.SetColor("_BrumaBaja", baja);
            Color luna = Color.Lerp(bruma, new Color(0.26f, 0.38f, 0.50f), noche);
            luna.a = Mathf.Lerp(0.15f, 0.75f, noche);
            imagen.SetColor("_BrumaLuna", luna);
            imagen.SetVector("_LunaDir", astro != null ? astro.transform.forward : Vector3.down);
            Graphics.Blit(origen, destino, imagen, 0);
        }

        private float AlturaDelFoco()
        {
            if (foco == null)
            {
                var seguidora = GetComponent<Vhaldren.Gameplay.CameraSystem.SimpleFollowCamera>();
                foco = seguidora != null ? seguidora.Target : null;
            }
            return foco != null ? foco.position.y - 0.5f : camara.transform.position.y - 15f;
        }
    }
}
