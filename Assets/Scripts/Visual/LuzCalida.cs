using System.Collections.Generic;
using UnityEngine;
using Vhaldren.Gameplay.World;

namespace Vhaldren.Gameplay.Visual
{
    /// <summary>
    /// Fuego de farol, brasero u hoguera: luz que tiembla y, si tiene, llama que se mueve.
    /// De noche brilla entera y de dia apenas. <see cref="LucesCalidas"/> apaga las lejanas.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LuzCalida : MonoBehaviour
    {
        internal static readonly List<LuzCalida> Todas = new List<LuzCalida>();

        [SerializeField] private Light luz;
        [SerializeField] private Transform llama;
        [SerializeField, Min(0f)] private float intensidad = 2.2f;
        [Tooltip("Parte de la luz que queda encendida a pleno dia.")]
        [SerializeField, Range(0f, 1f)] private float deDia = 0.15f;
        [SerializeField, Range(0f, 0.5f)] private float temblor = 0.14f;

        private Vector3 escalaLlama = Vector3.one;
        private float semilla;
        private bool cerca;

        public Light Luz => luz;

        /// <summary>La configura el generador del mundo (y las pruebas).</summary>
        public void Configurar(Light nueva, Transform nuevaLlama, float fuerza, float parteDeDia)
        {
            luz = nueva;
            llama = nuevaLlama;
            intensidad = Mathf.Max(0f, fuerza);
            deDia = Mathf.Clamp01(parteDeDia);
        }

        private void Awake()
        {
            if (llama != null)
                escalaLlama = llama.localScale;
            Vector3 p = transform.position;
            semilla = Mathf.Repeat(p.x * 7.31f + p.z * 3.17f, 97f);
        }

        private void OnEnable()
        {
            Todas.Add(this);
            Encender(false);
        }

        private void OnDisable() => Todas.Remove(this);

        internal void Encender(bool valor)
        {
            cerca = valor;
            if (luz != null)
                luz.enabled = valor;
        }

        internal void Avanzar(float tiempo, float noche)
        {
            if (!cerca)
                return;
            float a = Mathf.PerlinNoise(tiempo * 5.3f + semilla, semilla * 0.37f);
            float b = Mathf.PerlinNoise(tiempo * 11.7f, semilla);
            float vaiven = 1f + ((a - 0.5f) * 1.5f + (b - 0.5f) * 0.7f) * temblor * 1.4f;
            if (luz != null)
                luz.intensity = intensidad * vaiven * Mathf.Lerp(deDia, 1f, noche);
            if (llama != null)
            {
                float ancho = 1f + (b - 0.5f) * 0.22f;
                llama.localScale = new Vector3(escalaLlama.x * ancho, escalaLlama.y * (0.88f + a * 0.34f), escalaLlama.z * ancho);
                llama.localRotation = Quaternion.Euler((a - 0.5f) * 13f, tiempo * 50f + semilla * 20f, (b - 0.5f) * 13f);
            }
        }
    }

    /// <summary>Mantiene encendidas solo las luces calidas mas cercanas a la camara.</summary>
    [DisallowMultipleComponent]
    public sealed class LucesCalidas : MonoBehaviour
    {
        /// <summary>Luces vivas a la vez. Con dibujado diferido una GTX 1650 deberia llevarlas bien.</summary>
        public const int Maximo = 28;
        public const float Alcance = 95f;

        private static LucesCalidas activa;
        private readonly List<KeyValuePair<float, LuzCalida>> orden = new List<KeyValuePair<float, LuzCalida>>();
        private float siguiente;

        public static void Asegurar()
        {
            if (activa == null)
                activa = new GameObject("Luces calidas").AddComponent<LucesCalidas>();
        }

        private void OnDestroy()
        {
            if (activa == this)
                activa = null;
        }

        private void Update()
        {
            if (Time.unscaledTime >= siguiente)
            {
                siguiente = Time.unscaledTime + 0.35f;
                Elegir();
            }
            float noche = 1f - DayNightCycle.Daylight;
            for (int i = 0; i < orden.Count && i < Maximo; i++)
                if (orden[i].Value != null)
                    orden[i].Value.Avanzar(Time.time, noche);
        }

        private void Elegir()
        {
            Camera camara = Camera.main;
            if (camara == null)
                return;
            // Un punto delante de la camara, no la camara misma: importan las que se ven.
            Vector3 centro = camara.transform.position + camara.transform.forward * 26f;
            orden.Clear();
            foreach (LuzCalida luz in LuzCalida.Todas)
            {
                float d = (luz.transform.position - centro).sqrMagnitude;
                if (d < Alcance * Alcance)
                    orden.Add(new KeyValuePair<float, LuzCalida>(d, luz));
                else
                    luz.Encender(false);
            }
            orden.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int i = 0; i < orden.Count; i++)
                orden[i].Value.Encender(i < Maximo);
        }
    }
}
