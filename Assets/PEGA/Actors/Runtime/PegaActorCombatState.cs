using Immersive.Logging.Loggers;
using System;
using Immersive.Foundation.Timing;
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

        [SerializeField, Min(0.01f)]
        [Tooltip("Atraso do knockback contado em gameplay após o início da queda.")]
        private float knockbackDelaySeconds = 0.2f;

        [SerializeField, Min(0.01f)]
        [Tooltip("Duração de gameplay da queda e do sentar antes de começar o timer de incapacidade sentada.")]
        private float knockdownToSeatedDurationSeconds = 4.65f;

        [SerializeField, Min(0.1f)]
        [Tooltip("Tempo em que o Actor permanece incapacitado após a queda.")]
        private float incapacitationDurationSeconds = 3f;

        [SerializeField, Min(0.01f)]
        [Tooltip("Duração de gameplay da recuperação em pé. Mantém o Actor sem ações enquanto o feedback GetUp toca.")]
        private float recoveryDurationSeconds = 1.4667f;

        [SerializeField, Min(0f)]
        [Tooltip("Proteção contra novos ataques após completar a recuperação em pé, em segundos.")]
        private float recoveryProtectionDurationSeconds = 0.8f;

        [SerializeField]
        [Tooltip("Mostra os colliders usados como área atingível na Scene View mesmo sem selecionar o Actor.")]
        private bool showTargetHitAreaWhenUnselected = true;

        private PegaActorParticipationState _participationState;
        private PegaActorCombatModel _model;
        private TimerScheduler _combatTimerScheduler;
        private CountdownTimer _knockbackDelayTimer;
        private CountdownTimer _knockdownToSeatedTimer;
        private CountdownTimer _incapacitationTimer;
        private CountdownTimer _recoveryTimer;
        private ScopedLogger _log;
        private bool _hasQueuedKnockback;
        private Vector3 _queuedKnockbackDirection;
        private float _queuedKnockbackDistanceMeters;
        private float _queuedKnockbackDurationSeconds;

        public event Action<PegaActorCombatState> IncapacitationStarted;
        /// <summary>Raised synchronously for accepted impacts only; ignored attacks do not emit it.</summary>
        public event Action<PegaActorCombatState, PegaActorCombatOutcome> ImpactReceived;
        public event Action<PegaActorCombatState> SeatedIncapacitationStarted;
        public event Action<PegaActorCombatState> IncapacitationEnded;
        public event Action<PegaActorCombatState> CustodyStarted;
        public event Action<PegaActorCombatState> TransportStarted;
        public event Action<PegaActorCombatState> TransportEnded;
        public event Action<PegaActorCombatState> CaptureCompleted;

        public PegaActorCombatModel Model => _model;
        public PegaActorCombatPhase CurrentPhase => _model != null
            ? _model.CurrentPhase
            : PegaActorCombatPhase.Unavailable;
        public bool IsIncapacitated => _model != null && _model.IsIncapacitated;
        public bool IsAttackProtected => _model != null && _model.IsAttackProtected(Time.timeAsDouble);
        public bool CanMove => _model != null && _model.CanAct;
        public bool CanAttack => _model != null && _model.CanAct;
        public bool CanInteract => _model != null && _model.CanAct;
        public bool CanBeAssisted => _model != null && _model.CanBeAssisted;
        public bool IsInCustody => _participationState != null && _participationState.IsInCustody;
        public bool IsBeingCarried => _participationState != null && _participationState.IsBeingCarried;
        public bool IsCaptured => _participationState != null && _participationState.IsCaptured;
        public bool CanEnterCustody =>
            isActiveAndEnabled && gameObject.activeInHierarchy &&
            _model != null && _model.CanEnterCustody &&
            _participationState != null && _participationState.IsParticipating;
        public bool IsSeatedIncapacitated => CurrentPhase == PegaActorCombatPhase.Incapacitated;
        public float SeatedIncapacitationDurationSeconds => incapacitationDurationSeconds;
        public float SeatedIncapacitationRemainingSeconds =>
            IsSeatedIncapacitated && _incapacitationTimer != null
                ? Mathf.Clamp(_incapacitationTimer.RemainingSeconds, 0f, incapacitationDurationSeconds)
                : 0f;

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

        private void OnDestroy()
        {
            if (_knockbackDelayTimer != null)
                _knockbackDelayTimer.Completed -= OnKnockbackDelayElapsed;
            if (_knockdownToSeatedTimer != null)
                _knockdownToSeatedTimer.Completed -= OnKnockdownToSeatedElapsed;
            if (_incapacitationTimer != null)
                _incapacitationTimer.Completed -= OnIncapacitationCountdownCompleted;
            if (_recoveryTimer != null)
                _recoveryTimer.Completed -= OnRecoveryCountdownCompleted;
            _combatTimerScheduler?.Clear();
        }

        private void Awake()
        {
            _log = PegaLogging.CreateScopedLogger<PegaActorCombatState>(LogCategory, gameObject.name);
            _participationState = GetComponent<PegaActorParticipationState>();

            if (_participationState == null ||
                attackCapacity < 0 ||
                resistance < 1 ||
                !IsPositiveFinite(knockbackDelaySeconds) ||
                !IsPositiveFinite(knockdownToSeatedDurationSeconds) ||
                knockdownToSeatedDurationSeconds < knockbackDelaySeconds ||
                !IsPositiveFinite(incapacitationDurationSeconds) ||
                !IsPositiveFinite(recoveryDurationSeconds) ||
                !IsNonNegativeFinite(recoveryProtectionDurationSeconds))
            {
                _log.Error(
                    "Actor combat state requires valid capacity, resistance and combat phase durations.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("attackCapacity", attackCapacity),
                    LogFields.Field("resistance", resistance),
                    LogFields.Field("knockbackDelaySeconds", knockbackDelaySeconds),
                    LogFields.Field("knockdownToSeatedDurationSeconds", knockdownToSeatedDurationSeconds),
                    LogFields.Field("incapacitationDurationSeconds", incapacitationDurationSeconds),
                    LogFields.Field("recoveryDurationSeconds", recoveryDurationSeconds),
                    LogFields.Field("recoveryProtectionDurationSeconds", recoveryProtectionDurationSeconds));
                enabled = false;
                return;
            }

            _model = new PegaActorCombatModel(
                attackCapacity,
                resistance,
                recoveryProtectionDurationSeconds);
            _combatTimerScheduler = new TimerScheduler();
            _knockbackDelayTimer = new CountdownTimer(knockbackDelaySeconds, TimerTimeMode.Scaled);
            _knockdownToSeatedTimer = new CountdownTimer(knockdownToSeatedDurationSeconds, TimerTimeMode.Scaled);
            _incapacitationTimer = new CountdownTimer(incapacitationDurationSeconds, TimerTimeMode.Scaled);
            _recoveryTimer = new CountdownTimer(recoveryDurationSeconds, TimerTimeMode.Scaled);
            _knockbackDelayTimer.Completed += OnKnockbackDelayElapsed;
            _knockdownToSeatedTimer.Completed += OnKnockdownToSeatedElapsed;
            _incapacitationTimer.Completed += OnIncapacitationCountdownCompleted;
            _recoveryTimer.Completed += OnRecoveryCountdownCompleted;

            _log.Info(
                "Actor combat state initialized.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("attackCapacity", attackCapacity),
                LogFields.Field("resistance", resistance),
                LogFields.Field("knockbackDelaySeconds", knockbackDelaySeconds),
                LogFields.Field("knockdownToSeatedDurationSeconds", knockdownToSeatedDurationSeconds),
                LogFields.Field("incapacitationDurationSeconds", incapacitationDurationSeconds),
                LogFields.Field("recoveryDurationSeconds", recoveryDurationSeconds),
                LogFields.Field("recoveryProtectionDurationSeconds", recoveryProtectionDurationSeconds));
        }

        private void Update()
        {
            _combatTimerScheduler?.Tick(Time.deltaTime, Time.unscaledDeltaTime);
        }

        private void StartTimer(CountdownTimer timer)
        {
            if (timer == null)
                return;

            _combatTimerScheduler.Register(timer);
            timer.Start();
        }

        private void StopTimer(CountdownTimer timer)
        {
            if (timer == null)
                return;

            _combatTimerScheduler?.Unregister(timer);
            timer.Stop();
        }

        private void PauseTimer(CountdownTimer timer)
        {
            if (timer == null)
                return;

            _combatTimerScheduler?.Unregister(timer);
            if (timer.IsRunning)
                timer.Pause();
        }

        private void OnKnockbackDelayElapsed()
        {
            StopTimer(_knockbackDelayTimer);
            if (_model == null || !_model.IsIncapacitated)
            {
                _hasQueuedKnockback = false;
                return;
            }

            ApplyQueuedKnockback(out _);
        }

        private void OnKnockdownToSeatedElapsed()
        {
            StopTimer(_knockdownToSeatedTimer);
            if (_model == null || !_model.BeginIncapacitated())
                return;

            _log.Info(
                "Actor entered the seated incapacitation phase after the configured knockdown duration.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("durationSeconds", incapacitationDurationSeconds));
            StartTimer(_incapacitationTimer);
            SeatedIncapacitationStarted?.Invoke(this);
        }
        private void OnIncapacitationCountdownCompleted()
        {
            if (_model == null || !_model.Recover())
                return;

            StopTimer(_incapacitationTimer);
            _log.Info(
                "Actor incapacitation countdown elapsed and recovery began.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("recoveryDurationSeconds", recoveryDurationSeconds));
            IncapacitationEnded?.Invoke(this);
            StartTimer(_recoveryTimer);
        }

        private void OnRecoveryCountdownCompleted()
        {
            if (_model == null || !_model.CompleteRecovery(Time.timeAsDouble))
                return;

            StopTimer(_recoveryTimer);
            _log.Info(
                "Actor completed recovery and can act again.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("protectionSeconds", recoveryProtectionDurationSeconds));
        }

        public bool TryEnterCustody(out string diagnostic)
        {
            diagnostic = string.Empty;
            if (!CanEnterCustody)
            {
                diagnostic = "Only an active Actor in the seated incapacitated phase can enter custody.";
                return false;
            }

            float remainingRecoverySeconds = _incapacitationTimer != null
                ? Mathf.Clamp(_incapacitationTimer.RemainingSeconds, 0f, incapacitationDurationSeconds)
                : 0f;
            PegaActorCombatPhase previousPhase = _model.CurrentPhase;

            if (!_model.TryEnterCustody())
            {
                diagnostic = "The combat phase changed before custody could begin.";
                return false;
            }

            if (!_participationState.TryMarkInCustody())
            {
                diagnostic = "The Actor participation state could not enter custody.";
                return false;
            }

            PauseTimer(_incapacitationTimer);
            StopTimer(_knockbackDelayTimer);
            StopTimer(_knockdownToSeatedTimer);
            StopTimer(_recoveryTimer);
            _hasQueuedKnockback = false;
            IncapacitationEnded?.Invoke(this);
            CustodyStarted?.Invoke(this);

            _log?.Info(
                "Actor entered custody and its recovery countdown was paused.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("previousPhase", previousPhase),
                LogFields.Field("phase", _model.CurrentPhase),
                LogFields.Field("remainingRecoverySeconds", remainingRecoverySeconds));
            return true;
        }

        public bool TryBeginTransport(out string diagnostic)
        {
            diagnostic = string.Empty;
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy || _participationState == null ||
                !_participationState.IsInCustody || _participationState.IsCaptured ||
                _participationState.IsBeingCarried)
            {
                diagnostic = "Only an Actor in custody that is not already carried can begin transport.";
                _log?.Warning(
                    "Actor transport could not begin because the Actor was not available in custody.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("diagnostic", diagnostic));
                return false;
            }

            if (!_participationState.TryBeginTransport())
            {
                diagnostic = "The Actor participation state changed before transport could begin.";
                return false;
            }

            TransportStarted?.Invoke(this);
            _log?.Info(
                "Actor transport began while recovery remained paused.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("phase", CurrentPhase));
            return true;
        }

        public bool TryEndTransport(out string diagnostic)
        {
            diagnostic = string.Empty;
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy || _participationState == null ||
                !_participationState.IsInCustody || !_participationState.IsBeingCarried ||
                _participationState.IsCaptured)
            {
                diagnostic = "Only an Actor currently being carried in custody can be released.";
                _log?.Warning(
                    "Actor transport could not end because the Actor was not being carried.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("diagnostic", diagnostic));
                return false;
            }

            if (!_participationState.TryEndTransport())
            {
                diagnostic = "The Actor participation state changed before transport could end.";
                return false;
            }

            TransportEnded?.Invoke(this);
            _log?.Info(
                "Actor was released and remains in custody with recovery paused.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("phase", CurrentPhase));
            return true;
        }

        public bool TryCompleteCapture(out string diagnostic)
        {
            diagnostic = string.Empty;
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy || _participationState == null ||
                !_participationState.IsInCustody || !_participationState.IsBeingCarried ||
                _participationState.IsCaptured)
            {
                diagnostic = "Only the carried Actor in custody can complete capture on release.";
                _log?.Warning(
                    "Actor capture could not complete because the Actor was not being carried in custody.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("diagnostic", diagnostic));
                return false;
            }

            if (!_participationState.TryMarkCaptured())
            {
                diagnostic = "The Actor participation state changed before capture could complete.";
                return false;
            }

            PauseTimer(_incapacitationTimer);
            StopTimer(_knockbackDelayTimer);
            StopTimer(_knockdownToSeatedTimer);
            StopTimer(_recoveryTimer);
            _hasQueuedKnockback = false;
            CaptureCompleted?.Invoke(this);
            _log?.Info(
                "Actor was permanently captured and will remain out of the assault.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("isCaptured", _participationState.IsCaptured),
                LogFields.Field("isInCustody", _participationState.IsInCustody),
                LogFields.Field("phase", CurrentPhase));
            return true;
        }

        public PegaActorCombatOutcome ReceiveAttack(PegaActorCombatModel attacker)
        {
            if (_model == null || _participationState == null || !_participationState.IsParticipating)
                return PegaActorCombatOutcome.IgnoredUnavailable;

            PegaActorCombatOutcome outcome = _model.ReceiveAttack(attacker, Time.timeAsDouble);
            if (outcome == PegaActorCombatOutcome.Incapacitated)
            {
                _hasQueuedKnockback = false;
                StartTimer(_knockbackDelayTimer);
                StartTimer(_knockdownToSeatedTimer);
                IncapacitationStarted?.Invoke(this);
            }

            if (outcome == PegaActorCombatOutcome.KnockbackOnly ||
                outcome == PegaActorCombatOutcome.Incapacitated)
            {
                ImpactReceived?.Invoke(this, outcome);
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
                    LogFields.Field("phase", _model.CurrentPhase));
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

            if (_model.CurrentPhase == PegaActorCombatPhase.Knockdown &&
                _knockbackDelayTimer != null && _knockbackDelayTimer.IsRunning)
            {
                _log.Debug(
                    "Combat knockback is queued until its gameplay delay elapses.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("delaySeconds", knockbackDelaySeconds));
                return true;
            }

            return ApplyQueuedKnockback(out diagnostic);
        }

        private bool ApplyQueuedKnockback(out string diagnostic)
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

            _log.Info(
                "Combat knockback began after its configured gameplay delay.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("distanceMeters", _queuedKnockbackDistanceMeters),
                LogFields.Field("durationSeconds", _queuedKnockbackDurationSeconds));
            return true;
        }

        private static bool IsPositiveFinite(float value) =>
            value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsNonNegativeFinite(float value) =>
            value >= 0f && !float.IsNaN(value) && !float.IsInfinity(value);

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

            StopTimer(_knockbackDelayTimer);
            StopTimer(_knockdownToSeatedTimer);
            StopTimer(_incapacitationTimer);
            _hasQueuedKnockback = false;
            IncapacitationEnded?.Invoke(this);
            StartTimer(_recoveryTimer);

            helper._log.Info(
                "Actor helped a teammate recover and both received temporary attack protection.",
                LogFields.Field("helperActor", helper.gameObject.name),
                LogFields.Field("targetActor", gameObject.name),
                LogFields.Field("protectionSeconds", recoveryProtectionDurationSeconds));
            return true;
        }
    }
}
