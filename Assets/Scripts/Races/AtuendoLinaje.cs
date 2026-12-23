using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vhaldren.Gameplay.Races
{
    /// <summary>
    /// Cuerpo propio de cada linaje. Lee Resources/Personajes/&lt;linaje&gt;.bytes (lo genera
    /// Tools/Blender/personajes.py) y lo pega al esqueleto que ya anima al jugador, así conserva
    /// carrera, ataques, esquiva y armas. Solo visual: no toca colisiones ni combate.
    /// Si algo no calza, deja a la vista el modelo de siempre.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AtuendoLinaje : MonoBehaviour
    {
        public const string NombreCuerpo = "Linaje_Cuerpo";
        private const int Firma = 0x31504856;   // "VHP1"
        private static readonly Dictionary<string, Molde> moldes = new Dictionary<string, Molde>();
        private static Material material;

        private SkinnedMeshRenderer cuerpo;
        private Mesh malla;
        private readonly List<Renderer> ocultos = new List<Renderer>();

        private sealed class Molde
        {
            public string[] Huesos;
            public Vector3[] Reposo, Vertices, Normales;
            public Color[] Colores;
            public Vector4[] Datos;
            public BoneWeight[] Pesos;
            public int[] Indices;
        }

        public static string Archivo(RaceId id)
        {
            switch (id)
            {
                case RaceId.Human: return "humano";
                case RaceId.Arcanist: return "magia";
                case RaceId.Vampire: return "vampiro";
                case RaceId.Werewolf: return "licantropo";
                case RaceId.Undead: return "nomuerto";
                case RaceId.HalfDemon: return "semidemonio";
                case RaceId.HalfCelestial: return "semicelestial";
                case RaceId.Hybrid: return "hibrido";
                default: return "lucifer";
            }
        }

        /// <summary>Le pone al jugador el cuerpo de su linaje, quitando el anterior.</summary>
        public static void Vestir(GameObject jugador, RaceId id)
        {
            if (!Application.isPlaying || jugador == null)
                return;
            AtuendoLinaje a = jugador.GetComponent<AtuendoLinaje>();
            if (a == null)
                a = jugador.AddComponent<AtuendoLinaje>();
            a.Quitar();
            try
            {
                if (!a.Poner(Archivo(id)))
                    a.Quitar();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Linaje " + id + ": se deja el modelo base. " + e.Message, jugador);
                a.Quitar();
            }
        }

        private void OnDestroy()
        {
            Quitar();
        }

        private void Quitar()
        {
            foreach (Renderer r in ocultos)
                if (r != null)
                    r.forceRenderingOff = false;
            ocultos.Clear();
            if (cuerpo != null)
                Destroy(cuerpo.gameObject);
            if (malla != null)
                Destroy(malla);
            cuerpo = null;
            malla = null;
        }

        private bool Poner(string archivo)
        {
            Molde m = Cargar(archivo);
            if (m == null)
                return false;

            // El cuerpo base (Rogue_*) da los huesos y su pose de reposo.
            SkinnedMeshRenderer torso = null;
            var huesos = new Dictionary<string, Transform>();
            var bind = new Dictionary<string, Matrix4x4>();
            foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.sharedMesh == null || !r.name.StartsWith("Rogue_", StringComparison.Ordinal))
                    continue;
                bool cabeza = r.name.Contains("Head");
                Transform[] b = r.bones;
                Matrix4x4[] p = r.sharedMesh.bindposes;
                for (int i = 0; i < b.Length && i < p.Length; i++)
                {
                    if (b[i] == null)
                        continue;
                    huesos[b[i].name] = b[i];
                    if (!cabeza)            // la cabeza viene en otro espacio de malla
                        bind[b[i].name] = p[i];
                }
                if (r.name.Contains("Body"))
                    torso = r;
            }
            if (torso == null || !bind.ContainsKey("hips") || !bind.ContainsKey("chest") ||
                !bind.ContainsKey("upperarm.l") || !bind.ContainsKey("upperarm.r"))
                return Falla(archivo, "no encontré el esqueleto base");

            // Paso de las medidas del modelo a las de la malla base, sacado de los huesos en reposo.
            Vector3 cadera = Origen(bind["hips"]);
            Vector3 arriba = (Origen(bind["chest"]) - cadera) / (Reposo(m, "chest").z - Reposo(m, "hips").z);
            Vector3 lado = (Origen(bind["upperarm.l"]) - Origen(bind["upperarm.r"])) / (2f * Reposo(m, "upperarm.l").x);
            float escala = arriba.magnitude;
            if (escala < 1e-5f || Mathf.Abs(lado.magnitude / escala - 1f) > 0.05f)
                return Falla(archivo, "las medidas del esqueleto no calzan");
            Vector3 atras = -Vector3.Cross(arriba, lado) / escala;
            Vector3 centro = cadera - arriba * Reposo(m, "hips").z;

            int n = m.Vertices.Length;
            var v = new Vector3[n];
            var no = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 q = m.Vertices[i], w = m.Normales[i];
                v[i] = centro + lado * q.x + atras * q.y + arriba * q.z;
                no[i] = (lado * w.x + atras * w.y + arriba * w.z).normalized;
            }

            var listaHuesos = new Transform[m.Huesos.Length];
            var listaBind = new Matrix4x4[m.Huesos.Length];
            for (int i = 0; i < m.Huesos.Length; i++)
            {
                string h = m.Huesos[i];
                if (!huesos.TryGetValue(h, out listaHuesos[i]) && !Buscar(torso, h, out listaHuesos[i]))
                    return Falla(archivo, "falta el hueso " + h);
                if (bind.TryGetValue(h, out Matrix4x4 b))
                    listaBind[i] = b;
                else if (h == "head")
                {
                    // Cabeza y pecho reposan con la misma orientación: basta correr el origen.
                    Vector3 c = m.Reposo[i];
                    Vector3 enPecho = bind["chest"].MultiplyPoint3x4(centro + lado * c.x + atras * c.y + arriba * c.z);
                    listaBind[i] = Matrix4x4.Translate(-enPecho) * bind["chest"];
                }
                else
                    return Falla(archivo, "falta la pose de " + h);
            }

            Material mat = MaterialPersonaje();
            if (mat == null)
                return Falla(archivo, "falta el shader Vhaldren/Personaje");
            malla = new Mesh { name = "Linaje " + archivo };
            malla.vertices = v;
            malla.normals = no;
            malla.colors = m.Colores;
            malla.SetUVs(0, new List<Vector4>(m.Datos));
            malla.boneWeights = m.Pesos;
            malla.bindposes = listaBind;
            malla.triangles = m.Indices;
            malla.RecalculateBounds();

            var go = new GameObject(NombreCuerpo);
            go.layer = torso.gameObject.layer;
            go.transform.SetParent(torso.transform.parent, false);
            go.transform.localPosition = torso.transform.localPosition;
            go.transform.localRotation = torso.transform.localRotation;
            go.transform.localScale = torso.transform.localScale;
            cuerpo = go.AddComponent<SkinnedMeshRenderer>();
            cuerpo.sharedMesh = malla;
            cuerpo.bones = listaHuesos;
            cuerpo.sharedMaterial = mat;
            Bounds caja = malla.bounds;
            caja.Expand(caja.size.magnitude * 0.5f);
            cuerpo.localBounds = caja;

            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("Rogue_", StringComparison.Ordinal))
                {
                    r.forceRenderingOff = true;
                    ocultos.Add(r);
                }
            return true;
        }

        private bool Falla(string archivo, string porque)
        {
            Debug.LogWarning("Linaje " + archivo + ": " + porque + "; se deja el modelo base.", this);
            return false;
        }

        private static Vector3 Origen(Matrix4x4 bindpose)
        {
            return bindpose.inverse.MultiplyPoint3x4(Vector3.zero);
        }

        private static Vector3 Reposo(Molde m, string hueso)
        {
            return m.Reposo[Array.IndexOf(m.Huesos, hueso)];
        }

        private static bool Buscar(SkinnedMeshRenderer torso, string nombre, out Transform hueso)
        {
            hueso = null;
            Transform raiz = torso.transform.parent != null ? torso.transform.parent : torso.transform;
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                if (t.name == nombre)
                {
                    hueso = t;
                    return true;
                }
            return false;
        }

        private static Material MaterialPersonaje()
        {
            if (material == null)
            {
                Shader s = Resources.Load<Shader>("Visual/VhaldrenPersonaje");
                if (s != null)
                    material = new Material(s) { name = "Linaje" };
            }
            return material;
        }

        private static Molde Cargar(string archivo)
        {
            if (moldes.TryGetValue(archivo, out Molde listo))
                return listo;
            TextAsset t = Resources.Load<TextAsset>("Personajes/" + archivo);
            if (t == null)
                return null;
            byte[] d = t.bytes;
            if (d.Length < 16 || BitConverter.ToInt32(d, 0) != Firma)
                return null;
            int nh = BitConverter.ToInt32(d, 4), nv = BitConverter.ToInt32(d, 8), ni = BitConverter.ToInt32(d, 12), p = 16;
            var m = new Molde
            {
                Huesos = new string[nh], Reposo = new Vector3[nh], Vertices = new Vector3[nv], Normales = new Vector3[nv],
                Colores = new Color[nv], Datos = new Vector4[nv], Pesos = new BoneWeight[nv], Indices = new int[ni]
            };
            for (int i = 0; i < nh; i++, p += 28)
            {
                m.Huesos[i] = System.Text.Encoding.ASCII.GetString(d, p, 16).TrimEnd('\0');
                m.Reposo[i] = new Vector3(BitConverter.ToSingle(d, p + 16), BitConverter.ToSingle(d, p + 20), BitConverter.ToSingle(d, p + 24));
            }
            var f = new float[nv * 16];
            Buffer.BlockCopy(d, p, f, 0, f.Length * 4);
            Buffer.BlockCopy(d, p + f.Length * 4, m.Indices, 0, ni * 4);
            // Unity mira las caras en el sentido del reloj; el archivo viene al revés.
            for (int i = 0; i + 2 < ni; i += 3)
            {
                int c = m.Indices[i + 1];
                m.Indices[i + 1] = m.Indices[i + 2];
                m.Indices[i + 2] = c;
            }
            for (int i = 0, k = 0; i < nv; i++, k += 16)
            {
                m.Vertices[i] = new Vector3(f[k], f[k + 1], f[k + 2]);
                m.Normales[i] = new Vector3(f[k + 3], f[k + 4], f[k + 5]);
                m.Colores[i] = new Color(f[k + 6], f[k + 7], f[k + 8], 1f);
                m.Datos[i] = new Vector4(f[k + 9], f[k + 10], f[k + 11], f[k + 12]);
                float w = Mathf.Clamp01(f[k + 15]);
                bool a = w >= 0.5f;     // Unity espera primero el peso mayor
                m.Pesos[i] = new BoneWeight
                {
                    boneIndex0 = (int)(a ? f[k + 13] : f[k + 14]), weight0 = a ? w : 1f - w,
                    boneIndex1 = (int)(a ? f[k + 14] : f[k + 13]), weight1 = a ? 1f - w : w
                };
            }
            moldes[archivo] = m;
            return m;
        }
    }
}
