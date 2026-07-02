using Unity.Netcode;
using UnityEngine;

namespace GameMP.Loot
{
    [RequireComponent(typeof(NetworkObject))]
    public class LootChest : NetworkBehaviour
    {
        [Header("Loot Ayarları")]
        [SerializeField] private string[] possibleItemIds = System.Array.Empty<string>();
        [SerializeField] private int minGold = 10;
        [SerializeField] private int maxGold = 100;

        public NetworkVariable<bool> IsOpened = new(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<bool> IsCarried = new(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public override void OnNetworkSpawn()
        {
            NetworkObject.AutoObjectParentSync = false;

            if (IsServer && NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (!IsCarried.Value || OwnerClientId != clientId) return;

            IsCarried.Value = false;
            NetworkObject.RemoveOwnership();
        }

        // ---------------- Opening ----------------

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestOpenServerRpc(RpcParams rpcParams = default)
        {
            if (IsOpened.Value || IsCarried.Value) return;

            ulong requesterId = rpcParams.Receive.SenderClientId;

            if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(requesterId, out var client)) return;
            if (client.PlayerObject == null) return;

            var inventory = client.PlayerObject.GetComponent<GameMP.Inventory.PlayerInventory>();
            if (inventory == null) return;

            IsOpened.Value = true;

            int gold = Random.Range(minGold, maxGold + 1);
            inventory.ServerAddGold(gold);

            if (possibleItemIds != null && possibleItemIds.Length > 0)
            {
                int index = Random.Range(0, possibleItemIds.Length);
                string itemId = possibleItemIds[index];

                if (!string.IsNullOrEmpty(itemId))
                {
                    inventory.ServerAddItem(itemId, 1);
                }
            }

            DespawnChestClientRpc();
            Invoke(nameof(ServerDespawn), 0.2f);
        }

        private void ServerDespawn()
        {
            if (IsServer && NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn(true);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void DespawnChestClientRpc()
        {
            // Client-side effects can be added here (do not call Destroy)
        }

        // ---------------- Physical Carrying ----------------

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestPickUpServerRpc(RpcParams rpcParams = default)
        {
            if (IsOpened.Value || IsCarried.Value) return;

            ulong requesterId = rpcParams.Receive.SenderClientId;
            NetworkObject.ChangeOwnership(requesterId);
            IsCarried.Value = true;

            AttachToHandClientRpc(requesterId);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestDropServerRpc(RpcParams rpcParams = default)
        {
            ulong requesterId = rpcParams.Receive.SenderClientId;
            if (OwnerClientId != requesterId) return;

            IsCarried.Value = false;
            NetworkObject.RemoveOwnership();

            DetachFromHandClientRpc(requesterId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void AttachToHandClientRpc(ulong targetClientId)
        {
            NetworkObject targetPlayerObj = null;

            // FIX: A player-lookup algorithm that works safely on both Client and Host.
            // (We scan the scene because ConnectedClients is only populated on the server)
            var netObjs = FindObjectsByType<NetworkObject>(FindObjectsSortMode.None);
            foreach (var netObj in netObjs)
            {
                if (netObj.IsPlayerObject && netObj.OwnerClientId == targetClientId)
                {
                    targetPlayerObj = netObj;
                    break;
                }
            }

            if (targetPlayerObj == null) return;

            Transform handSocket = targetPlayerObj.transform.Find("HandSocket");
            if (handSocket == null) return;

            // Attach to the player's hand
            transform.SetParent(handSocket);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;

            // Temporarily disable physics so it doesn't fling itself or the world while being carried
            var rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
            }
            var col = GetComponent<Collider>();
            if (col != null)
            {
                col.enabled = false;
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void DetachFromHandClientRpc(ulong targetClientId)
        {
            transform.SetParent(null);

            // Re-enable physics
            var rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = false;
            }
            var col = GetComponent<Collider>();
            if (col != null)
            {
                col.enabled = true;
            }
        }
    }
}