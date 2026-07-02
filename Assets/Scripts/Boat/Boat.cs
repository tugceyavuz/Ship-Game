using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameMP.Boat
{
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(NetworkTransform))]
    [RequireComponent(typeof(Rigidbody))]
    public class Boat : NetworkBehaviour
    {
        [Header("Koltuklar")]
        [SerializeField] private Transform driverSeat;
        [SerializeField] private Transform[] passengerSeats;

        [Header("Çıkış Noktası")]
        [SerializeField] private Transform exitPoint;

        [Header("Hareket")]
        [SerializeField] private float enginePower = 30f;
        [SerializeField] private float turnSpeed = 60f;

        private Rigidbody _rb;

        public NetworkVariable<ulong> DriverClientId = new(ulong.MaxValue,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly Dictionary<int, ulong> _passengerOccupants = new();

        // Current input values to be processed on the server
        private float _serverThrottle = 0f;
        private float _serverSteer = 0f;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();

            // Must NOT be kinematic, since the boat moves through the physics world
            _rb.isKinematic = false;
        }

        public override void OnNetworkSpawn()
        {
            // Only the server manages seat state (DriverClientId, _passengerOccupants),
            // so only the server should perform disconnect cleanup.
            if (IsServer && NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }

        /// <summary>
        /// Fired when a client (some other connected client, not the host itself) loses
        /// its connection. Netcode automatically despawns that client's PlayerObject
        /// (including its parent chain), BUT the Boat's own state (DriverClientId,
        /// _passengerOccupants) does not automatically sync with that, so we clean it up manually here.
        /// </summary>
        private void HandleClientDisconnected(ulong clientId)
        {
            if (DriverClientId.Value == clientId)
            {
                DriverClientId.Value = ulong.MaxValue;
                _serverThrottle = 0f;
                _serverSteer = 0f;
            }

            // Find the key first instead of removing while iterating the dictionary.
            int seatToFree = -1;
            foreach (var kvp in _passengerOccupants)
            {
                if (kvp.Value == clientId)
                {
                    seatToFree = kvp.Key;
                    break;
                }
            }
            if (seatToFree != -1)
            {
                _passengerOccupants.Remove(seatToFree);
            }
        }

        private void Update()
        {
            // Do nothing if the object hasn't spawned on the network or NetworkManager isn't active
            if (!IsSpawned || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) return;

            // If the local player is the driver, read input and send it to the server
            if (DriverClientId.Value == NetworkManager.Singleton.LocalClientId)
            {
                float throttle = 0f, steer = 0f;
                if (Keyboard.current != null)
                {
                    if (Keyboard.current.wKey.isPressed) throttle += 1f;
                    if (Keyboard.current.sKey.isPressed) throttle -= 1f;
                    if (Keyboard.current.dKey.isPressed) steer += 1f;
                    if (Keyboard.current.aKey.isPressed) steer -= 1f;
                }

                // Report input to the server via RPC
                SubmitDriverInputServerRpc(throttle, steer);
            }
        }

        private void FixedUpdate()
        {
            // Don't process physics movement if the network isn't active or this isn't the Server/Host
            if (!IsSpawned || !IsServer) return;

            // Slow down and stop the boat if there is no driver
            if (DriverClientId.Value == ulong.MaxValue)
            {
                _serverThrottle = 0f;
                _serverSteer = 0f;
            }

            float forwardSpeed = Vector3.Dot(_rb.linearVelocity, transform.forward);
            float turnModifier = Mathf.Lerp(0.4f, 1.0f, Mathf.Abs(forwardSpeed) / 2f);

            if (Mathf.Abs(_serverSteer) > 0.1f)
            {
                float targetRotationSpeed = _serverSteer * turnSpeed * turnModifier * Mathf.Deg2Rad;
                _rb.angularVelocity = new Vector3(0f, targetRotationSpeed, 0f);
            }
            else
            {
                _rb.angularVelocity = Vector3.MoveTowards(_rb.angularVelocity, Vector3.zero, Time.fixedDeltaTime * 5f);
            }

            if (Mathf.Abs(_serverThrottle) > 0.1f)
            {
                float targetSpeed = _serverThrottle * enginePower;
                float currentSpeed = Vector3.Dot(_rb.linearVelocity, transform.forward);
                float newSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, Time.fixedDeltaTime * enginePower * 0.5f);
                _rb.linearVelocity = transform.forward * newSpeed;
            }
            else
            {
                float currentSpeed = Vector3.Dot(_rb.linearVelocity, transform.forward);
                float newSpeed = Mathf.MoveTowards(currentSpeed, 0f, Time.fixedDeltaTime * 2f);
                _rb.linearVelocity = transform.forward * newSpeed;
            }

            Vector3 localVelocity = transform.InverseTransformDirection(_rb.linearVelocity);
            localVelocity.x = 0f;
            _rb.linearVelocity = transform.TransformDirection(localVelocity);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SubmitDriverInputServerRpc(float throttle, float steer, RpcParams rpcParams = default)
        {
            // Safety check: is the client sending this input actually the current driver?
            if (rpcParams.Receive.SenderClientId != DriverClientId.Value) return;

            _serverThrottle = throttle;
            _serverSteer = steer;
        }

        // ---------------------------- DRIVER ----------------------------

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestEnterDriverSeatServerRpc(RpcParams rpcParams = default)
        {
            ulong clientId = rpcParams.Receive.SenderClientId;

            if (DriverClientId.Value != ulong.MaxValue)
                return;

            if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out var client))
                return;

            NetworkObject playerNetObj = client.PlayerObject;
            if (playerNetObj == null)
                return;

            SetPlayerControllerStateClientRpc(playerNetObj, false);
            DisablePhysicsLocally(playerNetObj, false);

            // CRITICAL: Ownership is NOT transferred. The boat stays under server control.
            DriverClientId.Value = clientId;

            // worldPositionStays: true -> Unity recalculates local coordinates so the
            // object keeps its world position. With false, the pre-reparent world
            // position gets reinterpreted as the "local" value, making the object
            // appear teleported by its old world offset relative to the boat (this was the actual bug).
            if (!playerNetObj.TrySetParent(NetworkObject, worldPositionStays: true))
                return;

            if (driverSeat != null)
            {
                playerNetObj.transform.SetPositionAndRotation(driverSeat.position, driverSeat.rotation);
            }

            ConfirmSeatClientRpc(playerNetObj, clientId, SeatType.Driver, 0);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestExitDriverSeatServerRpc(RpcParams rpcParams = default)
        {
            ulong clientId = rpcParams.Receive.SenderClientId;

            if (DriverClientId.Value != clientId)
                return;

            if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out var client))
                return;

            NetworkObject playerNetObj = client.PlayerObject;
            if (playerNetObj == null)
                return;

            DriverClientId.Value = ulong.MaxValue;
            _serverThrottle = 0f;
            _serverSteer = 0f;

            playerNetObj.TrySetParent((Transform)null, worldPositionStays: true);

            // Step 1: First re-enable physics and NetworkTransform
            SetPlayerControllerStateClientRpc(playerNetObj, true);
            DisablePhysicsLocally(playerNetObj, true);

            // Step 2: Position on the server and clear the position history via Teleport (fixes the snap issue)
            if (exitPoint != null)
            {
                playerNetObj.transform.position = exitPoint.position;
                playerNetObj.transform.rotation = Quaternion.Euler(0f, playerNetObj.transform.rotation.eulerAngles.y, 0f);

                var netTransform = playerNetObj.GetComponent<NetworkTransform>();
                if (netTransform != null)
                {
                    netTransform.enabled = true; // Make sure it's enabled
                    netTransform.Teleport(exitPoint.position, exitPoint.rotation, playerNetObj.transform.localScale);
                }
            }

            ConfirmExitClientRpc(playerNetObj, clientId, SeatType.Driver, 0);
        }


        // ---------------------------- PASSENGER ----------------------------

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestEnterPassengerSeatServerRpc(int seatIndex, RpcParams rpcParams = default)
        {
            ulong clientId = rpcParams.Receive.SenderClientId;

            if (passengerSeats == null || seatIndex < 0 || seatIndex >= passengerSeats.Length) return;
            if (_passengerOccupants.ContainsKey(seatIndex)) return;
            if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out var client)) return;

            NetworkObject playerNetObj = client.PlayerObject;
            if (playerNetObj == null) return;

            SetPlayerControllerStateClientRpc(playerNetObj, false);
            DisablePhysicsLocally(playerNetObj, false);

            if (!playerNetObj.TrySetParent(NetworkObject, worldPositionStays: true)) return;

            Transform seat = passengerSeats[seatIndex];
            if (seat != null)
            {
                playerNetObj.transform.position = seat.position;
                playerNetObj.transform.rotation = seat.rotation;
            }

            _passengerOccupants[seatIndex] = clientId;

            ConfirmSeatClientRpc(playerNetObj, clientId, SeatType.Passenger, seatIndex);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestExitPassengerSeatServerRpc(int seatIndex, RpcParams rpcParams = default)
        {
            ulong clientId = rpcParams.Receive.SenderClientId;
            if (!_passengerOccupants.TryGetValue(seatIndex, out ulong occupant) || occupant != clientId) return;
            if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out var client)) return;

            NetworkObject playerNetObj = client.PlayerObject;
            if (playerNetObj == null) return;

            playerNetObj.TrySetParent((Transform)null, worldPositionStays: true);

            // Step 1: First re-enable physics and NetworkTransform
            SetPlayerControllerStateClientRpc(playerNetObj, true);
            DisablePhysicsLocally(playerNetObj, true);

            // Step 2: Position on the server and clear the position history via Teleport
            if (exitPoint != null)
            {
                playerNetObj.transform.position = exitPoint.position;
                playerNetObj.transform.rotation = Quaternion.Euler(0f, playerNetObj.transform.rotation.eulerAngles.y, 0f);

                var netTransform = playerNetObj.GetComponent<NetworkTransform>();
                if (netTransform != null)
                {
                    netTransform.enabled = true;
                    netTransform.Teleport(exitPoint.position, exitPoint.rotation, playerNetObj.transform.localScale);
                }
            }

            _passengerOccupants.Remove(seatIndex);

            ConfirmExitClientRpc(playerNetObj, clientId, SeatType.Passenger, seatIndex);
        }

        private void DisablePhysicsLocally(NetworkObject playerNetObj, bool enabled)
        {
            var colliders = playerNetObj.GetComponentsInChildren<Collider>(true);
            foreach (var col in colliders)
            {
                col.enabled = enabled;
            }

            var playerRb = playerNetObj.GetComponent<Rigidbody>();
            if (playerRb != null)
            {
                playerRb.isKinematic = !enabled;
                playerRb.detectCollisions = enabled;
            }

            var netTransform = playerNetObj.GetComponent<NetworkTransform>();
            if (netTransform != null)
            {
                netTransform.enabled = enabled;
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SetPlayerControllerStateClientRpc(NetworkObjectReference playerNetObjRef, bool enabled)
        {
            // Netcode automatically resolves the NetworkObjectReference to the local scene's NetworkObject
            if (!playerNetObjRef.TryGet(out NetworkObject playerObj)) return;

            // Toggle collisions on/off
            var colliders = playerObj.GetComponentsInChildren<Collider>(true);
            foreach (var col in colliders)
            {
                col.enabled = enabled;
            }

            var playerRb = playerObj.GetComponent<Rigidbody>();
            if (playerRb != null)
            {
                playerRb.isKinematic = !enabled;
                playerRb.detectCollisions = enabled;
            }

            // NetworkTransform sync state
            var netTransform = playerObj.GetComponent<NetworkTransform>();
            if (netTransform != null)
            {
                netTransform.enabled = enabled;
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ConfirmSeatClientRpc(NetworkObjectReference playerNetObjRef, ulong targetClientId, SeatType type, int seatIndex)
        {
            if (!playerNetObjRef.TryGet(out NetworkObject playerNetObj))
                return;

            // IMPORTANT: This fix must run on ALL clients (not just the one sitting down).
            // Since NetworkTransform is disabled while seated, no other mechanism corrects
            // the position drift that can occur during reparenting (worldPositionStays
            // behavior). Observing clients also see their own copy of this player,
            // so everyone needs the correction.
            Transform seat = type == SeatType.Driver ? driverSeat : passengerSeats[seatIndex];
            if (seat != null)
            {
                playerNetObj.transform.SetPositionAndRotation(seat.position, seat.rotation);
            }

            // The state machine (enter/exit input state) should only be updated
            // on the seated client's own object.
            if (NetworkManager.Singleton.LocalClientId != targetClientId)
                return;

            playerNetObj.GetComponent<BoatInteractor>()
                ?.OnSeatConfirmed(this, type, seatIndex);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ConfirmExitClientRpc(NetworkObjectReference playerNetObjRef, ulong targetClientId, SeatType type, int seatIndex)
        {
            if (!playerNetObjRef.TryGet(out NetworkObject playerNetObj))
                return;

            // Briefly disable the CharacterController on clients while teleporting (avoids physics collisions)
            var controller = playerNetObj.GetComponent<CharacterController>();
            if (controller != null)
            {
                controller.enabled = false;
                if (exitPoint != null)
                {
                    playerNetObj.transform.position = exitPoint.position;
                    playerNetObj.transform.rotation = Quaternion.Euler(0f, playerNetObj.transform.rotation.eulerAngles.y, 0f);
                }
                controller.enabled = true;
            }
            else
            {
                if (exitPoint != null)
                {
                    playerNetObj.transform.position = exitPoint.position;
                    playerNetObj.transform.rotation = Quaternion.Euler(0f, playerNetObj.transform.rotation.eulerAngles.y, 0f);
                }
            }

            if (NetworkManager.Singleton.LocalClientId != targetClientId)
                return;

            playerNetObj.GetComponent<BoatInteractor>()
                ?.OnExitConfirmed();
        }

        public void ForceEjectPlayer(ulong clientId, bool isDying = false)
        {
            if (!IsServer) return;

            // 1. Clear the driver seat if occupied
            if (DriverClientId.Value == clientId)
            {
                DriverClientId.Value = ulong.MaxValue;
                _serverThrottle = 0f;
                _serverSteer = 0f;

                if (NetworkManager.ConnectedClients.TryGetValue(clientId, out var client) && client.PlayerObject != null)
                {
                    NetworkObject playerNetObj = client.PlayerObject;

                    // Break the hierarchy link (required for Unity's hierarchy)
                    playerNetObj.TrySetParent((Transform)null, worldPositionStays: true);

                    if (isDying)
                    {
                        // IF DYING: Only reset the state machine (do not touch physics or position!)
                        ResetBoatInteractorClientRpc(playerNetObj, clientId);
                    }
                    else
                    {
                        SetPlayerControllerStateClientRpc(playerNetObj, true);
                        DisablePhysicsLocally(playerNetObj, true);
                        ConfirmExitClientRpc(playerNetObj, clientId, SeatType.Driver, 0);
                    }
                }
            }

            // 2. Clear any occupied passenger seats
            int seatToFree = -1;
            foreach (var kvp in _passengerOccupants)
            {
                if (kvp.Value == clientId)
                {
                    seatToFree = kvp.Key;
                    break;
                }
            }

            if (seatToFree != -1)
            {
                _passengerOccupants.Remove(seatToFree);
                if (NetworkManager.ConnectedClients.TryGetValue(clientId, out var client) && client.PlayerObject != null)
                {
                    NetworkObject playerNetObj = client.PlayerObject;

                    // Break the hierarchy link
                    playerNetObj.TrySetParent((Transform)null, worldPositionStays: true);

                    if (isDying)
                    {
                        // IF DYING: Only reset the state machine
                        ResetBoatInteractorClientRpc(playerNetObj, clientId);
                    }
                    else
                    {
                        SetPlayerControllerStateClientRpc(playerNetObj, true);
                        DisablePhysicsLocally(playerNetObj, true);
                        ConfirmExitClientRpc(playerNetObj, clientId, SeatType.Passenger, seatToFree);
                    }
                }
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ResetBoatInteractorClientRpc(NetworkObjectReference playerNetObjRef, ulong targetClientId)
        {
            if (!playerNetObjRef.TryGet(out NetworkObject playerNetObj)) return;

            // Only runs on the dying player's own machine
            if (NetworkManager.Singleton.LocalClientId != targetClientId) return;

            // Clears only the state machine, without touching position or physics
            playerNetObj.GetComponent<BoatInteractor>()?.OnExitConfirmed();
        }
    }

    public enum SeatType : byte { Driver, Passenger }
}