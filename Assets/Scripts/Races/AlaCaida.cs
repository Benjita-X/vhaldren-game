using System;
using UnityEngine;

namespace Vhaldren.Gameplay.Races
{
    /// <summary>
    /// Un ala de Lucifer que se pliega de verdad: cada vértice trae dos poses (plegada contra
    /// la espalda y abierta) y aquí se mezclan. El archivo guarda la izquierda; la derecha es
    /// su espejo y empieza con plumas rotas que crecen al recuperar poder. Lo genera
    /// <c>Tools/Blender/personajes.py</c>. Solo visual.
    /// </summary>
    public sealed class AlaCaida : MonoBehaviour
    {
        public const string Ruta = "Personajes/alas_lucifer";
        private const int Firma = 0x31414856;   // "VHA1"
        private const int Datos = 23;           // pose y normal ×2, color, brasa, raíz ×2, rota

        private static float[] datos;
        private static int[] indices;

        private Mesh malla;
        private Vector3[] vertices, normales;
        private bool derecha;
        private float puestaApertura = -1f, puestaEntereza = -1f;

        /// <summary>Crea un ala bajo <paramref name="padre"/>; null si falta el archivo o el shader.</summary>
        public static AlaCaida Crear(Transform padre, string nombre, bool esDerecha)
        {
            Shader s = Resources.Load<Shader>("Visual/VhaldrenPersonaje");
            if (s == null || !Leer())
                return null;
            var go = new GameObject(nombre);
            go.transform.SetParent(padre, false);
            go.transform.localPosition = new Vector3(esDerecha ? 0.07f : -0.07f, 0.04f, 0f);
            AlaCaida ala = go.AddComponent<AlaCaida>();
            ala.derecha = esDerecha;
            ala.Armar(new Material(s) { name = "Ala" });
            return ala;
        }

        private void Armar(Material material)
        {
            int n = datos.Length / Datos;
            vertices = new Vector3[n];
            normales = new Vector3[n];
            var colores = new Color[n];
            var extra = new System.Collections.Generic.List<Vector4>(n);
            for (int i = 0, k = 0; i < n; i++, k += Datos)
            {
                colores[i] = new Color(datos[k + 12], datos[k + 13], datos[k + 14], 1f);
                extra.Add(new Vector4(datos[k + 15], 0f, 0f, 0.35f));   // brasa, sin viento, ni metal, algo de brillo
            }
            malla = new Mesh { name = name };
            malla.MarkDynamic();
            Mezclar(0f, 0.2f);
            malla.colors = colores;
            malla.SetUVs(0, extra);
            // El archivo ya cierra las caras como Unity; al espejar el ala derecha hay que darlas vuelta.
            var t = (int[])indices.Clone();
            if (derecha)
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    int c = t[i + 1];
                    t[i + 1] = t[i + 2];
                    t[i + 2] = c;
                }
            malla.triangles = t;
            malla.bounds = new Bounds(Vector3.zero, Vector3.one * 5f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = malla;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>0 = plegada, 1 = abierta. <paramref name="entereza"/> alarga las plumas rotas.</summary>
        public void Poner(float apertura, float entereza)
        {
            apertura = Mathf.Clamp01(apertura);
            entereza = derecha ? Mathf.Clamp01(entereza) : 1f;
            if (Mathf.Abs(apertura - puestaApertura) < 0.002f && Mathf.Abs(entereza - puestaEntereza) < 0.01f)
                return;
            Mezclar(apertura, entereza);
        }

        private void Mezclar(float a, float entereza)
        {
            puestaApertura = a;
            puestaEntereza = entereza;
            float o = Mathf.SmoothStep(0f, 1f, a), lado = derecha ? -1f : 1f, largo = Mathf.Lerp(0.3f, 1f, derecha ? entereza : 1f);
            for (int i = 0, k = 0; i < vertices.Length; i++, k += Datos)
            {
                Vector3 v = Vector3.Lerp(Trio(k), Trio(k + 6), o);
                if (datos[k + 22] > 0.5f)
                    v = Vector3.Lerp(Vector3.Lerp(Trio(k + 16), Trio(k + 19), o), v, largo);
                Vector3 n = Vector3.Lerp(Trio(k + 3), Trio(k + 9), o).normalized;
                v.x *= lado;
                n.x *= lado;
                vertices[i] = v;
                normales[i] = n;
            }
            malla.vertices = vertices;
            malla.normals = normales;
        }

        private static Vector3 Trio(int k) => new Vector3(datos[k], datos[k + 1], datos[k + 2]);

        private static bool Leer()
        {
            if (datos != null)
                return true;
            TextAsset t = Resources.Load<TextAsset>(Ruta);
            byte[] d = t != null ? t.bytes : null;
            if (d == null || d.Length < 12 || BitConverter.ToInt32(d, 0) != Firma)
                return false;
            int nv = BitConverter.ToInt32(d, 4), ni = BitConverter.ToInt32(d, 8);
            if (d.Length != 12 + nv * Datos * 4 + ni * 4)
                return false;
            var f = new float[nv * Datos];
            var x = new int[ni];
            Buffer.BlockCopy(d, 12, f, 0, f.Length * 4);
            Buffer.BlockCopy(d, 12 + f.Length * 4, x, 0, ni * 4);
            datos = f;
            indices = x;
            return true;
        }

        private void OnDestroy()
        {
            MeshRenderer r = GetComponent<MeshRenderer>();
            if (r != null && r.sharedMaterial != null)
                Destroy(r.sharedMaterial);
            if (malla != null)
                Destroy(malla);
        }
    }
}
