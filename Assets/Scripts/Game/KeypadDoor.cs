using Fusion;
using UnityEngine;

namespace Projectiles
{
    /// <summary>
    /// A networked door that can be opened or closed by interacting with it (e.g. via a keypad).
    /// </summary>
    public class KeypadDoor : NetworkBehaviour, IInteractable
    {
        [Header("Door Settings")]
        [Tooltip("The actual door object to move. If left empty, it will move the object this script is attached to.")]
        [SerializeField] private Transform _doorTransform;

        [Tooltip("How much the door moves when it opens")]
        [SerializeField] private Vector3 _openPositionOffset = new Vector3(0, 3f, 0);
        
        [Tooltip("The speed at which the door opens and closes")]
        [SerializeField] private float _openSpeed = 5f;

        [Networked]
        public NetworkBool IsOpen { get; set; }

        private Vector3 _closedPosition;
        private Vector3 _openPosition;

        public override void Spawned()
        {
            // If no door transform is assigned, default to itself
            if (_doorTransform == null) _doorTransform = transform;

            // Record the initial position as closed and calculate the open position.
            _closedPosition = _doorTransform.position;
            _openPosition = _closedPosition + _openPositionOffset;
        }

        public override void FixedUpdateNetwork()
        {
            if (_doorTransform == null) return;

            // Smoothly move the door to the target position based on its networked state
            Vector3 targetPosition = IsOpen ? _openPosition : _closedPosition;
            _doorTransform.position = Vector3.Lerp(_doorTransform.position, targetPosition, Runner.DeltaTime * _openSpeed);
        }

        public string GetInteractionText()
        {
            return IsOpen ? "E - Close Door" : "E - Open Door";
        }

        public void OnInteract(PlayerAgent interactor)
        {
            // The interaction is initiated on the client. 
            // We use an RPC to ask the server (State Authority) to change the networked state of the door.
            RpcToggleDoor();
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RpcToggleDoor()
        {
            // Toggle the networked boolean. 
            // Since it's a [Networked] property, the change will replicate to all clients automatically.
            IsOpen = !IsOpen;
        }
    }
}
