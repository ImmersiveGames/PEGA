using Immersive.Framework.Actors;
using Immersive.Foundation.Events;
using PEGA.Attacks.Runtime;
using PEGA.Movement.Actor;
using UnityEngine;

namespace PEGA.Prototypes.CombatDummies
{
    /// <summary>
    /// TEMPORARY combat target feedback. Listens to the selected Player's
    /// resolved attacks and moves this test Actor only when it was hit.
    /// Also supplies a neutral movement intent to the shared movement mechanic.
    /// Remove with the CombatDummies prototype after testing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PegaCombatDummyKnockbackFeedback : MonoBehaviour, IPegaPlanarMovementIntentSource
    {
        [SerializeField]
        [Tooltip("Framework Actor reference for the Player whose confirmed attacks can move this dummy.")]
        private ActorOccurrenceReferenceBinding playerActorReference;

        [SerializeField, Min(0.01f)]
        [Tooltip("Distance this dummy recedes after a confirmed Player hit, in meters.")]
        private float knockbackDistanceMeters = 0.45f;

        [SerializeField, Min(0.01f)]
        [Tooltip("Duration of the dummy's knockback after a confirmed Player hit, in seconds.")]
        private float knockbackDurationSeconds = 0.20f;

        private PegaActorMovementMechanic _movement;
        private PegaActorAttackMechanic _playerAttackMechanic;
        private IEventBinding _playerResolutionBinding;

        private void Awake()
        {
            playerActorReference = playerActorReference != null
                ? playerActorReference
                : GetComponent<ActorOccurrenceReferenceBinding>();
            _movement = GetComponent<PegaActorMovementMechanic>();
        }

        private void OnEnable()
        {
            if (playerActorReference == null)
            {
                Debug.LogWarning(
                    "[PEGA Combat Dummy] Target requires an ActorOccurrenceReferenceBinding for the Player slot.",
                    this);
                return;
            }

            playerActorReference.Changed -= OnPlayerReferenceChanged;
            playerActorReference.Changed += OnPlayerReferenceChanged;
            RefreshPlayerAttackBinding();
        }

        private void Update()
        {
            // The Framework reference can first become available without an
            // initial Changed event. Retry until it resolves, then follow changes.
            if (_playerAttackMechanic == null)
            {
                RefreshPlayerAttackBinding();
            }
        }

        private void OnDisable()
        {
            if (playerActorReference != null)
            {
                playerActorReference.Changed -= OnPlayerReferenceChanged;
            }

            DetachFromPlayerAttack();
        }

        public bool TryGetIntent(float deltaTime, out PegaPlanarMovementIntent intent)
        {
            intent = PegaPlanarMovementIntent.Zero;
            return true;
        }

        private void OnPlayerReferenceChanged(ActorOccurrenceReferenceChange change) =>
            RefreshPlayerAttackBinding();

        private void RefreshPlayerAttackBinding()
        {
            PegaActorAttackMechanic nextAttackMechanic = null;
            if (playerActorReference != null &&
                playerActorReference.TryGetCurrent(out ActorOccurrenceResolution resolution) &&
                resolution.Succeeded &&
                resolution.Occurrence.ActorRoot != null)
            {
                nextAttackMechanic =
                    resolution.Occurrence.ActorRoot.GetComponent<PegaActorAttackMechanic>();
            }

            if (ReferenceEquals(_playerAttackMechanic, nextAttackMechanic))
            {
                return;
            }

            DetachFromPlayerAttack();
            if (nextAttackMechanic == null)
            {
                return;
            }

            _playerAttackMechanic = nextAttackMechanic;
            _playerResolutionBinding = nextAttackMechanic.SubscribeToResolutions(OnPlayerAttackResolved);
        }

        private void OnPlayerAttackResolved(PegaActorAttackResolvedEvent resolvedEvent)
        {
            PegaActorAttackResolution resolution = resolvedEvent.Resolution;
            if (!resolution.IsHit)
            {
                return;
            }

            bool thisActorWasHit = false;
            for (int index = 0; index < resolution.Contacts.Count; index++)
            {
                if (resolution.Contacts[index].ActorRoot == gameObject)
                {
                    thisActorWasHit = true;
                    break;
                }
            }

            if (!thisActorWasHit || _movement == null)
            {
                return;
            }

            Vector3 direction = transform.position - resolution.Origin;
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.0001f)
            {
                direction = resolution.Direction;
            }

            if (!_movement.TryApplyKnockback(
                    direction,
                    knockbackDistanceMeters,
                    knockbackDurationSeconds,
                    out string diagnostic))
            {
                Debug.LogWarning(
                    $"[PEGA Combat Dummy] Could not apply target knockback: {diagnostic}",
                    this);
            }
        }

        private void DetachFromPlayerAttack()
        {
            PegaActorAttackMechanic previousAttackMechanic = _playerAttackMechanic;
            IEventBinding previousBinding = _playerResolutionBinding;
            _playerAttackMechanic = null;
            _playerResolutionBinding = null;
            if (previousAttackMechanic != null && previousBinding != null)
            {
                previousAttackMechanic.UnsubscribeFromResolutions(previousBinding);
            }
        }
    }
}
