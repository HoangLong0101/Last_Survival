using Fusion;
using UnityEngine;

namespace Projectiles
{
    public class HealthPickup : NetworkBehaviour
    {
        public float healAmount = 20f;

        // In Fusion, OnTriggerEnter works fine locally on the Host/Server 
        // to detect when a player walks into the pickup.
        private void OnTriggerEnter(Collider other)
        {
            // Only the server/host should process the pickup logic and network it
            if (HasStateAuthority == false) 
                return;

            // Check if the object that collided has a Health component
            Health playerHealth = other.GetComponentInParent<Health>();

            if (playerHealth != null && playerHealth.IsAlive && playerHealth.CurrentHealth < playerHealth.MaxHealth)
            {
                Debug.Log("Player picked up health! Healing...");

                // Create a HitData package specifically for Healing
                var healData = new HitData
                {
                    Action = EHitAction.Heal,
                    Amount = healAmount,
                    Position = transform.position,
                    Target = playerHealth,
                    InstigatorRef = Object.InputAuthority,
                    Instigator = playerHealth,
                    HitType = EHitType.Suicide // Used as a generic "self" hit 
                };

                // Process the heal through the central utility so effects/hit queues update
                HitUtility.ProcessHit(ref healData);

                // Despawn the health pack so no one else can grab it
                Runner.Despawn(Object);
            }
        }
    }
}
