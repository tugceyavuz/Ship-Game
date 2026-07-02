using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace GameMP.Player
{
    [RequireComponent(typeof(NetworkObject))]
    public class PlayerHealth : NetworkBehaviour, GameMP.AI.IDamageable, GameMP.AI.IHealth
    {
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float respawnDelay = 3f;

        public NetworkVariable<float> Health = new(100f,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<bool> IsDeadNet = new(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public float CurrentHealth => Health.Value;
        public float MaxHealth => maxHealth;
        public bool IsDead => IsDeadNet.Value;
        public event System.Action<float, float> OnHealthChanged;

        private CharacterController _controller;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) Health.Value = maxHealth;

            Health.OnValueChanged += HandleHealthChanged;

            if (IsOwner)
            {
                BindHUD();
            }
        }

        private void BindHUD()
        {
            var hud = FindFirstObjectByType<GameMP.UI.PlayerHUD>();
            if (hud != null)
            {
                var weapon = GetComponent<PlayerWeapon>();
                var inventory = GetComponent<GameMP.Inventory.PlayerInventory>();
                hud.BindToLocalPlayer(this, weapon, inventory);
            }
        }

        public override void OnNetworkDespawn()
        {
            Health.OnValueChanged -= HandleHealthChanged;
        }

        private void HandleHealthChanged(float previous, float current)
        {
            OnHealthChanged?.Invoke(current, maxHealth);
        }

        public void ApplyDamage(float amount, ulong instigatorClientId)
        {
            if (!IsServer) return;
            if (IsDeadNet.Value) return;

            Health.Value = Mathf.Max(0f, Health.Value - amount);

            if (Health.Value <= 0f)
            {
                HandleDeath();
            }
        }

        private void HandleDeath()
        {
            if (!IsServer) return;
            IsDeadNet.Value = true;

            // Step 1: Disable physics
            SetPhysicsState(false);

            // Step 2: Eject the player from any boat with isDying = true (only frees the seat)
            ForceEjectFromAllBoats();

            // Step 3: Trigger an auto-save
            var saveSystem = FindFirstObjectByType<GameMP.Save.SaveSystem>();
            if (saveSystem != null)
            {
                saveSystem.SaveGame();
                Debug.Log($"[PlayerHealth] Oyuncu {OwnerClientId} oldu. Respawn oncesi otomatik kayit alindi.");
            }

            PlayDeathEffectsClientRpc();

            // Step 4: Respawn after a delay
            Invoke(nameof(Respawn), respawnDelay);
        }

        private void ForceEjectFromAllBoats()
        {
            if (!IsServer) return;

            var boats = FindObjectsByType<GameMP.Boat.Boat>(FindObjectsSortMode.None);
            foreach (var boat in boats)
            {
                boat.ForceEjectPlayer(OwnerClientId, true);
            }
        }

        private void SetPhysicsState(bool enabled)
        {
            var colliders = GetComponentsInChildren<Collider>(true);
            foreach (var col in colliders)
            {
                col.enabled = enabled;
            }

            var rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = !enabled;
                rb.detectCollisions = enabled;
            }

            // CRITICAL FIX: Re-enable the NetworkTransform component (disabled while on a boat)
            // on all clients at the moment of respawn!
            var netTransform = GetComponent<NetworkTransform>();
            if (netTransform != null)
            {
                netTransform.enabled = enabled;
            }
        }

        private void Respawn()
        {
            if (!IsServer) return;

            // CRITICAL FIX: Re-enable NetworkTransform on the server right before teleporting,
            // so the "Teleport" command is properly propagated to clients!
            var netTransform = GetComponent<NetworkTransform>();
            if (netTransform != null)
            {
                netTransform.enabled = true;
            }

            Vector3 respawnPos = transform.position;
            Quaternion respawnRot = transform.rotation;
            bool positionFound = false;

            var saveSystem = FindFirstObjectByType<GameMP.Save.SaveSystem>();
            if (saveSystem != null)
            {
                Vector3? savedPos = saveSystem.GetSavedPlayerPosition(OwnerClientId);
                if (savedPos.HasValue)
                {
                    respawnPos = savedPos.Value;
                    positionFound = true;
                }

                if (!positionFound)
                {
                    Transform spawnPoint = saveSystem.GetRandomSpawnPoint();
                    if (spawnPoint != null)
                    {
                        respawnPos = spawnPoint.position;
                        respawnRot = spawnPoint.rotation;
                        positionFound = true;
                    }
                }
            }

            if (!positionFound)
            {
                Debug.LogWarning("[PlayerHealth] Ne kayitli pozisyon ne de SaveSystem uzerinde spawn noktasi bulunabildi!");
            }

            transform.position = respawnPos;
            transform.rotation = respawnRot;

            // Hard-teleport all networked copies
            if (netTransform != null)
            {
                netTransform.Teleport(respawnPos, respawnRot, transform.localScale);
            }

            Health.Value = maxHealth;
            IsDeadNet.Value = false;

            RespawnedClientRpc(respawnPos, respawnRot);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlayDeathEffectsClientRpc()
        {
            if (IsOwner && _controller != null) _controller.enabled = false;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void RespawnedClientRpc(Vector3 pos, Quaternion rot)
        {
            // Re-enable physics and the NetworkTransform sync channel on all clients
            SetPhysicsState(true);

            if (_controller != null)
            {
                _controller.enabled = false;
                transform.SetPositionAndRotation(pos, rot);
                _controller.enabled = true;
            }
            else
            {
                transform.SetPositionAndRotation(pos, rot);
            }
        }
    }
}