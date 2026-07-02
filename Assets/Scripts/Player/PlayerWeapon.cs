using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using GameMP.Inventory;

namespace GameMP.Player
{
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(PlayerInventory))]
    public class PlayerWeapon : NetworkBehaviour
    {
        [Header("Atış")]
        [SerializeField] private Transform firePoint;
        [SerializeField] private float range = 50f;
        [SerializeField] private float damage = 25f;
        [SerializeField] private float fireCooldown = 0.25f;
        [SerializeField] private LayerMask hitMask;

        [Header("Mermi Ayarları")]
        [SerializeField] private string ammoItemId = "ammo"; // Item ID used in the inventory
        [SerializeField] private int magazineSize = 12;
        [SerializeField] private float reloadDuration = 1.5f;

        [Header("Görsel Efektler")]
        [SerializeField] private GameObject tracerPrefab;

        public NetworkVariable<int> CurrentAmmo = new(0,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);

        public NetworkVariable<bool> IsReloading = new(false,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);

        public event System.Action OnAmmoChanged;

        private PlayerInventory _inventory;
        private float _lastFireTime;

        public string AmmoItemId => ammoItemId;

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                CurrentAmmo.Value = magazineSize;
                // Give the player some starting ammo in their inventory:
                _inventory.ServerAddItem(ammoItemId, 60);
            }

            CurrentAmmo.OnValueChanged += (_, _) => OnAmmoChanged?.Invoke();
            IsReloading.OnValueChanged += (_, _) => OnAmmoChanged?.Invoke();
        }

        public void OnFire(InputValue value)
        {
            if (!IsOwner) return;

            // CRITICAL GUARD: Block firing while any UI panel is active!
            if (GameMP.UI.UIManager.Instance != null && GameMP.UI.UIManager.Instance.IsAnyPanelActive) return;

            if (!value.isPressed) return;
            if (IsReloading.Value) return;

            if (Time.time - _lastFireTime < fireCooldown) return;

            if (CurrentAmmo.Value <= 0)
            {
                RequestReloadServerRpc();
                return;
            }

            _lastFireTime = Time.time;
            RequestFireServerRpc(firePoint.position, firePoint.forward);
        }

        public void OnReload(InputValue value)
        {
            if (!IsOwner) return;

            // CRITICAL GUARD: Block reloading while any UI panel is active!
            if (GameMP.UI.UIManager.Instance != null && GameMP.UI.UIManager.Instance.IsAnyPanelActive) return;

            if (!value.isPressed) return;
            RequestReloadServerRpc();
        }

        [Rpc(SendTo.Server)]
        private void RequestFireServerRpc(Vector3 origin, Vector3 direction, RpcParams rpcParams = default)
        {
            if (IsReloading.Value) return;
            if (CurrentAmmo.Value <= 0) return;

            CurrentAmmo.Value -= 1;

            bool hit = Physics.Raycast(origin, direction, out RaycastHit hitInfo, range, hitMask);
            Vector3 endPoint = hit ? hitInfo.point : origin + direction * range;

            if (hit)
            {
                var damageable = hitInfo.collider.GetComponentInParent<GameMP.AI.IDamageable>();
                damageable?.ApplyDamage(damage, OwnerClientId);
            }

            PlayFireEffectsClientRpc(origin, endPoint);
        }

        [Rpc(SendTo.Server)]
        private void RequestReloadServerRpc(RpcParams rpcParams = default)
        {
            if (IsReloading.Value) return;
            if (CurrentAmmo.Value >= magazineSize) return;

            // Check whether there is any ammo in the inventory
            int availableAmmo = _inventory.GetItemQuantity(ammoItemId);
            if (availableAmmo <= 0) return;

            IsReloading.Value = true;
            StartCoroutine(ServerReloadRoutine());
        }

        private System.Collections.IEnumerator ServerReloadRoutine()
        {
            yield return new WaitForSeconds(reloadDuration);

            int needed = magazineSize - CurrentAmmo.Value;
            int available = _inventory.GetItemQuantity(ammoItemId);
            int taken = Mathf.Min(needed, available);

            if (taken > 0)
            {
                // Remove from inventory and add to the magazine
                if (_inventory.ServerRemoveItem(ammoItemId, taken))
                {
                    CurrentAmmo.Value += taken;
                }
            }

            IsReloading.Value = false;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlayFireEffectsClientRpc(Vector3 origin, Vector3 endPoint)
        {
            if (tracerPrefab != null)
            {
                GameObject tracerObj = Instantiate(tracerPrefab, origin, Quaternion.identity);
                if (tracerObj.TryGetComponent<GameMP.Visuals.VisualTracer>(out var tracer))
                {
                    tracer.Initialize(origin, endPoint);
                }
            }
        }
    }
}