using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameMP.UI
{
    public class PlayerHUD : MonoBehaviour
    {
        [Header("HUD Panel Ayarı")]
        [SerializeField] private GameObject hudPanel; // Main container panel that holds the HUD content

        [Header("UI Elemanları")]
        [SerializeField] private Image healthFillBar;
        [SerializeField] private TextMeshProUGUI ammoText;
        [SerializeField] private TextMeshProUGUI playerGold;

        private GameMP.Player.PlayerHealth _localHealth;
        private GameMP.Player.PlayerWeapon _localWeapon;
        private GameMP.Inventory.PlayerInventory _localInventory;

        private void Awake()
        {
            // Hide the HUD when the game starts (before connecting)
            if (hudPanel != null)
            {
                hudPanel.SetActive(false);
            }
        }

        public void BindToLocalPlayer(GameMP.Player.PlayerHealth health, GameMP.Player.PlayerWeapon weapon, GameMP.Inventory.PlayerInventory inventory)
        {
            UnbindCurrent();

            _localHealth = health;
            _localWeapon = weapon;
            _localInventory = inventory;

            if (_localHealth != null)
            {
                _localHealth.OnHealthChanged += HandleHealthChanged;
                HandleHealthChanged(_localHealth.CurrentHealth, _localHealth.MaxHealth);
            }

            if (_localWeapon != null)
            {
                _localWeapon.OnAmmoChanged += HandleAmmoChanged;
            }

            if (_localInventory != null)
            {
                _localInventory.OnInventoryChanged += HandleAmmoChanged;
                _localInventory.Gold.OnValueChanged += HandleGoldChanged;
                HandleGoldChanged(0, _localInventory.Gold.Value);
            }

            HandleAmmoChanged();

            // Show the HUD panel once the player has successfully connected
            if (hudPanel != null)
            {
                hudPanel.SetActive(true);
            }
        }

        private void UnbindCurrent()
        {
            if (_localHealth != null) _localHealth.OnHealthChanged -= HandleHealthChanged;
            if (_localWeapon != null) _localWeapon.OnAmmoChanged -= HandleAmmoChanged;

            if (_localInventory != null)
            {
                _localInventory.OnInventoryChanged -= HandleAmmoChanged;
                _localInventory.Gold.OnValueChanged -= HandleGoldChanged;
            }
        }

        private void OnDestroy() => UnbindCurrent();

        private void HandleHealthChanged(float current, float max)
        {
            if (healthFillBar != null && max > 0f)
                healthFillBar.fillAmount = Mathf.Clamp01(current / max);
        }

        private void HandleAmmoChanged()
        {
            if (ammoText == null || _localWeapon == null) return;

            if (_localWeapon.IsReloading.Value)
            {
                ammoText.text = "Reloading...";
                return;
            }

            int reserveCount = 0;
            if (_localInventory != null)
            {
                reserveCount = _localInventory.GetItemQuantity(_localWeapon.AmmoItemId);
            }

            ammoText.text = $"{_localWeapon.CurrentAmmo.Value} / {reserveCount}";
        }

        private void HandleGoldChanged(int previousValue, int newValue)
        {
            if (playerGold == null) return;
            playerGold.text = newValue.ToString();
        }
    }
}