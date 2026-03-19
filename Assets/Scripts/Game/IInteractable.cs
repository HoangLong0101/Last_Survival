namespace Projectiles
{
    /// <summary>
    /// Interface for objects that can be interacted with by players using a raycast.
    /// </summary>
    public interface IInteractable
    {
        string GetInteractionText();
        void OnInteract(PlayerAgent interactor);
    }
}
