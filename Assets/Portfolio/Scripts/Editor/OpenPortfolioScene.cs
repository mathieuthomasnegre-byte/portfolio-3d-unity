using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Portfolio.EditorTools
{
    /// <summary>À l'ouverture de l'éditeur, charge la scène du portfolio au lieu d'une scène vide « Untitled ».</summary>
    [InitializeOnLoad]
    static class OpenPortfolioScene
    {
        const string DoneKey = "Portfolio.SceneOpenedOnStartup";
        // Unity installe sa scène de démarrage après le chargement des scripts : on laisse passer quelques frames.
        const int FramesToWait = 30;
        static int frames;

        static OpenPortfolioScene()
        {
            // Une seule fois par session : les rechargements de scripts ne doivent pas changer la scène en cours.
            if (SessionState.GetBool(DoneKey, false) || Application.isBatchMode) return;
            SessionState.SetBool(DoneKey, true);
            EditorApplication.update += WaitThenOpen;
        }

        static void WaitThenOpen()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || ++frames < FramesToWait) return;
            EditorApplication.update -= WaitThenOpen;
            Open();
        }

        static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(PortfolioBuilder.ScenePath)) return;
            var active = EditorSceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(active.path) || active.isDirty) return;
            EditorSceneManager.OpenScene(PortfolioBuilder.ScenePath);
        }
    }
}
