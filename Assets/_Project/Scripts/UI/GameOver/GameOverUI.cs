using UnityEngine;

namespace Necrocis
{
    // The composition root normally presents death first. Direct scene previews may
    // lack that binding, so reuse the same modal and the same difficulty-aware actions.
    [DisallowMultipleComponent]
    public sealed class GameOverUI : MonoBehaviour
    {
        private static GameOverUI instance;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            if (instance == this) PlayerController.OnPlayerDied += HandlePlayerDied;
        }

        private void OnDisable() => PlayerController.OnPlayerDied -= HandlePlayerDied;

        private void HandlePlayerDied()
        {
            var player = PlayerController.Instance;
            if (player == null || !player.gameObject.activeInHierarchy) return;
            var screen = player.GetComponent<PlayerDeathScreen>();
            if (screen == null) screen = player.gameObject.AddComponent<PlayerDeathScreen>();
            if (!screen.enabled) screen.enabled = true;
            if (!screen.IsShowing) screen.ShowDeath();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (instance == null) new GameObject("GameOverUI").AddComponent<GameOverUI>();
        }
    }
}
