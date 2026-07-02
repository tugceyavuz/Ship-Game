using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace GameMP.AI
{
    public enum ShipState : byte { Patrolling, Alarmed, Destroyed }

    [RequireComponent(typeof(NetworkObject))]
    public class AIShip : NetworkBehaviour
    {
        [Header("Gemi Hareket Ayarları")]
        [SerializeField] private float patrolSpeed = 3f;
        [SerializeField] private Transform[] patrolPoints;
        [SerializeField] private float detectionRadius = 25f;

        [Header("AI Takibi (Editörden Atayın)")]
        [SerializeField] private List<AICrew> crewList = new();
        [SerializeField] private List<AIGuard> guardList = new();

        [Header("Loot")]
        [SerializeField] private GameObject lootChestPrefab;
        [SerializeField] private Transform lootSpawnPoint;

        public NetworkVariable<ShipState> State = new(ShipState.Patrolling, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private int _currentPatrolIndex = 0;
        private bool _lootSpawned = false;

        private void Update()
        {
            // Do nothing once the ship has stopped (Destroyed state)
            if (!IsServer || State.Value == ShipState.Destroyed) return;

            DetectPlayers();
            CheckEnemiesAndSpawnLoot();

            switch (State.Value)
            {
                case ShipState.Patrolling:
                    PatrolUpdate();
                    break;
                case ShipState.Alarmed:
                    // The ship stops or slows down while alarmed
                    break;
            }
        }

        private void DetectPlayers()
        {
            if (NetworkManager.Singleton == null) return;

            bool playerDetected = false;
            Transform targetPlayer = null;

            foreach (var client in NetworkManager.Singleton.ConnectedClientsList)
            {
                if (client.PlayerObject == null) continue;

                Transform pTransform = client.PlayerObject.transform;
                var health = pTransform.GetComponent<IHealth>();
                if (health != null && health.IsDead) continue;

                float dist = Vector3.Distance(transform.position, pTransform.position);
                if (dist <= detectionRadius)
                {
                    playerDetected = true;
                    targetPlayer = pTransform;
                    break;
                }
            }

            if (playerDetected)
            {
                if (State.Value == ShipState.Patrolling)
                {
                    State.Value = ShipState.Alarmed;
                }
                AlertCrewAndGuards(targetPlayer.position);
            }
            else
            {
                if (State.Value == ShipState.Alarmed)
                {
                    State.Value = ShipState.Patrolling;
                    ResetCrewAndGuards();
                }
            }
        }

        private void PatrolUpdate()
        {
            if (patrolPoints == null || patrolPoints.Length == 0) return;

            Transform targetPoint = patrolPoints[_currentPatrolIndex];
            transform.position = Vector3.MoveTowards(transform.position, targetPoint.position, patrolSpeed * Time.deltaTime);

            Vector3 dir = (targetPoint.position - transform.position).normalized;
            if (dir != Vector3.zero)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z)), Time.deltaTime * 2f);
            }

            if (Vector3.Distance(transform.position, targetPoint.position) < 2f)
            {
                _currentPatrolIndex = (_currentPatrolIndex + 1) % patrolPoints.Length;
            }
        }

        private void AlertCrewAndGuards(Vector3 threatPos)
        {
            foreach (var guard in guardList)
            {
                if (guard != null && !guard.IsDead) guard.Alert(threatPos);
            }

            foreach (var c in crewList)
            {
                if (c != null && !c.IsDead) c.Panic(threatPos);
            }
        }

        private void ResetCrewAndGuards()
        {
            foreach (var guard in guardList)
            {
                if (guard != null && !guard.IsDead) guard.ResetToIdle();
            }

            foreach (var c in crewList)
            {
                if (c != null && !c.IsDead) c.ResetToIdle();
            }
        }

        private void CheckEnemiesAndSpawnLoot()
        {
            if (_lootSpawned) return;

            // Remove dead or despawned AI entries from the lists
            crewList.RemoveAll(c => c == null || c.IsDead);
            guardList.RemoveAll(g => g == null || g.IsDead);

            // If every bot in the lists is dead
            if (crewList.Count == 0 && guardList.Count == 0)
            {
                _lootSpawned = true;
                State.Value = ShipState.Destroyed; // Stops the ship (halts Update logic)
                SpawnLoot();
            }
        }

        private void SpawnLoot()
        {
            if (!IsServer || lootChestPrefab == null) return;
            Vector3 spawnPos = lootSpawnPoint != null ? lootSpawnPoint.position : transform.position;
            GameObject chestInstance = Instantiate(lootChestPrefab, spawnPos, Quaternion.identity);
            var netObj = chestInstance.GetComponent<NetworkObject>();
            if (netObj != null) netObj.Spawn();
        }
    }
}