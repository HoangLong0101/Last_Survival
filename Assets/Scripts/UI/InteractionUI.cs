using UnityEngine;
using TMPro;

namespace Projectiles.UI
{
    /// <summary>
    /// Displays interaction text when the player is looking at an IInteractable.
    /// Attach this to a UI Canvas and link a TextMeshProUGUI component.
    /// </summary>
    public class InteractionUI : UIBehaviour
    {
        [SerializeField] private TextMeshProUGUI _interactionText;
        [SerializeField] private GameObject _interactionPanel;

        private PlayerAgent _localPlayer;

        private void Update()
        {
            if (_localPlayer == null)
            {
                if (GameUI != null && GameUI.Context != null)
                {
                    _localPlayer = GameUI.Context.LocalAgent;
                }

                if (_localPlayer == null)
                {
                    var agents = FindObjectsOfType<PlayerAgent>();
                    foreach (var agent in agents)
                    {
                        if (agent != null && agent.HasInputAuthority)
                        {
                            _localPlayer = agent;
                            break;
                        }
                    }
                }
            }

            if (_localPlayer == null || _localPlayer.Health == null || _localPlayer.Health.IsAlive == false)
            {
                if (_interactionPanel != null) _interactionPanel.SetActive(false);
                if (_interactionText != null) _interactionText.text = string.Empty;
                return;
            }

            var interactable = _localPlayer.FocusedInteractable;
            if (interactable != null)
            {
                if (_interactionPanel != null) _interactionPanel.SetActive(true);
                if (_interactionText != null) _interactionText.text = interactable.GetInteractionText();
            }
            else
            {
                if (_interactionPanel != null) _interactionPanel.SetActive(false);
                if (_interactionText != null) _interactionText.text = string.Empty;
            }
        }
    }
}