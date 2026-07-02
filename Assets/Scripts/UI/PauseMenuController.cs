using Unity.Netcode;
using UnityEngine;
using GameMP.Save;

namespace GameMP.UI
{
    public class PauseMenuController : MonoBehaviour
    {
        [Header("UI Elemanları")]
        [SerializeField] private GameObject pausePanel; // The pause panel itself (to deactivate)

        private void Start()
        {
            // If not assigned in the editor and this script is attached to that object, assign automatically
            if (pausePanel == null)
            {
                pausePanel = this.gameObject;
            }
        }

        /// <summary>
        /// Method to hook up to the "Save" button on the pause panel.
        /// </summary>
        public void OnSaveButtonClicked()
        {
            var saveSystem = FindFirstObjectByType<SaveSystem>();
            if (saveSystem != null)
            {
                saveSystem.RequestSaveServerRpc();
                Debug.Log("[PauseMenu] Kayit istegi gonderildi.");
            }
            else
            {
                Debug.LogWarning("[PauseMenu] Sahnede SaveSystem bulunamadi!");
            }
        }

        /// <summary>
        /// Method to hook up to the "Exit" button on the pause panel.
        /// </summary>
        public void OnExitButtonClicked()
        {
            if (NetworkManager.Singleton == null) return;

            // Step 1: If the player is the HOST, save the entire game to disk before the server shuts down
            if (NetworkManager.Singleton.IsServer)
            {
                var saveSystem = FindFirstObjectByType<SaveSystem>();
                if (saveSystem != null)
                {
                    saveSystem.SaveGame();
                    Debug.Log("[PauseMenu] Host cikis yapmadan once tum oyun kaydedildi.");
                }
            }

            // Step 2: End the network connection (shuts down the server or client connection)
            NetworkManager.Singleton.Shutdown();

            // Step 3: Notify UIManager that the connection was lost.
            // This reopens the connection panel and unlocks the cursor.
            if (GameMP.UI.UIManager.Instance != null)
            {
                GameMP.UI.UIManager.Instance.OnDisconnected();
            }
            else
            {
                Debug.LogWarning("[PauseMenu] UIManager.Instance bulunamadi!");
            }

            // Step 4: Hide the pause menu from the screen
            if (pausePanel != null)
            {
                pausePanel.SetActive(false);
            }
        }
    }
}