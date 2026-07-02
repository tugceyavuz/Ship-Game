using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace GameMP.Player
{
    /// <summary>
    /// Used instead of NetworkManager's automatic player prefab spawning when we want
    /// control over spawn points. Leave "Player Prefab" empty in the NetworkManager
    /// Inspector; the server spawns the player here in OnClientConnected instead.
    /// </summary>
    public class PlayerSpawnManager : NetworkBehaviour
    {
        [SerializeField] private NetworkObject playerPrefab;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private GameMP.Save.SaveSystem saveSystem;

        private readonly Dictionary<ulong, NetworkObject> _spawnedPlayers = new();

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        public override void OnNetworkDespawn()
        {
            if (!IsServer) return;
            if (NetworkManager.Singleton == null) return;
            NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (!IsServer) return;
            if (_spawnedPlayers.ContainsKey(clientId)) return;

            Transform spawnPoint = spawnPoints.Length > 0
                ? spawnPoints[Random.Range(0, spawnPoints.Length)]
                : transform;

            NetworkObject playerInstance = Instantiate(playerPrefab, spawnPoint.position, spawnPoint.rotation);

            // CRITICAL: By default, Netcode automatically destroys the PlayerObject when its
            // owner disconnects, BEFORE OnClientDisconnectCallback fires. So by the time we try
            // to access the object to save inventory/position on disconnect, it's already gone.
            // DontDestroyWithOwner = true prevents this; WE now handle destruction ourselves,
            // manually, inside HandleClientDisconnected, AFTER saving the data.
            playerInstance.DontDestroyWithOwner = true;

            playerInstance.SpawnAsPlayerObject(clientId);
            _spawnedPlayers[clientId] = playerInstance;
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (!_spawnedPlayers.TryGetValue(clientId, out NetworkObject playerObj))
                return;

            // 1) The object is still alive (thanks to DontDestroyWithOwner) - save its data before it's lost.
            var save = saveSystem != null ? saveSystem : FindFirstObjectByType<GameMP.Save.SaveSystem>();
            save?.SavePlayerData(clientId, playerObj);

            // 2) Other systems like Boat/LootChest already clean up their own state (seat,
            //    carried item, etc.) via their own OnClientDisconnectCallback subscriptions;
            //    they don't need playerObj, so ordering doesn't matter here.

            // 3) We now destroy the object manually (since it won't happen automatically).
            if (playerObj != null && playerObj.IsSpawned)
                playerObj.Despawn(true);

            _spawnedPlayers.Remove(clientId);
        }
    }
}