using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameMP.Network
{
    /// <summary>
    /// A thin UI layer for NetworkBootstrap. The host's IP (or ip:port) is entered into inputField.
    /// </summary>
    public class NetworkUIController : MonoBehaviour
    {
        [SerializeField] private TMP_InputField addressInputField;
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private GameObject connectionPanel;

        private void OnEnable()
        {
            if (NetworkBootstrap.Instance != null)
                NetworkBootstrap.Instance.OnConnectionStatusChanged += HandleStatusChanged;

            hostButton.onClick.AddListener(OnHostClicked);
            joinButton.onClick.AddListener(OnJoinClicked);
        }

        private void OnDisable()
        {
            if (NetworkBootstrap.Instance != null)
                NetworkBootstrap.Instance.OnConnectionStatusChanged -= HandleStatusChanged;

            hostButton.onClick.RemoveListener(OnHostClicked);
            joinButton.onClick.RemoveListener(OnJoinClicked);
        }

        private void OnHostClicked()
        {
            statusText.text = "Host baslatiliyor...";
            bool success = NetworkBootstrap.Instance.StartHost();
            if (success)
            {
                // Close the network panel and automatically lock the cursor
                GameMP.UI.UIManager.Instance.OnGameStarted();
            }
        }

        private void OnJoinClicked()
        {
            statusText.text = "Baglaniliyor...";
            bool success = NetworkBootstrap.Instance.StartClient(addressInputField.text);
            if (success)
            {
                GameMP.UI.UIManager.Instance.OnGameStarted();
            }else
            {
                statusText.text = "Baglanti basarisiz.";
            }
        }

        private void HandleStatusChanged(string status)
        {
            statusText.text = status;
        }
    }
}
