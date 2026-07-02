using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GameMP.AI
{
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(NavMeshAgent))]
    public class AICrew : NetworkBehaviour, IDamageable, IHealth
    {
        [SerializeField] private float maxHealth = 30f;
        [SerializeField] private float fleeDistance = 15f;

        public NetworkVariable<float> Health = new(30f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public float CurrentHealth => Health.Value;
        public float MaxHealth => maxHealth;
        public bool IsDead => _isDead;
        public event System.Action<float, float> OnHealthChanged;

        private NavMeshAgent _agent;
        private bool _isPanicked;
        private bool _isDead;

        private void Awake() => _agent = GetComponent<NavMeshAgent>();

        public override void OnNetworkSpawn()
        {
            if (IsServer) Health.Value = maxHealth;
            _agent.enabled = false;
            Health.OnValueChanged += (_, current) => OnHealthChanged?.Invoke(current, maxHealth);
        }

        private void Update()
        {
            if (!IsServer || _isDead) return;

            // Keep the agent disabled while calm so it moves smoothly with the ship
            if (!_isPanicked && _agent.enabled)
            {
                _agent.enabled = false;
            }
        }

        public void Panic(Vector3 fleeFromPosition)
        {
            if (!IsServer || _isDead) return;
            _isPanicked = true;

            if (!_agent.enabled) _agent.enabled = true;

            // Compute a flee vector pointing away from the player
            Vector3 fleeDir = (transform.position - fleeFromPosition).normalized;
            Vector3 fleeTarget = transform.position + fleeDir * fleeDistance;

            if (NavMesh.SamplePosition(fleeTarget, out NavMeshHit hit, fleeDistance, NavMesh.AllAreas))
            {
                if (_agent.isOnNavMesh) _agent.SetDestination(hit.position);
            }
        }

        public void ResetToIdle()
        {
            if (!IsServer || _isDead) return;
            _isPanicked = false;
            if (_agent.isActiveAndEnabled) _agent.ResetPath();
            _agent.enabled = false; // Switch back to ship-attached mode
        }

        public void ApplyDamage(float amount, ulong instigatorClientId)
        {
            if (!IsServer || _isDead) return;
            Health.Value = Mathf.Max(0f, Health.Value - amount);
            if (Health.Value <= 0f) Die();
        }

        public void Die()
        {
            if (!IsServer || _isDead) return;
            _isDead = true;
            if (NetworkObject.IsSpawned) NetworkObject.Despawn();
        }
    }
}