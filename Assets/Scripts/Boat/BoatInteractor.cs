using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameMP.Boat
{
    /// <summary>
    /// Attached to the player. Presses E to board/exit a nearby boat.
    ///
    /// State machine:
    ///   None -> (press E) -> send request to server -> once server confirms -> Driving / Passenger
    ///   Driving / Passenger -> (press E) -> send exit request to server -> once confirmed -> None
    ///
    /// State only changes once the server sends ConfirmSeat / ConfirmExit (no optimistic state).
    /// </summary>
    public class BoatInteractor : NetworkBehaviour
    {
        [SerializeField] private float interactRange = 3.5f;
        [SerializeField] private LayerMask boatLayer;

        private enum SeatState { None, Driving, Passenger }
        private SeatState _state = SeatState.None;
        private Boat _currentBoat;
        private int _currentPassengerSeatIndex = -1;
        private bool _requestPending; // Request sent, waiting for confirmation - prevents double sending.

        // Triggered by the PlayerInput "Interact" action (E key).
        public void OnInteract(InputValue value)
        {
            Debug.Log($"[BoatInteractor] OnInteract: value.isPressed={value.isPressed}, IsOwner={IsOwner}, _requestPending={_requestPending}");

            if (!IsOwner || !value.isPressed || _requestPending) return;

            if (_state != SeatState.None)
            {
                Debug.Log($"[BoatInteractor] OnInteract: exiting boat (state={_state})");
                SendExitRequest();
            }
            else
            {
                Debug.Log("[BoatInteractor] OnInteract: trying to enter nearby boat");
                TryEnterNearbyBoat();
            }
        }

        private void TryEnterNearbyBoat()
        {
            Collider[] hits = Physics.OverlapSphere(transform.position, interactRange, boatLayer);
            if (hits.Length == 0) return;

            Boat boat = hits[0].GetComponentInParent<Boat>();
            if (boat == null) return;

            _requestPending = true;
            _currentBoat = boat; // Tentative; if the server rejects, OnSeatConfirmed is never called and this gets cleared.

            if (boat.DriverClientId.Value == ulong.MaxValue)
            {
                boat.RequestEnterDriverSeatServerRpc();
            }
            else
            {
                // If a driver is present, sit in the lowest-index free passenger seat.
                boat.RequestEnterPassengerSeatServerRpc(0);
            }

            // Safety: clear the pending flag after 3 seconds if the server never responds.
            Invoke(nameof(ClearPendingIfNotConfirmed), 3f);
        }

        private void SendExitRequest()
        {
            if (_currentBoat == null) return;
            _requestPending = true;

            if (_state == SeatState.Driving)
                _currentBoat.RequestExitDriverSeatServerRpc();
            else
                _currentBoat.RequestExitPassengerSeatServerRpc(_currentPassengerSeatIndex);
        }

        // ---- Called by Boat.cs (once the server has confirmed) ----

        /// <summary>The server confirmed the seat; update state.</summary>
        public void OnSeatConfirmed(Boat boat, SeatType type, int seatIndex)
        {
            CancelInvoke(nameof(ClearPendingIfNotConfirmed));
            _requestPending = false;
            _currentBoat = boat;
            _currentPassengerSeatIndex = seatIndex;
            _state = type == SeatType.Driver ? SeatState.Driving : SeatState.Passenger;
        }

        /// <summary>The server confirmed the exit; reset state.</summary>
        public void OnExitConfirmed()
        {
            CancelInvoke(nameof(ClearPendingIfNotConfirmed));
            _requestPending = false;
            _currentBoat = null;
            _currentPassengerSeatIndex = -1;
            _state = SeatState.None;
        }

        private void ClearPendingIfNotConfirmed()
        {
            // The server never responded (network error, seat already taken, etc.) -> cancel pending.
            if (_requestPending)
            {
                _requestPending = false;
                _currentBoat = null;
            }
        }
    }
}
