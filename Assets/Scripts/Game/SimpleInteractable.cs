using Fusion;
using UnityEngine;
using UnityEngine.Events;

namespace Projectiles
{
    /// <summary>
    /// A simple component to place on objects you want players to be able to look at and press 'E' to interact.
    /// Make sure the object is on the 'Interaction' Layer or 'Default' layer with a valid collider!
    /// </summary>
    public class SimpleInteractable : NetworkBehaviour, IInteractable
    {
        [Tooltip("The text that could be shown in the UI when looking at this object.")]
        public string InteractionText = "Interact";
        
        [Tooltip("Unity Event triggered when a player interacts with this object.")]
        public UnityEvent OnInteracted;

        public string GetInteractionText()
        {
            return InteractionText;
        }

        public void OnInteract(PlayerAgent interactor)
        {
            // You can use the interactor parameter to give items, deal damage, etc.
            Debug.Log($"[SimpleInteractable] {interactor.gameObject.name} pressed E on {gameObject.name}!");
            
            // Note: In multiplayer, standard UnityEvents are only invoked locally for the peer who executes it here.
            // If you need it synced for all players (like a door opening), use a Networked property, or an RPC.
            OnInteracted?.Invoke();
        }
    }
}