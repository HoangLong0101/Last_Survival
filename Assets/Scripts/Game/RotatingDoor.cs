using Fusion;
using UnityEngine;

namespace Projectiles
{
    /// <summary>
    /// A networked door that rotates to open or close on a hinge when interacted with.
    /// </summary>
    public class RotatingDoor : NetworkBehaviour, IInteractable
    {
        [Header("Door Settings")]
        [Tooltip("The hinge object to rotate. If left empty, it will rotate the object this script is attached to.")]
        [SerializeField] private Transform _doorHinge;

        [Tooltip("The rotation offset when the door is fully open (e.g. 90 degrees on the Y axis).")]
        [SerializeField] private Vector3 _openRotation = new Vector3(0, 90f, 0);
        
        [Tooltip("The speed at which the door opens and closes.")]
        [SerializeField] private float _openSpeed = 5f;

        [Networked]
        public NetworkBool IsOpen { get; set; }

        private Quaternion _closedRotation;
        private Quaternion _targetOpenRotation;

        public override void Spawned()
        {
            // If no hinge transform is assigned, default to itself
            if (_doorHinge == null) _doorHinge = transform;

            // Record the initial rotation as closed and calculate the open rotation.
            _closedRotation = _doorHinge.rotation;
            _targetOpenRotation = _closedRotation * Quaternion.Euler(_openRotation);
        }

        public override void FixedUpdateNetwork()
        {
            if (_doorHinge == null) return;

            // Smoothly rotate the door to the target rotation based on its networked state
            Quaternion targetRotation = IsOpen ? _targetOpenRotation : _closedRotation;
            _doorHinge.rotation = Quaternion.Slerp(_doorHinge.rotation, targetRotation, Runner.DeltaTime * _openSpeed);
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
            // Toggle the networked boolean. Replicates to all clients.
            IsOpen = !IsOpen;
        }
    }
}
