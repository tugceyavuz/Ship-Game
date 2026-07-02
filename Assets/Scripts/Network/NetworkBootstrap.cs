using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace GameMP.Network
{
    /// <summary>
    /// Connection management. Uses ONLY Netcode for GameObjects + Unity Transport
    /// (per the case document's "Technical assets: non-art packages are not allowed" rule,
    /// extra packages like Relay/Authentication/Cloud Services were deliberately avoided).
    ///
    /// Starts Host/Client/Server directly over IP:
    /// - For LAN testing, use the machines' local IP addresses.
    /// - To play over the internet, the host's router needs port forwarding
    ///   (e.g. 7777/UDP), and the host's public IP must be given to the client.
    /// </summary>
    public class NetworkBootstrap : MonoBehaviour
    {
        public static NetworkBootstrap Instance { get; private set; }

        [SerializeField] private ushort defaultPort = 7777;

        public event System.Action<string> OnConnectionStatusChanged;

        private UnityTransport Transport => NetworkManager.Singleton.GetComponent<UnityTransport>();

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
            // NetworkManager.Singleton may not be ready yet during Awake, depending on
            // component execution order; subscribing in Start is safer.
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;
                NetworkManager.Singleton.OnTransportFailure += HandleTransportFailure;
            }
        }

        private void OnDestroy()
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
                NetworkManager.Singleton.OnTransportFailure -= HandleTransportFailure;
            }
        }

        /// <summary>
        /// Fired on ALL machines (including the host) whenever any client disconnects.
        /// We only care if OUR connection dropped (e.g. our LocalClientId disconnected
        /// because the host closed the session) - another client's disconnect doesn't
        /// concern us (Boat/LootChest already handle that in their own handlers).
        /// </summary>
        private void HandleClientDisconnected(ulong clientId)
        {
            if (NetworkManager.Singleton == null) return;
            if (!NetworkManager.Singleton.IsClient) return;
            if (clientId != NetworkManager.Singleton.LocalClientId) return;

            HandleUnexpectedDisconnect("Sunucuyla baglanti kesildi.");
        }

        /// <summary>Fired when a network-layer (UDP) error occurs, e.g. if the host's process crashes.</summary>
        private void HandleTransportFailure()
        {
            HandleUnexpectedDisconnect("Baglanti hatasi olustu.");
        }

        private void HandleUnexpectedDisconnect(string message)
        {
            OnConnectionStatusChanged?.Invoke(message);
            GameMP.UI.UIManager.Instance?.OnDisconnected();

            // Cleanly shut down any leftover network state.
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                NetworkManager.Singleton.Shutdown();
        }

        public bool StartHost()
        {
            Transport.SetConnectionData("0.0.0.0", defaultPort);
            bool started = NetworkManager.Singleton.StartHost();
            OnConnectionStatusChanged?.Invoke(started
                ? $"Host basladi. Local IP: {GetLocalIPAddress()}  Port: {defaultPort}"
                : "Host baslatilamadi.");
            return started;
        }

        public bool StartServer()
        {
            Transport.SetConnectionData("0.0.0.0", defaultPort);
            bool started = NetworkManager.Singleton.StartServer();
            OnConnectionStatusChanged?.Invoke(started ? "Server basladi." : "Server baslatilamadi.");
            return started;
        }

        /// <summary>
        /// Input format: "ip" or "ip:port". If no port is given, defaultPort is used.
        /// </summary>
        public bool StartClient(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                OnConnectionStatusChanged?.Invoke("Gecersiz IP.");
                return false;
            }

            string ip = input;
            ushort port = defaultPort;

            if (input.Contains(":"))
            {
                var parts = input.Split(':');
                ip = parts[0];
                if (parts.Length > 1 && ushort.TryParse(parts[1], out var parsedPort))
                    port = parsedPort;
            }

            Transport.SetConnectionData(ip, port);
            bool started = NetworkManager.Singleton.StartClient();
            OnConnectionStatusChanged?.Invoke(started ? $"Client baglandi: {ip}:{port}" : "Client baglanamadi.");
            return started;
        }

        public void Shutdown()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                NetworkManager.Singleton.Shutdown();
        }

        private static string GetLocalIPAddress()
        {
            try
            {
                using var socket = new System.Net.Sockets.Socket(
                    System.Net.Sockets.AddressFamily.InterNetwork,
                    System.Net.Sockets.SocketType.Dgram, 0);
                socket.Connect("8.8.8.8", 65530);
                var endPoint = socket.LocalEndPoint as System.Net.IPEndPoint;
                return endPoint?.Address.ToString() ?? "127.0.0.1";
            }
            catch
            {
                return "127.0.0.1";
            }
        }
    }
}