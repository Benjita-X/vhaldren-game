using System.Collections.Generic;
using UnityEngine;

namespace Vhaldren.Gameplay.Combat
{
    /// <summary>
    /// Regla de combate de Vhaldren: se apunta en el plano del suelo (XZ), como se ve
    /// desde la camara elevada, y la altura se resuelve sola. Un enemigo que queda en la
    /// linea de tiro vista desde arriba, dentro de <c>verticalReach</c> metros por encima
    /// o por debajo, y que se ve en linea recta desde el disparo, es el objetivo aunque
    /// este en un relieve distinto. Sin linea recta (un suelo, un muro alto en medio)
    /// no hay objetivo: no se dispara a traves de la geometria.
    /// Ver docs/012-RELIEVE-Y-COMBATE-EN-PLANO.md.
    /// </summary>
    public static class CombatPlane
    {
        /// <summary>Diferencia de altura que el apuntado corrige por defecto (m).</summary>
        public const float DefaultVerticalReach = 4.5f;

        private const int Capacity = 32;
        private static readonly RaycastHit[] SweepHits = new RaycastHit[Capacity];
        private static readonly RaycastHit[] LineHits = new RaycastHit[Capacity];
        private static readonly List<RaycastHit> Candidates = new List<RaycastHit>(Capacity);
        private static readonly System.Comparison<RaycastHit> ByDistance =
            (a, b) => a.distance.CompareTo(b.distance);

        /// <summary>Objetivo encontrado en la linea de tiro.</summary>
        public struct Target
        {
            public CombatHealth Health;
            public Collider Collider;
            /// <summary>Punto del eje del objetivo al que apuntar (altura corregida).</summary>
            public Vector3 AimPoint;
            /// <summary>Distancia en planta desde el origen hasta tocar al objetivo.</summary>
            public float PlanarDistance;
        }

        /// <summary>Componente horizontal normalizada de <paramref name="to"/> - <paramref name="from"/>.</summary>
        public static bool TryPlanarDirection(Vector3 from, Vector3 to, out Vector3 direction)
        {
            direction = to - from;
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.0001f || !IsFinite(direction))
            {
                direction = Vector3.zero;
                return false;
            }
            direction.Normalize();
            return true;
        }

        public static Vector3 PlanarDirection(Vector3 from, Vector3 to, Vector3 fallback)
        {
            if (TryPlanarDirection(from, to, out Vector3 direction))
                return direction;
            fallback.y = 0f;
            return fallback.sqrMagnitude > 0.0001f ? fallback.normalized : Vector3.forward;
        }

        /// <summary>
        /// Busca el objetivo vivo mas cercano cuya planta cruza la linea de tiro y que se
        /// ve en linea recta desde <paramref name="origin"/>. Ignora al dueno, al propio
        /// proyectil y a los objetivos derrotados.
        /// </summary>
        public static bool TryFindTarget(Vector3 origin, Vector3 planarDirection, float range,
            float radius, float verticalReach, LayerMask layers, Transform owner, Transform self,
            out Target target)
        {
            target = default;
            if (!IsFinite(origin) || range <= 0f || !IsFinite(range))
                return false;
            planarDirection.y = 0f;
            if (planarDirection.sqrMagnitude <= 0.0001f)
                return false;
            planarDirection.Normalize();
            radius = Mathf.Max(0.01f, IsFinite(radius) ? radius : 0.1f);
            float reach = Mathf.Max(radius, IsFinite(verticalReach) ? verticalReach : DefaultVerticalReach);

            // Capsula vertical que barre la linea de tiro: cubre el relieve de arriba y abajo.
            Vector3 bottom = origin + Vector3.down * (reach - radius);
            Vector3 top = origin + Vector3.up * (reach - radius);
            int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, planarDirection,
                SweepHits, range, layers, QueryTriggerInteraction.Ignore);
            RaycastHit[] hits = SweepHits;
            if (count == hits.Length)
            {
                hits = Physics.CapsuleCastAll(bottom, top, radius, planarDirection, range,
                    layers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }

            Candidates.Clear();
            for (int i = 0; i < count; i++)
            {
                Collider candidate = hits[i].collider;
                if (candidate == null || IsIgnored(candidate.transform, owner, self))
                    continue;
                CombatHealth health = candidate.GetComponentInParent<CombatHealth>();
                if (health == null || health.IsDefeated || IsIgnored(health.transform, owner, self))
                    continue;
                Candidates.Add(hits[i]);
            }
            if (Candidates.Count == 0)
                return false;
            Candidates.Sort(ByDistance);

            foreach (RaycastHit hit in Candidates)
            {
                Collider candidate = hit.collider;
                CombatHealth health = candidate.GetComponentInParent<CombatHealth>();
                Vector3 aim = TargetPoint(candidate.bounds, origin.y);
                if (!IsLineClear(origin, aim, layers, owner, self, health.transform))
                    continue;
                target = new Target
                {
                    Health = health,
                    Collider = candidate,
                    AimPoint = aim,
                    PlanarDistance = hit.distance
                };
                return true;
            }
            return false;
        }

        /// <summary>
        /// Linea recta sin geometria entre dos puntos. No cuentan el dueno, el propio
        /// proyectil, el objetivo ni los volumenes de disparo (triggers).
        /// </summary>
        public static bool IsLineClear(Vector3 from, Vector3 to, LayerMask layers,
            Transform owner, Transform self, Transform target)
        {
            Vector3 ray = to - from;
            float distance = ray.magnitude;
            if (distance <= 0.001f)
                return true;
            int count = Physics.RaycastNonAlloc(from, ray / distance, LineHits, distance,
                layers, QueryTriggerInteraction.Ignore);
            RaycastHit[] hits = LineHits;
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(from, ray / distance, distance, layers,
                    QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            for (int i = 0; i < count; i++)
            {
                Collider c = hits[i].collider;
                if (c == null || IsIgnored(c.transform, owner, self) ||
                    target != null && (c.transform == target || c.transform.IsChildOf(target)))
                    continue;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Punto del eje vertical del objetivo al que se apunta. A la misma altura el tiro
        /// sigue horizontal; con desnivel (por arriba o por abajo) apunta a la parte alta
        /// del cuerpo, que es la que asoma sobre bordes y escalones.
        /// </summary>
        public static Vector3 TargetPoint(Bounds bounds, float shooterHeight)
        {
            float inset = Mathf.Min(0.3f, bounds.size.y * 0.25f);
            float low = bounds.min.y + inset;
            float high = Mathf.Max(low, bounds.max.y - inset);
            float y = shooterHeight >= low && shooterHeight <= high ? shooterHeight : high;
            return new Vector3(bounds.center.x, y, bounds.center.z);
        }

        private static bool IsIgnored(Transform t, Transform owner, Transform self) =>
            owner != null && (t == owner || t.IsChildOf(owner)) ||
            self != null && (t == self || t.IsChildOf(self));

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsFinite(Vector3 value) =>
            IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
    }
}
