using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace GameMP.UI
{
    public class UIInventorySlot : MonoBehaviour
    {
        [SerializeField] private Image itemIcon;
        [SerializeField] private TextMeshProUGUI itemDetailsText; // Single text field for Name + Quantity

        /// <summary>
        /// Updates the slot's contents. Hides the icon and text if the slot is empty.
        /// </summary>
        public void UpdateSlot(string itemId, int quantity, Sprite icon)
        {
            if (quantity <= 0 || string.IsNullOrEmpty(itemId))
            {
                ClearSlot();
                return;
            }

            if (itemIcon != null)
            {
                itemIcon.sprite = icon;
                itemIcon.enabled = icon != null;
            }

            if (itemDetailsText != null)
            {
                itemDetailsText.text = $"{itemId} x{quantity}";
            }
        }

        public void ClearSlot()
        {
            if (itemIcon != null) itemIcon.enabled = false;
            if (itemDetailsText != null) itemDetailsText.text = string.Empty;
        }
    }
}