using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Vhaldren.EditorTools.Mundo
{
    /// <summary>
    /// Rehace solo el mapa grande cuando cambia la receta: al abrir el proyecto con una versión
    /// nueva del mundo no hay que tocar ningún menú. Se hace una sola vez por versión y nunca
    /// con cambios sin guardar, en Play o mientras Unity compila o importa.
    /// </summary>
    [InitializeOnLoad]
    public static class MundoAuto
    {
        /// <summary>Subir este número cada vez que cambie el diseño, los modelos o el generador.</summary>
        private const string Version = "021-2";
        private const string Sello = "Library/VhaldrenMundo.txt";

        static MundoAuto()
        {
            if (Application.isBatchMode) return;
            EditorApplication.update += Revisar;
        }

        private static void Revisar()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(Sello) && File.ReadAllText(Sello).Trim() == Version)
            {
                EditorApplication.update -= Revisar;
                return;
            }
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) return; // primero que se guarde lo que está abierto
            EditorApplication.update -= Revisar;
            // el sello va antes: si algo falla se avisa una vez y no se repite en cada recarga
            File.WriteAllText(Sello, Version);
            Debug.Log("[Vhaldren] Hay una versión nueva del mundo: se genera el mapa grande (tarda unos minutos).");
            try
            {
                MundoBuilder.Generar();
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Vhaldren] No se pudo rehacer el mapa solo. Se puede repetir en Vhaldren > Mundo > Generar mapa grande. " + e);
            }
        }
    }
}
