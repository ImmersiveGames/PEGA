using Immersive.Framework.Actors;
using PEGA.Attacks.Runtime;
using UnityEngine;

namespace PEGA.Prototypes.CombatDummies
{
    /// <summary>Temporary contact trigger that requests the shared Actor attack mechanic.</summary>
    [DisallowMultipleComponent]
    public sealed class PegaCombatDummyContactAttack : MonoBehaviour
    {
        private PegaActorAttackMechanic _attackMechanic;
        private ActorOccurrenceQueryBinding _recognitionQuery;
        private bool _recognitionQueryBound;

        private void Awake()
        {
            _attackMechanic = GetComponentInParent<PegaActorAttackMechanic>();
            _recognitionQuery = GetComponentInParent<ActorOccurrenceQueryBinding>();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null || other.GetComponentInParent<PlayerActorDeclaration>() == null ||
                !EnsureRecognitionQuery()) return;

            CharacterController playerController = other.GetComponentInParent<CharacterController>();
            Vector3 origin = _attackMechanic.GetComponent<CharacterController>().bounds.center;
            Vector3 target = playerController != null ? playerController.bounds.center : other.bounds.center;
            Vector3 direction = target - origin;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
                _attackMechanic.transform.rotation = Quaternion.LookRotation(direction);

            if (!_attackMechanic.TryStartAttack(PegaActorAttackIntent.Request))
                Debug.LogWarning("[PEGA Combat Dummy] Contact attack was rejected by the shared attack mechanic.", this);
        }

        private bool EnsureRecognitionQuery()
        {
            if (_attackMechanic == null || _recognitionQuery == null)
            {
                Debug.LogWarning("[PEGA Combat Dummy] Attacker requires its attack mechanic and Actor recognition query.", this);
                return false;
            }

            if (_recognitionQueryBound) return true;
            if (!_attackMechanic.TryBindRecognitionQuery(_recognitionQuery, out string diagnostic))
            {
                Debug.LogWarning($"[PEGA Combat Dummy] Could not bind Actor recognition: {diagnostic}", this);
                return false;
            }

            _recognitionQueryBound = true;
            return true;
        }
    }
}


