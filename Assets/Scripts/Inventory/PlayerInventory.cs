using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace GameMP.Inventory
{
    [System.Serializable]
    public struct InventoryItem : INetworkSerializable, IEquatable<InventoryItem>
    {
        public FixedString64Bytes ItemId;
        public int Quantity;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ItemId);
            serializer.SerializeValue(ref Quantity);
        }

        public bool Equals(InventoryItem other) => ItemId.Equals(other.ItemId) && Quantity == other.Quantity;
    }

    [RequireComponent(typeof(NetworkObject))]
    public class PlayerInventory : NetworkBehaviour
    {
        [SerializeField] private int maxSlots = 10;

        public NetworkList<InventoryItem> Items;
        public NetworkVariable<int> Gold = new(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public event Action OnInventoryChanged;

        private void Awake()
        {
            Items = new NetworkList<InventoryItem>();
        }

        public override void OnNetworkSpawn()
        {
            Items.OnListChanged += HandleListChanged;
        }

        public override void OnNetworkDespawn()
        {
            Items.OnListChanged -= HandleListChanged;
        }

        private void HandleListChanged(NetworkListEvent<InventoryItem> changeEvent)
        {
            OnInventoryChanged?.Invoke();
        }

        /// <summary>
        /// Returns how many of a given item are currently in the inventory.
        /// </summary>
        public int GetItemQuantity(string itemId)
        {
            FixedString64Bytes fsId = itemId;
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].ItemId.Equals(fsId))
                {
                    return Items[i].Quantity;
                }
            }
            return 0;
        }

        // ---------------- Server-side API ----------------

        public bool ServerAddItem(string itemId, int quantity)
        {
            if (!IsServer) return false;

            FixedString64Bytes fsItemId = itemId;

            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].ItemId.Equals(fsItemId))
                {
                    var entry = Items[i];
                    entry.Quantity += quantity;
                    Items[i] = entry;
                    return true;
                }
            }

            if (Items.Count >= maxSlots) return false;

            Items.Add(new InventoryItem { ItemId = fsItemId, Quantity = quantity });
            return true;
        }

        public bool ServerRemoveItem(string itemId, int quantity)
        {
            if (!IsServer) return false;

            FixedString64Bytes fsItemId = itemId;
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].ItemId.Equals(fsItemId))
                {
                    var entry = Items[i];
                    if (entry.Quantity < quantity) return false;

                    entry.Quantity -= quantity;
                    if (entry.Quantity <= 0) Items.RemoveAt(i);
                    else Items[i] = entry;
                    return true;
                }
            }
            return false;
        }

        public void ServerAddGold(int amount)
        {
            if (!IsServer) return;
            Gold.Value += amount;
        }

        public bool ServerSpendGold(int amount)
        {
            if (!IsServer) return false;
            if (Gold.Value < amount) return false;
            Gold.Value -= amount;
            return true;
        }
    }
}