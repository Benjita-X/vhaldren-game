using UnityEngine;

namespace Vhaldren.Gameplay.World
{
    /// <summary>
    /// Ciclo de dia y noche: un dia completo dura 20 minutos reales. De noche los
    /// enemigos pegan un 15 % mas y su esencia sale con +15 de calidad; cada cuarta
    /// noche sale la Luna carmesi (+30 % de daño enemigo, +30 de calidad).
    /// Mueve la luz direccional y la luz ambiente; restaura la escena al desactivarse.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DayNightCycle : MonoBehaviour
    {
        public const float DaySeconds = 1200f;
        public const float StartHour = 8f;
        public const float NightStart = 21f;
        public const float NightEnd = 5.5f;
        public const int CrimsonEvery = 4;

        private static DayNightCycle active;

        private float elapsed;
        private Light sun;
        private float sunIntensity;
        private Color sunColor;
        private Quaternion sunRotation;
        private Color ambient;
        private Color ambientSky;
        private Color ambientEquator;
        private Color ambientGround;
        private bool captured;

        public static DayNightCycle Active => active;
        public float Hour => HourAt(elapsed);
        public int Day => DayAt(elapsed);
        public bool IsNight => IsNightHour(Hour);
        public bool IsCrimsonMoon => IsNight && IsCrimsonNight(elapsed);

        /// <summary>Multiplicador del daño enemigo segun la hora (1 de dia).</summary>
        public static float EnemyDamageMultiplier =>
            active == null || !active.IsNight ? 1f : active.IsCrimsonMoon ? 1.3f : 1.15f;

        /// <summary>Calidad extra de la esencia absorbida segun la hora.</summary>
        public static int EssenceQualityBonus =>
            active == null || !active.IsNight ? 0 : active.IsCrimsonMoon ? 30 : 15;

        /// <summary>1 a pleno dia, 0 de noche cerrada. Sin ciclo activo es de dia.</summary>
        public static float Daylight => active == null ? 1f : DaylightAt(active.Hour);

        public static float DaylightAt(float hour) =>
            Mathf.Clamp01(Mathf.Cos((hour - 13f) / 24f * Mathf.PI * 2f) * 0.85f + 0.5f);

        /// <summary>Segundos que hay que adelantar el reloj para que el primer dia marque esa hora.</summary>
        public static float SecondsForFirstDayHour(float hour) =>
            Mathf.Repeat(hour - StartHour, 24f) / 24f * DaySeconds;

        public static float HourAt(float seconds) =>
            Mathf.Repeat(StartHour + Mathf.Max(0f, seconds) / DaySeconds * 24f, 24f);

        public static int DayAt(float seconds) =>
            1 + Mathf.FloorToInt((StartHour + Mathf.Max(0f, seconds) / DaySeconds * 24f) / 24f);

        public static bool IsNightHour(float hour) => hour >= NightStart || hour < NightEnd;

        /// <summary>La noche que empieza el dia N pertenece a la Luna carmesi si N es multiplo de 4.</summary>
        public static bool IsCrimsonNight(float seconds)
        {
            float hour = HourAt(seconds);
            int day = DayAt(seconds);
            int nightOfDay = hour < NightEnd ? day - 1 : day;
            return nightOfDay > 0 && nightOfDay % CrimsonEvery == 0;
        }

        public void SetElapsed(float seconds) => elapsed = Mathf.Max(0f, seconds);

        public string Clock
        {
            get
            {
                float hour = Hour;
                int h = Mathf.FloorToInt(hour);
                int m = Mathf.FloorToInt((hour - h) * 60f);
                string phase = IsCrimsonMoon ? "LUNA CARMESÍ" : IsNight ? "noche" : "día";
                return "Día " + Day + " · " + h.ToString("00") + ":" + m.ToString("00") + " " + phase;
            }
        }

        private void OnEnable()
        {
            active = this;
            Capture();
        }

        private void OnDisable()
        {
            if (active == this)
                active = null;
            if (captured && sun != null)
            {
                sun.intensity = sunIntensity;
                sun.color = sunColor;
                sun.transform.rotation = sunRotation;
            }
            if (captured)
            {
                RenderSettings.ambientLight = ambient;
                RenderSettings.ambientSkyColor = ambientSky;
                RenderSettings.ambientEquatorColor = ambientEquator;
                RenderSettings.ambientGroundColor = ambientGround;
            }
        }

        private void Capture()
        {
            if (captured)
                return;
            sun = RenderSettings.sun;
            if (sun == null)
                foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.type == LightType.Directional)
                    {
                        sun = light;
                        break;
                    }
            if (sun != null)
            {
                sunIntensity = sun.intensity;
                sunColor = sun.color;
                sunRotation = sun.transform.rotation;
            }
            ambient = RenderSettings.ambientLight;
            ambientSky = RenderSettings.ambientSkyColor;
            ambientEquator = RenderSettings.ambientEquatorColor;
            ambientGround = RenderSettings.ambientGroundColor;
            captured = true;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            ApplyLighting();
        }

        private void ApplyLighting()
        {
            float hour = Hour;
            float daylight = DaylightAt(hour);
            bool crimson = IsCrimsonMoon;
            // Noche de luna: azul profundo pero legible; el calor lo ponen faroles y braseros.
            Color night = crimson ? new Color(0.95f, 0.36f, 0.38f) : new Color(0.50f, 0.68f, 1.00f);
            if (sun != null)
            {
                sun.intensity = Mathf.Lerp(0.62f, sunIntensity, daylight);
                sun.color = Color.Lerp(night, sunColor, daylight);
                // La luna queda al fondo del encuadre: recorta siluetas y deja ver el relieve.
                float progress = Mathf.Repeat(hour - NightStart, 24f) / Mathf.Repeat(NightEnd - NightStart, 24f);
                Quaternion moon = Quaternion.Euler(42f, Mathf.Lerp(128f, 205f, Mathf.Clamp01(progress)), 0f);
                Quaternion day = Quaternion.Euler(60f, hour / 24f * 360f, 0f);
                sun.transform.rotation = Quaternion.Slerp(moon, day, Mathf.SmoothStep(0f, 1f, daylight));
            }
            Color sky = crimson ? new Color(0.36f, 0.17f, 0.24f) : new Color(0.20f, 0.29f, 0.45f);
            Color equator = crimson ? new Color(0.25f, 0.13f, 0.17f) : new Color(0.14f, 0.21f, 0.30f);
            Color ground = crimson ? new Color(0.12f, 0.07f, 0.08f) : new Color(0.07f, 0.10f, 0.12f);
            if (RenderSettings.ambientMode == UnityEngine.Rendering.AmbientMode.Trilight)
            {
                RenderSettings.ambientSkyColor = Color.Lerp(sky, ambientSky, daylight);
                RenderSettings.ambientEquatorColor = Color.Lerp(equator, ambientEquator, daylight);
                RenderSettings.ambientGroundColor = Color.Lerp(ground, ambientGround, daylight);
            }
            else
                RenderSettings.ambientLight = Color.Lerp(sky, ambient, daylight);
        }
    }
}
