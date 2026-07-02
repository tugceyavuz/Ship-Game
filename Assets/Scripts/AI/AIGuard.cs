using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GameMP.AI
{
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(NavMeshAgent))]
    public class AIGuard : NetworkBehaviour, IDamageable, IHealth
    {
        private enum GuardState { Idle, Combat, Dead }

        [Header("Can/Hız")]
        [SerializeField] private float maxHealth = 60f;

        [Header("Ateş/Menzil")]
        [SerializeField] private float fireRange = 18f;
        [SerializeField] private float fireRate = 1f;
        [SerializeField] private float damagePerShot = 10f;
        [SerializeField] private LayerMask losBlockMask; // Make sure the bot layer is NOT selected here!
        [SerializeField] private Transform firePoint;

        [Header("Görsel Efektler")]
        [SerializeField] private GameObject tracerPrefab;

        public NetworkVariable<float> Health = new(60f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public float CurrentHealth => Health.Value;
        public float MaxHealth => maxHealth;
        public bool IsDead => _state == GuardState.Dead;
        public event System.Action<float, float> OnHealthChanged;

        private NavMeshAgent _agent;
        private GuardState _state = GuardState.Idle;
        private Transform _targetPlayer;
        private float _fireTimer;

        private void Awake() => _agent = GetComponent<NavMeshAgent>();

        public override void OnNetworkSpawn()
        {
            if (IsServer) Health.Value = maxHealth;
            _agent.enabled = false; // Disabled at start so it can move with the ship
            Health.OnValueChanged += (_, current) => OnHealthChanged?.Invoke(current, maxHealth);
        }

        private void Update()
        {
            if (!IsServer || _state == GuardState.Dead) return;

            if (_state == GuardState.Idle)
            {
                if (_agent.enabled) _agent.enabled = false;
                return;
            }

            // ---------- COMBAT MODE ----------
            if (_targetPlayer == null)
            {
                ResetToIdle();
                return;
            }

            if (!_agent.enabled) _agent.enabled = true;

            float dist = Vector3.Distance(transform.position, _targetPlayer.position);

            // Continuously move toward and update the destination
            if (_agent.isOnNavMesh)
            {
                _agent.SetDestination(_targetPlayer.position);
            }

            // Face the target
            transform.LookAt(new Vector3(_targetPlayer.position.x, transform.position.y, _targetPlayer.position.z));

            // Fire if in range
            if (dist <= fireRange && HasLineOfSight(_targetPlayer))
            {
                _fireTimer -= Time.deltaTime;
                if (_fireTimer <= 0f)
                {
                    _fireTimer = 1f / fireRate;
                    FireAt(_targetPlayer);
                }
            }
        }

        public void Alert(Vector3 threatPos)
        {
            if (_state == GuardState.Dead) return;
            _state = GuardState.Combat;

            // Select the nearest live player as target
            if (_targetPlayer == null && NetworkManager.Singleton != null)
            {
                float minDist = float.MaxValue;
                foreach (var client in NetworkManager.Singleton.ConnectedClientsList)
                {
                    if (client.PlayerObject == null) continue;
                    float d = Vector3.Distance(transform.position, client.PlayerObject.transform.position);
                    if (d < minDist)
                    {
                        minDist = d;
                        _targetPlayer = client.PlayerObject.transform;
                    }
                }
            }
        }

        public void ResetToIdle()
        {
            if (_state == GuardState.Dead) return;
            _state = GuardState.Idle;
            _targetPlayer = null;
            if (_agent.isActiveAndEnabled) _agent.ResetPath();
            _agent.enabled = false;
        }

        private bool HasLineOfSight(Transform target)
        {
            Vector3 origin = firePoint != null ? firePoint.position : transform.position;
            Vector3 targetCenter = target.position + Vector3.up * 1f; // Aim at the player's torso
            Vector3 dir = targetCenter - origin;

            if (Physics.Raycast(origin, dir.normalized, out RaycastHit hit, dir.magnitude, losBlockMask))
            {
                if (hit.transform != target && !hit.transform.IsChildOf(target))
                {
                    return false; // Hit some other solid object
                }
            }
            return true;
        }

        private void FireAt(Transform target)
        {
            var damageable = target.GetComponentInParent<IDamageable>();
            damageable?.ApplyDamage(damagePerShot, ulong.MaxValue);

            Vector3 origin = firePoint != null ? firePoint.position : transform.position;
            PlayFireEffectClientRpc(origin, target.position);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlayFireEffectClientRpc(Vector3 origin, Vector3 targetPos)
        {
            if (tracerPrefab != null)
            {
                GameObject tracerObj = Instantiate(tracerPrefab, origin, Quaternion.identity);
                if (tracerObj.TryGetComponent<GameMP.Visuals.VisualTracer>(out var tracer))
                {
                    tracer.Initialize(origin, targetPos);
                }
            }
        }

        public void ApplyDamage(float amount, ulong instigatorClientId)
        {
            if (!IsServer || _state == GuardState.Dead) return;
            Health.Value = Mathf.Max(0f, Health.Value - amount);
            if (Health.Value <= 0f)
            {
                _state = GuardState.Dead;
                Despawn();
            }
        }


        public void Despawn() { if (IsServer && NetworkObject.IsSpawned) NetworkObject.Despawn(); }
    }
}