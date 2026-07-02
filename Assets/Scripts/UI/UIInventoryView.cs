using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using GameMP.Inventory;

namespace GameMP.UI
{
    public class UIInventoryView : MonoBehaviour
    {
        [Header("UI Elementleri")]
        [SerializeField] private Transform slotContainer; // Object that has the Grid Layout Group
        [SerializeField] private UIInventorySlot slotPrefab;

        [Header("Item Veritabanı (Basit)")]
        [SerializeField] private List<ItemIconData> itemIcons; // For Id-to-Sprite mapping

        private List<UIInventorySlot> _spawnedSlots = new List<UIInventorySlot>();
        private PlayerInventory _localInventory;

        [System.Serializable]
        public struct ItemIconData
        {
            public string itemId;
            public Sprite icon;
        }

        private void OnEnable()
        {
            // Find and bind to the local player's inventory
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClient != null)
            {
                var localPlayer = NetworkManager.Singleton.LocalClient.PlayerObject;
                if (localPlayer != null)
                {
                    _localInventory = localPlayer.GetComponent<PlayerInventory>();
                    if (_localInventory != null)
                    {
                        _localInventory.OnInventoryChanged += RefreshUI;
                        RefreshUI(); // Refresh on first open
                    }
                }
            }
        }

        private void OnDisable()
        {
            if (_localInventory != null)
            {
                _localInventory.OnInventoryChanged -= RefreshUI;
            }
        }

        public void RefreshUI()
        {
            if (_localInventory == null) return;

            // First clear out the old slot UI elements (or reuse children in the container)
            foreach (Transform child in slotContainer)
            {
                Destroy(child.gameObject);
            }
            _spawnedSlots.Clear();

            // Create a slot for each item currently in the NetworkList
            foreach (var item in _localInventory.Items)
            {
                UIInventorySlot newSlot = Instantiate(slotPrefab, slotContainer);
                Sprite icon = GetSpriteForItem(item.ItemId.ToString());

                newSlot.UpdateSlot(item.ItemId.ToString(), item.Quantity, icon);
                _spawnedSlots.Add(newSlot);
            }
        }

        private Sprite GetSpriteForItem(string itemId)
        {
            var match = itemIcons.Find(x => x.itemId == itemId);
            return match.icon;
        }
    }
}