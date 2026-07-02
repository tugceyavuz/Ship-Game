using UnityEngine;

namespace GameMP.UI
{
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("Arayüz Panelleri")]
        [SerializeField] private GameObject connectionPanel; // Login/connection menu
        [SerializeField] private GameObject inventoryPanel;  // In-game inventory panel
        [SerializeField] private GameObject pausePanel;      // Pause menu

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            if (connectionPanel != null) connectionPanel.SetActive(true);
            if (inventoryPanel != null) inventoryPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);

            // The cursor should be free at start since the login screen is open
            UpdateCursorState();
        }

        /// <summary>
        /// Checks whether any panel in the scene is active and updates the cursor accordingly.
        /// </summary>
        public void UpdateCursorState()
        {
            // Is any UI panel currently active in the scene?
            bool isAnyPanelActive =
                (connectionPanel != null && connectionPanel.activeSelf) ||
                (inventoryPanel != null && inventoryPanel.activeSelf) ||
                (pausePanel != null && pausePanel.activeSelf);

            // If any panel is ACTIVE, free the cursor (lockAndHide = false)
            // If no panel is active (in-game), lock the cursor (lockAndHide = true)
            SetCursorState(!isAnyPanelActive);
        }

        public bool IsAnyPanelActive =>
            (connectionPanel != null && connectionPanel.activeSelf) ||
            (inventoryPanel != null && inventoryPanel.activeSelf) ||
            (pausePanel != null && pausePanel.activeSelf);

        private void SetCursorState(bool lockAndHide)
        {
            if (lockAndHide)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public void OnGameStarted()
        {
            if (connectionPanel != null) connectionPanel.SetActive(false);
            UpdateCursorState();
        }

        public void OnDisconnected()
        {
            if (inventoryPanel != null) inventoryPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (connectionPanel != null) connectionPanel.SetActive(true);
            UpdateCursorState();
        }

        public void ToggleInventory()
        {
            if (inventoryPanel == null) return;

            inventoryPanel.SetActive(!inventoryPanel.activeSelf);
            UpdateCursorState();
        }

        public void TogglePauseMenu()
        {
            if (pausePanel == null) return;

            pausePanel.SetActive(!pausePanel.activeSelf);
            UpdateCursorState();
        }
    }
}