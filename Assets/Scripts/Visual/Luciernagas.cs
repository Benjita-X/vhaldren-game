using UnityEngine;
using Vhaldren.Gameplay.World;

namespace Vhaldren.Gameplay.Visual
{
    /// <summary>Puntos de luz que flotan cerca del jugador de noche: vida barata, sin luces reales.</summary>
    [DisallowMultipleComponent]
    public sealed class Luciernagas : MonoBehaviour
    {
        private static Luciernagas activa;
        private ParticleSystem sistema;
        private Material material;
        private Texture2D punto;

        public static void Asegurar()
        {
            if (activa == null)
                activa = new GameObject("Luciernagas").AddComponent<Luciernagas>();
        }

        private void Awake()
        {
            Shader sombreador = Resources.Load<Shader>("VfxVhaldren/VfxParticula");
            if (sombreador == null)
            {
                enabled = false;
                return;
            }
            punto = new Texture2D(32, 32, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float d = new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                    punto.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            punto.Apply();
            material = new Material(sombreador) { hideFlags = HideFlags.HideAndDontSave, mainTexture = punto };
            material.SetFloat("_Intensity", 2.4f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);

            sistema = gameObject.AddComponent<ParticleSystem>();
            sistema.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule general = sistema.main;
            general.simulationSpace = ParticleSystemSimulationSpace.World;
            general.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
            general.startSpeed = 0f;
            general.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.17f);
            general.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.72f, 0.26f), new Color(0.75f, 1f, 0.45f));
            general.maxParticles = 160;
            ParticleSystem.ShapeModule forma = sistema.shape;
            forma.shapeType = ParticleSystemShapeType.Box;
            forma.scale = new Vector3(36f, 3.2f, 30f);
            ParticleSystem.NoiseModule deriva = sistema.noise;
            deriva.enabled = true;
            deriva.strength = 0.55f;
            deriva.frequency = 0.35f;
            ParticleSystem.ColorOverLifetimeModule vida = sistema.colorOverLifetime;
            vida.enabled = true;
            var curva = new Gradient();
            curva.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.35f, 0.5f),
                        new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            vida.color = curva;
            var dibujo = GetComponent<ParticleSystemRenderer>();
            dibujo.sharedMaterial = material;
            dibujo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sistema.Play();
        }

        private void LateUpdate()
        {
            if (sistema == null)
                return;
            Camera camara = Camera.main;
            if (camara == null)
                return;
            Vector3 centro = camara.transform.position + camara.transform.forward * 24f;
            Terrain suelo = Terrain.activeTerrain;
            if (suelo != null)
                centro.y = suelo.SampleHeight(centro) + suelo.transform.position.y + 1.7f;
            transform.position = centro;
            ParticleSystem.EmissionModule emision = sistema.emission;
            emision.rateOverTime = Mathf.Clamp01(1f - DayNightCycle.Daylight * 1.6f) * 20f;
        }

        private void OnDestroy()
        {
            if (activa == this)
                activa = null;
            if (material != null)
                Destroy(material);
            if (punto != null)
                Destroy(punto);
        }
    }
}
