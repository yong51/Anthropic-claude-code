using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Estimation.UI
{
    /// <summary>
    /// Generic "tap this button, load that scene" wiring. Listener is added
    /// at runtime (Start) rather than baked into the scene file, since a
    /// persistent UnityEvent call can't be added safely from an editor
    /// script — same pattern TableUIController uses for its own buttons.
    /// </summary>
    public sealed class SceneNavigationButton : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private string targetSceneName;

        private void Start()
        {
            button.onClick.AddListener(() => SceneManager.LoadScene(targetSceneName));
        }
    }
}
