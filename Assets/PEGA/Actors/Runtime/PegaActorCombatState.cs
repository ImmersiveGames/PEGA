using Immersive.Logging.Loggers;
using System;
using Immersive.Logging.Records;
using PEGA.Diagnostics;
using PEGA.Movement.Actor;
using UnityEngine;

namespace PEGA.Actors.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PegaActorParticipationState))]
    [AddComponentMenu("PEGA/Actors/Combat State")]
    public sealed class PegaActorCombatState : MonoBehaviour
    {
        private const string LogCategory = "PEGA.Gameplay.Combat";

        [SerializeField, Min(0)]
        [Tooltip("Capacidade de ataque deste Actor. Um acerto incapacitante exige capacidade igual ou superior à resistência do alvo.")]
        private int attackCapacity = 1;

        [SerializeField, Min(1)]
        [Tooltip("Resistência necessária para não ser incapacitado por este Actor.")]
        private int resistance = 1;

        [SerializeField, Min(0.1f)]
        [Tooltip("Tempo em segundos até este Actor se recuperar automaticamente após ser incapacitado.")]
        private float incapacitationDurationSeconds = 3f;

        [SerializeField, Min(0f)]
        [Tooltip("Proteção contra novos ataques após a recuperação, em segundos.")]
        private float recoveryProtectionDurationSeconds = 0.8f;

        [SerializeField]
        [Tooltip("Mostra os colliders usados como área atingível na Scene View mesmo sem selecionar o Actor.")]
        private bool showTargetHitAreaWhenUnselected = true;

        private PegaActorParticipationState _participationState;
        private PegaActorCombatModel _model;
        private ScopedLogger _log;
        private bool _recoveryAnimationGate;
        private bool _knockdownPresentationPending;
        private bool _knockdownImpactReached;
        private bool _hasQueuedKnockback;
        private Vector3 _queuedKnockbackDirection;
        private float _queuedKnockbackDistanceMeters;
        private float _queuedKnockbackDurationSeconds;

        public event Action<PegaActorCombatState> IncapacitationStarted;

        public PegaActorCombatModel Model => _model;
        public bool IsIncapacitated => _model != null && _model.IsIncapacitated;
        public bool IsAttackProtected => _model != null && _model.IsAttackProtected(Time.timeAsDouble);
        public bool CanMove => _model != null && !_model.IsIncapacitated && !_recoveryAnimationGate;
        public bool CanAttack => _model != null && !_model.IsIncapacitated && !_recoveryAnimationGate;
        public bool CanInteract => _model != null && !_model.IsIncapacitated && !_recoveryAnimationGate;
        public bool CanBeAssisted => IsIncapacitated;

        private void OnDrawGizmos()
        {
            if (showTargetHitAreaWhenUnselected)
                DrawTargetHitArea();
        }

        private void OnDrawGizmosSelected() => DrawTargetHitArea();

        private void DrawTargetHitArea()
        {
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            if (colliders == null || colliders.Length == 0)
                return;

            Color previousColor = Gizmos.color;
            Matrix4x4 previousMatrix = Gizmos.matrix;
            Gizmos.color = new Color(0.08f, 0.82f, 1f, 0.95f);

            for (int index = 0; index < colliders.Length; index++)
            {
                Collider targetCollider = colliders[index];
                if (targetCollider == null || !targetCollider.enabled || targetCollider.isTrigger ||
                    !targetCollider.gameObject.activeInHierarchy)
                    continue;

                if (targetCollider is CharacterController characterController)
                {
                    DrawCapsule(
                        characterController.transform,
                        characterController.center,
                        characterController.radius,
                        characterController.height,
                        1);
                }
                else if (targetCollider is CapsuleCollider capsule)
                {
                    DrawCapsule(
                        capsule.transform,
                        capsule.center,
                        capsule.radius,
                        capsule.height,
                        capsule.direction);
                }
                else if (targetCollider is BoxCollider box)
                {
                    Gizmos.matrix = box.transform.localToWorldMatrix;
                    Gizmos.DrawWireCube(box.center, box.size);
                    Gizmos.matrix = previousMatrix;
                }
                else if (targetCollider is SphereCollider sphere)
                {
                    Gizmos.matrix = sphere.transform.localToWorldMatrix;
                    Gizmos.DrawWireSphere(sphere.center, sphere.radius);
                    Gizmos.matrix = previousMatrix;
                }
                else
                {
                    Bounds bounds = targetCollider.bounds;
                    if (bounds.size.sqrMagnitude > 0f)
                        Gizmos.DrawWireCube(bounds.center, bounds.size);
                }
            }

            Gizmos.color = previousColor;
            Gizmos.matrix = previousMatrix;
        }

        private static void DrawCapsule(
            Transform targetTransform,
            Vector3 localCenter,
            float radius,
            float height,
            int direction)
        {
            Vector3 localAxis = direction == 0
                ? Vector3.right
                : direction == 2 ? Vector3.forward : Vector3.up;
            Vector3 scale = targetTransform.lossyScale;
            float axisScale = direction == 0
                ? Mathf.Abs(scale.x)
                : direction == 2 ? Mathf.Abs(scale.z) : Mathf.Abs(scale.y);
            float radialScale = direction == 0
                ? Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z))
                : direction == 2
                    ? Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y))
                    : Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float worldRadius = radius * radialScale;
            float worldHeight = Mathf.Max(height * axisScale, worldRadius * 2f);
            Vector3 axis = targetTransform.TransformDirection(localAxis).normalized;
            Vector3 center = targetTransform.TransformPoint(localCenter);
            float capOffset = Mathf.Max(0f, worldHeight * 0.5f - worldRadius);
            Vector3 top = center + axis * capOffset;
            Vector3 bottom = center - axis * capOffset;

            Gizmos.DrawWireSphere(top, worldRadius);
            Gizmos.DrawWireSphere(bottom, worldRadius);

            Vector3 reference = Mathf.Abs(Vector3.Dot(axis, Vector3.up)) < 0.95f
                ? Vector3.up
                : Vector3.right;
            Vector3 tangent = Vector3.Cross(axis, reference).normalized;
            Vector3 bitangent = Vector3.Cross(axis, tangent).normalized;
            Gizmos.DrawLine(top + tangent * worldRadius, bottom + tangent * worldRadius);
            Gizmos.DrawLine(top - tangent * worldRadius, bottom - tangent * worldRadius);
            Gizmos.DrawLine(top + bitangent * worldRadius, bottom + bitangent * worldRadius);
            Gizmos.DrawLine(top - bitangent * worldRadius, bottom - bitangent * worldRadius);
        }
        internal void SetRecoveryAnimationGate(bool active)
        {
            _recoveryAnimationGate = active;
        }

        internal void NotifyKnockdownPresentationUnavailable()
        {
            _knockdownPresentationPending = false;
            _knockdownImpactReached = false;
            if (_hasQueuedKnockback)
                ApplyQueuedKnockback(false, out _);
        }

        internal bool NotifyKnockdownImpact()
        {
            if (!_knockdownPresentationPending || _model == null)
                return false;

            if (!_model.IsIncapacitated)
            {
                CancelKnockdownPresentation();
                return false;
            }

            _knockdownImpactReached = true;
            if (!_hasQueuedKnockback)
                return true;

            _knockdownPresentationPending = false;
            _knockdownImpactReached = false;
            return ApplyQueuedKnockback(true, out _);
        }

        internal void NotifyKnockdownAnimationCompleted()
        {
            if (_knockdownPresentationPending && _hasQueuedKnockback)
            {
                _log.Warning(
                    "Knockdown animation completed without applying its pending impact event; queued knockback was discarded.",
                    LogFields.Field("actorRoot", gameObject.name));
                _hasQueuedKnockback = false;
            }

            _knockdownPresentationPending = false;
            _knockdownImpactReached = false;
        }

        internal void CancelKnockdownPresentation()
        {
            _knockdownPresentationPending = false;
            _knockdownImpactReached = false;
            _hasQueuedKnockback = false;
        }

        private void OnDisable()
        {
            CancelKnockdownPresentation();
            _recoveryAnimationGate = false;
        }

        private void Awake()
        {
            _log = PegaLogging.CreateScopedLogger<PegaActorCombatState>(LogCategory, gameObject.name);
            _participationState = GetComponent<PegaActorParticipationState>();

            if (_participationState == null ||
                attackCapacity < 0 ||
                resistance < 1 ||
                incapacitationDurationSeconds <= 0f ||
                recoveryProtectionDurationSeconds < 0f ||
                float.IsNaN(incapacitationDurationSeconds) ||
                float.IsInfinity(incapacitationDurationSeconds) ||
                float.IsNaN(recoveryProtectionDurationSeconds) ||
                float.IsInfinity(recoveryProtectionDurationSeconds))
            {
                _log.Error(
                    "Actor combat state requires valid capacity, resistance and recovery settings.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("attackCapacity", attackCapacity),
                    LogFields.Field("resistance", resistance),
                    LogFields.Field("incapacitationDurationSeconds", incapacitationDurationSeconds),
                    LogFields.Field("recoveryProtectionDurationSeconds", recoveryProtectionDurationSeconds));
                enabled = false;
                return;
            }

            _model = new PegaActorCombatModel(
                attackCapacity,
                resistance,
                incapacitationDurationSeconds,
                recoveryProtectionDurationSeconds);
            _log.Info(
                "Actor combat state initialized.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("attackCapacity", attackCapacity),
                LogFields.Field("resistance", resistance),
                LogFields.Field("incapacitationDurationSeconds", incapacitationDurationSeconds),
                LogFields.Field("recoveryProtectionDurationSeconds", recoveryProtectionDurationSeconds));
        }

        private void Update()
        {
            if (_model == null)
            {
                return;
            }

            bool wasIncapacitated = _model.IsIncapacitated;
            _model.Tick(Time.timeAsDouble);
            if (wasIncapacitated && !_model.IsIncapacitated)
            {
                if (_hasQueuedKnockback)
                {
                    _log.Warning(
                        "Actor recovered before the knockdown impact event; pending knockback was discarded.",
                        LogFields.Field("actorRoot", gameObject.name));
                    _hasQueuedKnockback = false;
                }

                _knockdownPresentationPending = false;
                _knockdownImpactReached = false;
                _log.Info(
                    "Actor's incapacitation timer elapsed and recovery protection began.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("protectionSeconds", recoveryProtectionDurationSeconds));
            }
        }

        public PegaActorCombatOutcome ReceiveAttack(PegaActorCombatModel attacker)
        {
            if (_model == null || _participationState == null || !_participationState.IsParticipating)
            {
                return PegaActorCombatOutcome.IgnoredUnavailable;
            }

            PegaActorCombatOutcome outcome = _model.ReceiveAttack(attacker, Time.timeAsDouble);
            if (outcome == PegaActorCombatOutcome.Incapacitated)
            {
                _knockdownPresentationPending = IncapacitationStarted != null;
                _knockdownImpactReached = false;
                if (_knockdownPresentationPending)
                {
                    IncapacitationStarted.Invoke(this);
                }
            }

            if (outcome == PegaActorCombatOutcome.Incapacitated ||
                outcome == PegaActorCombatOutcome.KnockbackOnly ||
                outcome == PegaActorCombatOutcome.IgnoredIncapacitated ||
                outcome == PegaActorCombatOutcome.IgnoredProtected)
            {
                _log.Info(
                    "Actor received a combat impact.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("outcome", outcome),
                    LogFields.Field("isIncapacitated", _model.IsIncapacitated));
            }

            return outcome;
        }

        public bool QueueKnockback(
            Vector3 planarDirection,
            float distanceMeters,
            float durationSeconds,
            out string diagnostic)
        {
            diagnostic = string.Empty;
            planarDirection.y = 0f;
            if (_model == null || _participationState == null || !_participationState.IsParticipating ||
                !IsFinite(planarDirection.x) || !IsFinite(planarDirection.z) ||
                planarDirection.sqrMagnitude <= 0.000001f ||
                !IsPositiveFinite(distanceMeters) || !IsPositiveFinite(durationSeconds))
            {
                diagnostic = "The target requires active participation and finite planar knockback settings.";
                return false;
            }

            _queuedKnockbackDirection = planarDirection.normalized;
            _queuedKnockbackDistanceMeters = distanceMeters;
            _queuedKnockbackDurationSeconds = durationSeconds;
            _hasQueuedKnockback = true;
            if (_knockdownPresentationPending && !_knockdownImpactReached)
            {
                _log.Debug(
                    "Combat knockback is waiting for the ApplyPendingKnockback Animation Event.",
                    LogFields.Field("actorRoot", gameObject.name));
                return true;
            }

            bool impactEventReached = _knockdownImpactReached;
            _knockdownPresentationPending = false;
            _knockdownImpactReached = false;
            return ApplyQueuedKnockback(impactEventReached, out diagnostic);
        }

        private bool ApplyQueuedKnockback(bool atKnockdownImpactEvent, out string diagnostic)
        {
            diagnostic = string.Empty;
            if (!_hasQueuedKnockback)
                return true;

            PegaActorMovementMechanic movement = GetComponent<PegaActorMovementMechanic>();
            _hasQueuedKnockback = false;
            if (movement == null || !movement.TryApplyKnockback(
                    _queuedKnockbackDirection,
                    _queuedKnockbackDistanceMeters,
                    _queuedKnockbackDurationSeconds,
                    out diagnostic))
            {
                if (string.IsNullOrEmpty(diagnostic))
                    diagnostic = "The target Actor has no configured movement mechanic for knockback.";
                _log.Warning(
                    "Could not apply queued combat knockback.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("diagnostic", diagnostic));
                return false;
            }

            if (atKnockdownImpactEvent)
            {
                _log.Info(
                    "Combat knockback began at the knockdown animation impact event.",
                    LogFields.Field("actorRoot", gameObject.name));
            }

            return true;
        }

        private static bool IsPositiveFinite(float value) =>
            value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsFinite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);

        public bool TryAssistRecovery(
            PegaActorCombatState helper,
            bool sameAssistGroup,
            out string diagnostic)
        {
            diagnostic = string.Empty;
            if (_model == null || helper == null || helper._model == null ||
                _participationState == null || helper._participationState == null ||
                !_participationState.IsParticipating || !helper._participationState.IsParticipating)
            {
                diagnostic = "Both Actors must be active participants with configured combat states.";
                return false;
            }

            if (!PegaActorCombatModel.TryAssist(
                    helper._model,
                    _model,
                    sameAssistGroup,
                    Time.timeAsDouble))
            {
                diagnostic = sameAssistGroup
                    ? "The target must be incapacitated and the helper must be able to act."
                    : "The helper and target must belong to the same assist group.";
                return false;
            }

            helper._log.Info(
                "Actor helped a teammate recover and both received temporary attack protection.",
                LogFields.Field("helperActor", helper.gameObject.name),
                LogFields.Field("targetActor", gameObject.name),
                LogFields.Field("protectionSeconds", recoveryProtectionDurationSeconds));
            return true;
        }
    }
}



