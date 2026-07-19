using UnityEditor;
using UnityEngine;

namespace Estimation.EditorTools
{
    /// <summary>
    /// Runs once per editor session (not on every script recompile) to apply
    /// project settings automatically, and points the developer at the two
    /// remaining manual steps (TMP essentials import + scene assembly).
    ///
    /// Only calls pure Player Settings APIs here — never anything that can
    /// open a modal dialog (TMP essentials import, scene creation), so this
    /// can never appear to "freeze" the editor on first open.
    /// </summary>
    [InitializeOnLoad]
    public static class EstimationAutoSetup
    {
        private const string DoneKey = "Estimation.AutoSetup.Done";

        static EstimationAutoSetup()
        {
            if (SessionState.GetBool(DoneKey, false)) return;
            SessionState.SetBool(DoneKey, true);
            EditorApplication.delayCall += RunOnce;
        }

        private static void RunOnce()
        {
            EstimationProjectSettings.Apply();

            var scenePath = EstimationSceneBuilder.ScenePath;
            if (!System.IO.File.Exists(scenePath))
            {
                Debug.Log("[Estimation] No Table.unity scene found yet. Run " +
                          "Estimation > Setup > 1) Import TMP Essential Resources (click Import " +
                          "if a dialog appears), then Estimation > Setup > 2) Assemble Table Scene.");
            }
        }
    }
}
