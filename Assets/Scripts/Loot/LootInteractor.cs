using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem; // The Send Messages mechanism uses InputValue
using GameMP.Inventory;      // For the CollectibleItem and PlayerInventory classes
using GameMP.UI;             // For UIManager

namespace GameMP.Loot
{
    /// <summary>
    /// Attached to the player prefab. Works via the Send Messages mode.
    /// Action names must be "Interact" and "ToggleInventory".
    /// </summary>
    public class LootInteractor : NetworkBehaviour
    {
        [SerializeField] private float interactRange = 3f;
        [SerializeField] private LayerMask interactionLayer; // Select both the chest and collectible item layers

        private LootChest _carriedChest;

        // --- 1. OPEN / CLOSE INVENTORY (Send Messages: OnToggleInventory) ---
        // Automatically called when the action named "ToggleInventory" fires in the Input Action editor.
        public void OnToggleInventory(InputValue value)
        {
            if (!IsOwner) return;

            // Trigger only on the initial key press (Pressed)
            if (value.isPressed)
            {
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.ToggleInventory(); // Triggers the ready-made panel in UIManager
                }
            }
        }

        public void OnTogglePauseMenu(InputValue value)
        {
            if (!IsOwner) return;
            // Trigger only on the initial key press (Pressed)
            if (value.isPressed)
            {
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.TogglePauseMenu(); 
                }
            }
        }

        // --- 2. INTERACT / PICK UP (Send Messages: OnInteract) ---
        // Automatically called when the action named "Interact" (e.g. the E key) fires in the Input Action editor.
        public void OnInteract(InputValue value)
        {
            if (!IsOwner) return;

            if (value.isPressed)
            {
                // Don't pick anything up if we're already carrying a chest
                if (_carriedChest != null) return;

                // Scan for colliders within the nearby interaction radius
                Collider[] hits = Physics.OverlapSphere(transform.position, interactRange, interactionLayer);
                if (hits.Length == 0) return;

                // A) Is the nearby object a Loot Chest?
                LootChest nearbyChest = hits[0].GetComponentInParent<LootChest>();
                if (nearbyChest != null)
                {
                    nearbyChest.RequestOpenServerRpc(); // Send a request to open the chest
                    return;
                }

                // B) Is the nearby object a collectible item on the ground (gold/ammo)?
                CollectibleItem pickupItem = hits[0].GetComponentInParent<CollectibleItem>();
                if (pickupItem != null)
                {
                    // Send the pickup command using our own local player ID
                    pickupItem.Interact(NetworkManager.Singleton.LocalClientId);
                    return;
                }
            }
        }

        // --- Chest Carrying Mechanics ---
        public void OnInteractAlternate(InputValue value)
        {
            if (!IsOwner) return;

            if (value.isPressed)
            {
                if (_carriedChest != null)
                {
                    _carriedChest.RequestDropServerRpc();
                    _carriedChest = null;
                }
                else
                {
                    Collider[] hits = Physics.OverlapSphere(transform.position, interactRange, interactionLayer);
                    if (hits.Length == 0) return;

                    LootChest nearby = hits[0].GetComponentInParent<LootChest>();
                    if (nearby == null) return;

                    nearby.RequestPickUpServerRpc();
                    _carriedChest = nearby;
                }
            }
        }
    }
}