using Unity.Netcode;
using UnityEngine;

namespace GameMP.Inventory
{
    [RequireComponent(typeof(NetworkObject))]
    public class CollectibleItem : NetworkBehaviour
    {
        public enum ItemType { Gold, Ammo }

        [Header("Eşya Ayarları")]
        [SerializeField] private ItemType type;
        [SerializeField] private string itemId = "ammo"; // ID name reflected in the inventory
        [SerializeField] private int amount = 10;

        // Function to call when clicked via a camera raycast (e.g. triggered by the player's raycast script)
        public void Interact(ulong playerClientId)
        {
            // Send the server RPC directly
            RequestPickUpServerRpc(playerClientId);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestPickUpServerRpc(ulong requesterClientId)
        {
            // The server fetches the requesting player's object and inventory
            if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(requesterClientId, out var networkClient)) return;

            var playerObj = networkClient.PlayerObject;
            if (playerObj == null) return;

            var inventory = playerObj.GetComponent<PlayerInventory>();
            if (inventory == null) return;

            bool success = false;

            // The decision to add to the inventory, based on type, is made on the server
            if (type == ItemType.Gold)
            {
                inventory.ServerAddGold(amount);
                success = true; // Gold is always added
            }
            else if (type == ItemType.Ammo)
            {
                // Calls ServerAddItem on the existing PlayerInventory (returns false if full)
                success = inventory.ServerAddItem(itemId, amount);
            }

            // If successfully added, the server fully despawns the object from the network
            if (success)
            {
                GetComponent<NetworkObject>().Despawn();
            }
        }
    }
}