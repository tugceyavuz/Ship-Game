using System;
using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using UnityEngine;

namespace GameMP.Save
{
    [Serializable]
    public class SavedItem
    {
        public string itemId;
        public int quantity;
    }

    [Serializable]
    public class PlayerSaveData
    {
        public ulong clientId;
        public int gold;
        public List<SavedItem> items = new();
        public float[] position = new float[3];
    }

    [Serializable]
    public class GameSaveData
    {
        public List<PlayerSaveData> players = new();
        public string savedAtUtc;
    }

    // NetworkObject is required so this scene object works correctly over the network
    [RequireComponent(typeof(NetworkObject))]
    public class SaveSystem : NetworkBehaviour
    {
        private static string SavePath => Path.Combine(Application.persistentDataPath, "save.json");

        [Header("Spawn Noktaları (Sahneden Sürükleyip Atayın)")]
        [SerializeField] private Transform[] spawnPoints = System.Array.Empty<Transform>();

        // Returns a random spawn point from the scene
        public Transform GetRandomSpawnPoint()
        {
            if (spawnPoints != null && spawnPoints.Length > 0)
            {
                return spawnPoints[UnityEngine.Random.Range(0, spawnPoints.Length)];
            }
            return null;
        }

        public Vector3? GetSavedPlayerPosition(ulong clientId)
        {
            if (!File.Exists(SavePath)) return null;

            try
            {
                string json = File.ReadAllText(SavePath);
                GameSaveData saveData = JsonUtility.FromJson<GameSaveData>(json);
                if (saveData == null) return null;

                foreach (var playerData in saveData.players)
                {
                    if (playerData.clientId == clientId)
                    {
                        return new Vector3(playerData.position[0], playerData.position[1], playerData.position[2]);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] GetSavedPlayerPosition okuma hatasi: {e.Message}");
            }

            return null;
        }

        // InvokePermission.Everyone lets both client and host invoke this even without ownership
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestSaveServerRpc(RpcParams rpcParams = default)
        {
            if (!IsServer) return;
            SaveGame();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestLoadServerRpc(RpcParams rpcParams = default)
        {
            if (!IsServer) return;
            LoadGame();
        }

        public void SaveGame()
        {
            if (!IsServer) return;

            var saveData = new GameSaveData { savedAtUtc = DateTime.UtcNow.ToString("o") };

            foreach (var kvp in NetworkManager.Singleton.ConnectedClients)
            {
                NetworkObject playerObj = kvp.Value.PlayerObject;
                if (playerObj == null) continue;

                var inventory = playerObj.GetComponent<GameMP.Inventory.PlayerInventory>();
                if (inventory == null) continue;

                // --- SAFETY FIX ---
                // If the player is dead at this moment, save a safe spawn point instead of the death location.
                var health = playerObj.GetComponent<GameMP.Player.PlayerHealth>();
                Vector3 targetPos = playerObj.transform.position;
                if (health != null && health.IsDead)
                {
                    Transform spawnPoint = GetRandomSpawnPoint();
                    if (spawnPoint != null) targetPos = spawnPoint.position;
                }

                var playerData = new PlayerSaveData
                {
                    clientId = kvp.Key,
                    gold = inventory.Gold.Value,
                    position = new[] { targetPos.x, targetPos.y, targetPos.z }
                };

                for (int i = 0; i < inventory.Items.Count; i++)
                {
                    var item = inventory.Items[i];
                    playerData.items.Add(new SavedItem { itemId = item.ItemId.ToString(), quantity = item.Quantity });
                }

                saveData.players.Add(playerData);
            }

            try
            {
                string json = JsonUtility.ToJson(saveData, true);
                File.WriteAllText(SavePath, json);
                Debug.Log($"[SaveSystem] Kaydedildi: {SavePath}");
                NotifySaveCompleteClientRpc(true);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] Kaydetme hatasi: {e.Message}");
                NotifySaveCompleteClientRpc(false);
            }
        }

        public void LoadGame()
        {
            if (!IsServer) return;

            if (!File.Exists(SavePath))
            {
                Debug.LogWarning("[SaveSystem] Save dosyasi bulunamadi.");
                NotifyLoadCompleteClientRpc(false);
                return;
            }

            try
            {
                string json = File.ReadAllText(SavePath);
                GameSaveData saveData = JsonUtility.FromJson<GameSaveData>(json);

                foreach (var playerData in saveData.players)
                {
                    if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(playerData.clientId, out var client))
                        continue;

                    NetworkObject playerObj = client.PlayerObject;
                    if (playerObj == null) continue;

                    var inventory = playerObj.GetComponent<GameMP.Inventory.PlayerInventory>();
                    if (inventory == null) continue;

                    while (inventory.Items.Count > 0) inventory.Items.RemoveAt(inventory.Items.Count - 1);

                    foreach (var savedItem in playerData.items)
                        inventory.ServerAddItem(savedItem.itemId, savedItem.quantity);

                    inventory.ServerAddGold(playerData.gold - inventory.Gold.Value);

                    playerObj.transform.position = new Vector3(playerData.position[0], playerData.position[1], playerData.position[2]);
                }

                NotifyLoadCompleteClientRpc(true);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] Yukleme hatasi: {e.Message}");
                NotifyLoadCompleteClientRpc(false);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void NotifySaveCompleteClientRpc(bool success)
        {
            Debug.Log(success ? "Oyun kaydedildi." : "Kaydetme basarisiz.");
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void NotifyLoadCompleteClientRpc(bool success)
        {
            Debug.Log(success ? "Oyun yuklendi." : "Yukleme basarisiz.");
        }

        public void SavePlayerData(ulong clientId, NetworkObject playerObj)
        {
            if (!IsServer || playerObj == null) return;

            var inventory = playerObj.GetComponent<GameMP.Inventory.PlayerInventory>();
            if (inventory == null) return;

            GameSaveData saveData;
            if (File.Exists(SavePath))
            {
                try
                {
                    saveData = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(SavePath)) ?? new GameSaveData();
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[SaveSystem] Mevcut save dosyasi okunamadi, yenisi olusturulacak: {e.Message}");
                    saveData = new GameSaveData();
                }
            }
            else
            {
                saveData = new GameSaveData();
            }

            saveData.players.RemoveAll(p => p.clientId == clientId);

            // --- SAFETY FIX ---
            // If the player disconnects or is saved while dead, save a spawn point instead
            var health = playerObj.GetComponent<GameMP.Player.PlayerHealth>();
            Vector3 targetPos = playerObj.transform.position;
            if (health != null && health.IsDead)
            {
                Transform spawnPoint = GetRandomSpawnPoint();
                if (spawnPoint != null) targetPos = spawnPoint.position;
            }

            var playerData = new PlayerSaveData
            {
                clientId = clientId,
                gold = inventory.Gold.Value,
                position = new[] { targetPos.x, targetPos.y, targetPos.z }
            };

            for (int i = 0; i < inventory.Items.Count; i++)
            {
                var item = inventory.Items[i];
                playerData.items.Add(new SavedItem { itemId = item.ItemId.ToString(), quantity = item.Quantity });
            }

            saveData.players.Add(playerData);
            saveData.savedAtUtc = DateTime.UtcNow.ToString("o");

            try
            {
                File.WriteAllText(SavePath, JsonUtility.ToJson(saveData, true));
                Debug.Log($"[SaveSystem] Client {clientId} disconnect oncesi kaydedildi.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] Disconnect kaydi hatasi: {e.Message}");
            }
        }
    }
}