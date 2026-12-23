using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Vhaldren.Gameplay.Visual;

namespace Vhaldren.EditorTools.Mundo
{
    /// <summary>
    /// Caminos vestidos: losas, braseros y faroles, pilares con estandarte, muretes,
    /// portales a la entrada de cada pueblo, carteles en los cruces y paredes de las gargantas.
    /// </summary>
    public static partial class MundoBuilder
    {
        private static readonly Color LuzFarol = new Color(1f, 0.66f, 0.32f);
        private static readonly Color LuzFuego = new Color(1f, 0.52f, 0.2f);
        private static readonly Color LuzCristal = new Color(0.45f, 0.72f, 1f);

        private static readonly List<Vector2> puestosLuz = new List<Vector2>();

        // ================================================================ luces
        /// <summary>Luz cálida con parpadeo; de día baja a <paramref name="parteDeDia"/> de su fuerza.</summary>
        private static Light LuzEn(Transform padre, Vector3 local, Color color, float alcance, float fuerza, Transform llama, float parteDeDia)
        {
            GameObject g = new GameObject("Luz");
            g.transform.SetParent(padre, false);
            g.transform.localPosition = local;
            Light l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = alcance;
            l.intensity = fuerza;
            l.shadows = LightShadows.None;
            g.AddComponent<LuzCalida>().Configurar(l, llama, fuerza, parteDeDia);
            return l;
        }

        private static GameObject Farol(Transform p, float x, float z, float yaw)
        {
            GameObject g = PonerEn(p, x, z, yaw, 1f, "farol_alto", "farol");
            if (g == null) return null;
            LuzEn(g.transform, new Vector3(0f, 3.15f, 0.25f), LuzFarol, 14f, 1.9f, null, 0.15f);
            Lejano(g, 0.018f);
            puestosLuz.Add(new Vector2(x, z));
            return g;
        }

        private static GameObject Brasero(Transform p, float x, float z, float yaw)
        {
            GameObject g = PonerEn(p, x, z, yaw, 1f, "brasero_piedra", "hoguera");
            if (g == null) return null;
            GameObject llama = K.Get("llama_grande");
            Transform fuego = null;
            if (llama != null)
            {
                fuego = ((GameObject)PrefabUtility.InstantiatePrefab(llama, g.transform)).transform;
                fuego.localPosition = new Vector3(0f, 1.72f, 0f);
                fuego.localScale *= 0.74f;
                Lejano(fuego.gameObject, 0.012f);
            }
            LuzEn(g.transform, new Vector3(0f, 2.5f, 0f), LuzFuego, 13f, 2.1f, fuego, 0.35f);
            Lejano(g, 0.018f);
            puestosLuz.Add(new Vector2(x, z));
            return g;
        }

        /// <summary>Deja de dibujar el objeto cuando ocupa menos de esa parte de la pantalla, y lo dibuja instanciado.</summary>
        private static void Lejano(GameObject g, float corte)
        {
            if (g == null || g.GetComponent<LODGroup>() != null) return;
            Renderer[] r = g.GetComponents<Renderer>();
            if (r.Length == 0) return;
            LODGroup l = g.AddComponent<LODGroup>();
            l.SetLODs(new[] { new LOD(corte, r) });
            l.RecalculateBounds();
            GameObjectUtility.SetStaticEditorFlags(g, GameObjectUtility.GetStaticEditorFlags(g) & ~StaticEditorFlags.BatchingStatic);
        }

        // ================================================================ recorrido
        private struct Paso3 { public Vector2 P, D; public float S; }

        private static List<Paso3> Recorrer(MundoTerreno.Linea c, float cada)
        {
            List<Paso3> l = new List<Paso3>();
            float s = 0f, falta = 0f;
            for (int i = 0; i < c.P.Length - 1; i++)
            {
                float len = Vector2.Distance(c.P[i], c.P[i + 1]);
                if (len < 1e-3f) continue;
                Vector2 d = (c.P[i + 1] - c.P[i]) / len;
                for (; falta <= len; falta += cada) l.Add(new Paso3 { P = c.P[i] + d * falta, D = d, S = s + falta });
                falta -= len;
                s += len;
            }
            return l;
        }

        private static float DistanciaPueblo(Vector2 p)
        {
            float best = float.MaxValue;
            foreach (LugarDiseno l in D.lugares)
                if (l.tipo == "poblado" || l.tipo == "puerto") best = Mathf.Min(best, Vector2.Distance(p, l.posicion.V));
            return best;
        }

        private static float YawDe(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;

        /// <summary>¿Cabe algo aquí? Ni en otro camino, ni en el agua o el borde de una garganta, ni en una ladera.</summary>
        private static bool Libre(Vector2 q, float camino, float rio, float pendiente)
        {
            if (Mathf.Abs(q.x) > T.Mitad - 25f || Mathf.Abs(q.y) > T.Mitad - 25f) return false;
            if (T.DistanciaCamino(q.x, q.y) < camino || T.DistanciaRio(q.x, q.y) < rio) return false;
            return AlturaRejilla(q.x, q.y) > T.Agua + 0.7f && Pendiente(q.x, q.y) < pendiente;
        }

        private static bool HayLuzCerca(Vector2 q, float r)
        {
            foreach (Vector2 p in puestosLuz) if ((p - q).sqrMagnitude < r * r) return true;
            return false;
        }

        // ================================================================ caminos
        private static void VestirCaminos()
        {
            Transform padre = Hijo(props, "Caminos y faroles");
            Transform suelo = Hijo(padre, "Losas"), luces = Hijo(padre, "Luces del camino"), muros = Hijo(padre, "Muretes y pilares");
            System.Random r = new System.Random(2112);
            string[] losas = { "losas_a", "losas_b", "losas_c" }, piedras = { "piedra_musgo_a", "piedra_musgo_b", "piedra_musgo_c" };
            float R(float a, float b) => a + (float)r.NextDouble() * (b - a);
            Vector2 ini = D.inicio.V;
            int nLosas = 0;

            Portales(muros);

            foreach (MundoTerreno.Linea c in T.Caminos)
            {
                float medio = Mathf.Max(3f, c.Anchura) * 0.5f;
                bool principal = c.Anchura >= 6f;
                float vueltaLosa = 0f;
                int turno = 0;
                List<Paso3> pasos = Recorrer(c, 1f);
                float largo = pasos.Count > 0 ? pasos[pasos.Count - 1].S : 0f;
                foreach (Paso3 k in pasos)
                {
                    Vector2 lado = new Vector2(k.D.y, -k.D.x);
                    float dPueblo = DistanciaPueblo(k.P), dIni = Vector2.Distance(k.P, ini);
                    float cerca = MundoGeo.Smooth(1f - (Mathf.Min(dPueblo, dIni) - 90f) / 130f);
                    bool cruce = DistanciaCruce(k.P) < 11f;

                    // losas irregulares: tupidas cerca de los pueblos, sueltas en el campo
                    if (k.S >= vueltaLosa && !cruce)
                    {
                        vueltaLosa = k.S + 2.9f;
                        float prob = principal ? 0.38f + 0.62f * cerca : 0.10f + 0.65f * cerca;
                        int cols = medio >= 3f ? 2 : 1;
                        for (int j = 0; j < cols; j++)
                        {
                            if (R(0f, 1f) > prob || Pendiente(k.P.x, k.P.y) > 20f) continue;
                            float o = cols == 1 ? R(-0.25f, 0.25f) : (j == 0 ? -1.45f : 1.45f) + R(-0.3f, 0.3f);
                            Vector2 q = k.P + lado * o + k.D * R(-0.4f, 0.4f);
                            GameObject g = PonerEn(suelo, q.x, q.y, YawDe(k.D) + r.Next(4) * 90f + R(-9f, 9f), R(0.86f, 1.02f), losas[r.Next(3)]);
                            if (g == null) continue;
                            Apoyar(g, q, 0.02f);
                            Lejano(g, 0.03f);
                            nLosas++;
                        }
                    }

                    int m = (int)k.S;
                    if (cruce) continue;

                    // braseros en pareja y faroles alternados
                    int ritmo = principal ? 17 : 24;
                    if (m % ritmo == 8 && dPueblo > 34f)
                    {
                        turno++;
                        bool pareja = principal && turno % 2 == 0;
                        for (int s = pareja ? -1 : (turno % 4 < 2 ? 1 : -1); s <= 1; s += 2)
                        {
                            Vector2 q = k.P + lado * s * (medio + 1.05f);
                            if (Libre(q, 0.55f, 9f, 22f) && !HayLuzCerca(q, pareja ? 4.5f : 9f))
                            {
                                if (pareja || !principal && turno % 3 == 0) Brasero(luces, q.x, q.y, YawDe(k.D));
                                else Farol(luces, q.x, q.y, YawDe(k.D));
                            }
                            if (!pareja) break;
                        }
                    }

                    // muretes bajos y pilares con estandarte
                    if (m % 7 == 3 && R(0f, 1f) < (principal ? 0.12f + 0.3f * cerca : 0.04f + 0.18f * cerca) && dPueblo > 44f)
                    {
                        float s = r.Next(2) == 0 ? -1f : 1f;
                        Vector2 q = k.P + lado * s * (medio + 2.3f);
                        if (Libre(q, 1.4f, 11f, 16f))
                        {
                            GameObject g = PonerEn(muros, q.x, q.y, YawDe(lado) + R(-5f, 5f), R(0.85f, 1.05f), "murete_musgo", "muro_ruina_a");
                            Lejano(g, 0.03f);
                        }
                    }
                    if (principal && m % 58 == 29 && dPueblo > 60f)
                        for (int s = -1; s <= 1; s += 2)
                        {
                            Vector2 q = k.P + lado * s * (medio + 1.5f);
                            if (Libre(q, 0.8f, 11f, 18f) && !HayLuzCerca(q, 3f)) Lejano(PonerEn(muros, q.x, q.y, YawDe(k.D) + (s > 0 ? 180f : 0f), R(0.95f, 1.1f), "pilar_camino", "columna"), 0.03f);
                        }

                    // piedras con musgo en la orilla
                    if (m % 5 == 1 && R(0f, 1f) < 0.30f + 0.25f * cerca)
                    {
                        float s = r.Next(2) == 0 ? -1f : 1f;
                        Vector2 q = k.P + lado * s * (medio + R(1.2f, 5f));
                        if (Libre(q, 0.9f, 7f, 28f) && T.DistanciaExplanada(q.x, q.y) > -14f && !HayLuzCerca(q, 1.8f))
                        {
                            float e = R(0.35f, 1.15f);
                            Lejano(Poner(muros, new Vector3(q.x, -10000f, q.y), R(0f, 360f), e, piedras[r.Next(3)]), 0.03f);
                        }
                    }
                }

                // cartel donde el camino nace o muere en otro
                foreach (Paso3 k in new[] { pasos[0], pasos[pasos.Count - 1] })
                {
                    if (largo < 60f || DistanciaPueblo(k.P) < 30f) continue;
                    Vector2 lado = new Vector2(k.D.y, -k.D.x);
                    foreach (float a in new[] { 4f, 6f, -4f, -6f })
                    {
                        Vector2 q = k.P + lado * (a + Mathf.Sign(a) * medio) + k.D * 3f;
                        if (!Libre(q, 0.8f, 9f, 20f) || HayLuzCerca(q, 6f)) continue;
                        GameObject g = PonerEn(luces, q.x, q.y, YawDe(k.D), 1f, "cartel_farol", "poste_senal");
                        if (g == null) break;
                        LuzEn(g.transform, new Vector3(-0.48f, 2.2f, 0f), LuzFarol, 9f, 1.5f, null, 0.15f);
                        Lejano(g, 0.018f);
                        puestosLuz.Add(q);
                        break;
                    }
                }
            }
            SenderoInicial(padre, r);
            Gargantas(Hijo(props, "Paredes de garganta"));
            Cristales();
            Debug.Log("[Vhaldren] Mapa: " + nLosas + " losas y " + puestosLuz.Count + " luces de camino y pueblo.");
        }

        private static float DistanciaCruce(Vector2 p)
        {
            float best = float.MaxValue;
            foreach (MundoTerreno.CruceRio c in T.Cruces) best = Mathf.Min(best, Vector2.Distance(p, c.C));
            return best;
        }

        /// <summary>Tumba el objeto sobre la pendiente del suelo.</summary>
        private static void Apoyar(GameObject g, Vector2 q, float sobre)
        {
            const float e = 1.3f;
            Vector3 n = new Vector3(AlturaRejilla(q.x - e, q.y) - AlturaRejilla(q.x + e, q.y), 2f * e, AlturaRejilla(q.x, q.y - e) - AlturaRejilla(q.x, q.y + e)).normalized;
            g.transform.rotation = Quaternion.FromToRotation(Vector3.up, n) * g.transform.rotation;
            g.transform.position = new Vector3(q.x, AlturaRejilla(q.x, q.y) + sobre, q.y);
        }

        // ================================================================ portales
        /// <summary>Un portal de piedra en cada entrada de pueblo y otro sobre el sendero donde empieza el juego.</summary>
        private static void Portales(Transform padre)
        {
            if (K.Get("puerta_luna") == null) return;
            Vector2 ini = D.inicio.V;
            foreach (MundoTerreno.Linea c in T.Caminos)
            {
                if (c.Anchura < 4.5f) continue;
                List<Paso3> l = Recorrer(c, 2f);
                foreach (LugarDiseno pueblo in D.lugares)
                {
                    if (pueblo.tipo != "poblado") continue;
                    for (int i = 1; i < l.Count; i++)
                    {
                        float a = Vector2.Distance(l[i - 1].P, pueblo.posicion.V), b = Vector2.Distance(l[i].P, pueblo.posicion.V);
                        if ((a - 50f) * (b - 50f) > 0f) continue;
                        Portal(padre, l[i], b < a ? 1f : -1f, 0.72f);
                    }
                }
                if (Vector2.Distance(l[0].P, ini) < 4f)
                    foreach (Paso3 k in l)
                        if (k.S >= 26f) { Portal(padre, k, 1f, 1f); break; }
            }
        }

        private static void Portal(Transform padre, Paso3 k, float sentido, float escala)
        {
            if (T.DistanciaRio(k.P.x, k.P.y) < 13f) return;
            foreach (Transform h in padre)
                if (h.name == "Portal" && Vector3.Distance(h.position, new Vector3(k.P.x, h.position.y, k.P.y)) < 14f) return;
            GameObject g = PonerEn(padre, k.P.x, k.P.y, YawDe(k.D * -sentido), escala, "puerta_luna");
            if (g == null) return;
            g.name = "Portal";
            Vector2 lado = new Vector2(k.D.y, -k.D.x);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 q = k.P - k.D * sentido * 3.4f + lado * s * 4.6f * Mathf.Max(0.85f, escala);
                if (T.DistanciaCamino(q.x, q.y) > 0.3f && !HayLuzCerca(q, 3f)) Brasero(padre, q.x, q.y, YawDe(k.D));
            }
        }

        // ================================================================ inicio
        /// <summary>Los primeros pasos: carreta rota, víveres, barricada y fuego que marcan por dónde seguir.</summary>
        private static void SenderoInicial(Transform padre, System.Random r)
        {
            MundoTerreno.Linea c = null;
            foreach (MundoTerreno.Linea l in T.Caminos)
                if (Vector2.Distance(l.P[0], D.inicio.V) < 4f) c = l;
            if (c == null) return;
            Transform p = Hijo(padre, "Sendero del despertar");
            List<Paso3> k = Recorrer(c, 1f);
            void Junto(int s, float lado, float yaw, float escala, float vuelco, params string[] m)
            {
                if (s >= k.Count) return;
                Vector2 q = k[s].P + new Vector2(k[s].D.y, -k[s].D.x) * lado;
                GameObject g = PonerEn(p, q.x, q.y, YawDe(k[s].D) + yaw, escala, m);
                if (g != null && vuelco != 0f) g.transform.rotation = g.transform.rotation * Quaternion.Euler(0f, 0f, vuelco);
            }
            foreach (int s in new[] { 4, 15 })
                for (int e = -1; e <= 1; e += 2)
                {
                    Vector2 q = k[s].P + new Vector2(k[s].D.y, -k[s].D.x) * (4.1f * e);
                    if (!HayLuzCerca(q, 3f)) Brasero(p, q.x, q.y, YawDe(k[s].D));
                }
            Junto(9, -6.4f, 82f, 1f, 0f, "murete_musgo"); Junto(9, 6.6f, 97f, 1f, 0f, "murete_musgo");
            Junto(19, 7.4f, 84f, 1.05f, 0f, "murete_musgo"); Junto(19, -7.2f, 98f, 0.95f, 0f, "murete_musgo");
            // Peñascos que cierran el paso a los lados del primer portal, como en la imagen meta.
            string[] pe = { "risco_musgo_a", "risco_musgo_b", "risco_musgo_c" };
            for (int e = -1; e <= 1; e += 2)
            {
                Junto(28, e * 11.5f, 180f + e * 8f, 0.62f, 0f, pe[e < 0 ? 0 : 1]);
                Junto(26, e * 17.5f, 180f + e * 28f, 0.66f, 0f, pe[e < 0 ? 1 : 0]);
                Junto(20, e * 21.5f, 180f + e * 62f, 0.55f, 0f, pe[2]);
                Junto(23, e * 9.2f, e * 40f, 1.5f, 0f, e < 0 ? "piedra_musgo_a" : "piedra_musgo_b");
                Junto(21, e * 12.4f, e * 130f, 1.9f, 0f, e < 0 ? "piedra_musgo_c" : "piedra_musgo_a");
            }
            Junto(40, 5.6f, 35f, 1f, 14f, "carreta");
            Junto(43, 5f, 20f, 1f, 0f, "caja"); Junto(44, 6.3f, 70f, 0.8f, 0f, "caja"); Junto(42, 7.4f, 5f, 1f, 0f, "barril"); Junto(38, 4.4f, 0f, 0.9f, 84f, "barril");
            Junto(52, -5.8f, 90f, 1f, 0f, "empalizada", "valla"); Junto(56, -5.4f, 72f, 1f, 0f, "empalizada", "valla");
            Junto(47, -5f, 0f, 1f, 0f, "cartel_farol");
            Vector2 f = k[Math.Min(47, k.Count - 1)].P + new Vector2(k[47].D.y, -k[47].D.x) * -5f;
            LuzEn(p, Suelo(f.x, f.y) + Vector3.up * 2.4f, LuzFarol, 11f, 1.8f, null, 0.15f);
        }

        // ================================================================ gargantas
        /// <summary>Paredes de roca con musgo a los dos lados del agua donde el río va hondo.</summary>
        private static void Gargantas(Transform padre)
        {
            string[] m = { "risco_musgo_a", "risco_musgo_b", "risco_musgo_c" };
            float[] alto = { 11f, 14f, 7.5f }, fondo = { 8f, 7f, 8f };
            if (K.Get(m[0]) == null) return;
            System.Random r = new System.Random(505);
            int n = 0;
            foreach (MundoTerreno.Linea rio in T.Rios)
            {
                float medio = Mathf.Max(4f, rio.Anchura) * 0.5f;
                List<Paso3> l = Recorrer(rio, 1f);
                for (int s = -1; s <= 1; s += 2)
                    for (int i = 4 + (s + 1) * 2; i < l.Count - 4; i += 7 + r.Next(5))
                    {
                        Paso3 k = l[i];
                        Vector2 fuera = new Vector2(k.D.y, -k.D.x) * s;
                        if (DistanciaCruce(k.P) < 12f) continue;
                        Vector2 pie = k.P + fuera * (medio + 1f), arriba = k.P + fuera * (medio + 8f);
                        float hPie = AlturaRejilla(pie.x, pie.y), hArriba = AlturaRejilla(arriba.x, arriba.y), salto = hArriba - hPie;
                        if (salto < 4f) continue;
                        int j = salto > 8f ? r.Next(2) : r.Next(3);
                        float e = 0.8f + (float)r.NextDouble() * 0.3f;
                        Vector2 q = k.P + fuera * (medio + 2.6f + fondo[j] * e * 0.42f);
                        if (T.DistanciaCamino(q.x, q.y) < 5f) continue;
                        GameObject g = PonerEn(padre, q.x, q.y, YawDe(fuera * -1f) + (float)(r.NextDouble() * 24 - 12), e, m[j]);
                        if (g == null) continue;
                        // la cresta asoma apenas sobre el llano: arriba se camina, abajo corre el agua
                        g.transform.position = new Vector3(q.x, hArriba + 0.35f - alto[j] * e, q.y);
                        n++;
                    }
            }
            Debug.Log("[Vhaldren] Mapa: " + n + " riscos de garganta.");
        }

        /// <summary>Cristales encendidos en el Valle de Cristal.</summary>
        private static void Cristales()
        {
            foreach (RegionDiseno g in D.regiones)
            {
                if (g.bioma != "cristal") continue;
                Transform p = Hijo(props, "Cristales de luna");
                System.Random r = new System.Random(808);
                for (int i = 0, n = 0; i < 400 && n < 26; i++)
                {
                    float a = (float)r.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)r.NextDouble()) * g.radio * 0.95f;
                    Vector2 q = g.centro.V + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                    if (!Libre(q, 3f, 8f, 26f) || HayLuzCerca(q, 13f)) continue;
                    GameObject c = PonerEn(p, q.x, q.y, a * 57f, 1.2f + (float)r.NextDouble() * 1.3f, "cristal_lunar", "cristales");
                    if (c == null) return;
                    LuzEn(c.transform, Vector3.up * 1.3f, LuzCristal, 11f, 1.5f, null, 0.3f);
                    puestosLuz.Add(q);
                    n++;
                }
            }
        }

        // ================================================================ pueblos
        /// <summary>Plaza empedrada, faroles en dos anillos y uno junto a cada casa.</summary>
        private static void IluminarPueblo(Transform p, Vector3 c, System.Random r)
        {
            string[] losas = { "losas_a", "losas_b", "losas_c" };
            for (float x = -10.5f; x <= 10.5f; x += 3f)
                for (float z = -10.5f; z <= 10.5f; z += 3f)
                {
                    float d = Mathf.Sqrt(x * x + z * z);
                    if (d < 1.6f || d > 11.5f || r.NextDouble() < 0.6) continue;
                    Vector2 q = new Vector2(c.x + x + (float)r.NextDouble() * 0.4f, c.z + z + (float)r.NextDouble() * 0.4f);
                    GameObject g = PonerEn(p, q.x, q.y, r.Next(4) * 90f + (float)r.NextDouble() * 12f, 0.95f, losas[r.Next(3)]);
                    if (g == null) return;
                    Apoyar(g, q, 0.02f);
                    Lejano(g, 0.03f);
                }
            float a0 = 0.4f;
            for (int i = 0; i < 4; i++)
            {
                float a = a0 + i * Mathf.PI * 0.5f;
                Vector2 q = new Vector2(c.x + Mathf.Cos(a) * 8.5f, c.z + Mathf.Sin(a) * 8.5f);
                Brasero(p, q.x, q.y, 0f);
            }
            for (int i = 0; i < 9; i++)
            {
                float a = a0 + i * Mathf.PI * 2f / 9f;
                Vector2 q = new Vector2(c.x + Mathf.Cos(a) * 16f, c.z + Mathf.Sin(a) * 16f);
                if (T.DistanciaCamino(q.x, q.y) > 0.6f) Farol(p, q.x, q.y, YawDe(new Vector2(c.x, c.z) - q));
            }
            for (int i = 0; i < 12; i++)
            {
                float a = a0 + 0.2f + i * Mathf.PI * 2f / 12f;
                Vector2 q = new Vector2(c.x + Mathf.Cos(a) * 37f, c.z + Mathf.Sin(a) * 37f);
                if (Libre(q, 0.8f, 9f, 24f) && !HayLuzCerca(q, 6f)) Farol(p, q.x, q.y, YawDe(new Vector2(c.x, c.z) - q));
            }
        }

        /// <summary>Farol de pared junto a la puerta de una casa, del lado que mira a la plaza.</summary>
        private static void FarolDeCasa(Transform p, Vector3 casa, Vector3 plaza, float distancia)
        {
            Vector3 d = (plaza - casa); d.y = 0f; d = d.normalized;
            Vector3 lado = new Vector3(d.z, 0f, -d.x);
            Vector3 q = casa + d * distancia + lado * 2.4f;
            if (T.DistanciaCamino(q.x, q.z) > 0.6f && !HayLuzCerca(new Vector2(q.x, q.z), 5f)) Farol(p, q.x, q.z, Yaw(casa, plaza));
        }
    }
}
