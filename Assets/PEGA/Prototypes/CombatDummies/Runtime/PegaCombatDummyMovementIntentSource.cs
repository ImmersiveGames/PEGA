using PEGA.Movement.Actor;
using UnityEngine;

namespace PEGA.Prototypes.CombatDummies
{
    /// <summary>Neutral movement intent used by the temporary stationary combat target.</summary>
    [DisallowMultipleComponent]
    public sealed class PegaCombatDummyMovementIntentSource : MonoBehaviour, IPegaPlanarMovementIntentSource
    {
        public bool TryGetIntent(float deltaTime, out PegaPlanarMovementIntent intent)
        {
            intent = PegaPlanarMovementIntent.Zero;
            return true;
        }
    }
}
