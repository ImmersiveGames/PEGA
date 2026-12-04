using System;
using System.Collections.Generic;
using Immersive.Foundation.Events;
using Immersive.Foundation.Timing;
using Immersive.Framework.Actors;
using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Actors.Runtime;
using PEGA.Diagnostics;
using PEGA.Movement.Actor;
using UnityEngine;

namespace PEGA.Attacks.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PegaActorParticipationState))]
    [RequireComponent(typeof(PegaActorCombatState))]
    [AddComponentMenu("PEGA/Combat/Actor/Attack Mechanic")]
    public sealed class PegaActorAttackMechanic : MonoBehaviour
    {
        private const string LogCategory = "PEGA.Gameplay.Attack";
        private const string EventLogCategory = "PEGA.Gameplay.Attack.Events";
        private const int OverlapBufferCapacity = 64;
        private const int RaycastBufferCapacity = 32;

        [SerializeField]
        [Tooltip("Opcional. Fonte de intenção deste Actor, normalmente o Player.")]
        private MonoBehaviour intentSource;

        private PegaActorAttackVolume _attackVolumeSource;
        private BoxCollider attackVolume;
        private readonly List<PegaActorAttackVolume> _attackVolumeCandidates =
            new List<PegaActorAttackVolume>();

        [SerializeField, Min(0.01f)]
        [Tooltip("Tempo de preparação do Tackle antes da janela de impacto, em segundos.")]
        private float windupDurationSeconds = 0.3f;

        [SerializeField, Min(0.01f)]
        [Tooltip("Duração da janela em que o volume frontal pode atingir Actors, em segundos.")]
        private float activeDurationSeconds = 0.18f;

        [SerializeField, Min(0.01f)]
        [Tooltip("Tempo de recuperação após a janela de impacto, em segundos.")]
        private float recoveryDurationSeconds = 0.72f;

        [SerializeField, Min(0f)]
        [Tooltip("Distância de recuo aplicada ao alvo após o impacto, em metros.")]
        private float knockbackDistanceMeters = 0.45f;

        [SerializeField, Min(0.01f)]
        [Tooltip("Duração do recuo aplicado ao alvo após o impacto, em segundos.")]
        private float knockbackDurationSeconds = 0.2f;

        [SerializeField]
        [Tooltip("Mostra o volume de ataque na Scene View mesmo sem selecionar o Actor.")]
        private bool showRegionWhenUnselected;

        [SerializeField, Min(0f)]
        [Tooltip("Tempo que o resultado visual do último impacto permanece visível na Scene View.")]
        private float impactDebugDisplayDurationSeconds = 1.5f;

        private readonly Collider[] _overlapBuffer = new Collider[OverlapBufferCapacity];
        private readonly RaycastHit[] _obstacleBuffer = new RaycastHit[RaycastBufferCapacity];
        private readonly List<PegaActorAttackContact> _pendingContacts = new List<PegaActorAttackContact>();
        private readonly List<PegaActorAttackContact> _lastImpactContacts = new List<PegaActorAttackContact>();

        private CharacterController _characterController;
        private PegaActorParticipationState _participationState;
        private PegaActorCombatState _combatState;
        private IPegaActorAttackIntentSource _intentSource;
        private IActorOccurrenceRecognitionQuery _recognitionQuery;
        private ScopedLogger _log;
        private ScopedLogger _eventLog;
        private EventBus<PegaActorAttackAttemptedEvent> _attemptEvents;
        private EventBus<PegaActorAttackResolvedEvent> _resolvedEvents;
        private TimerScheduler _phaseTimerScheduler;
        private CountdownTimer _windupTimer;
        private CountdownTimer _activeWindowTimer;
        private CountdownTimer _recoveryTimer;
        private CountdownTimer _activePhaseTimer;
        private long _nextAttemptId;
        private long _currentAttemptId;
        private bool _isConfigured;
        private PegaActorAttackPhase _currentPhase;
        private Vector3 _lastAttackVolumeCenter;
        private Vector3 _lastAttackVolumeHalfExtents;
        private Quaternion _lastAttackVolumeRotation;
        private Vector3 _lastImpactOrigin;
        private Vector3 _lastImpactDirection;
        private double _lastImpactAtSeconds;
        private PegaActorAttackResultKind _lastImpactResult;
        private bool _hasLastAttackVolume;
        private bool _hasLastImpactDebug;
        private bool _warnedOverlapBufferOverflow;
        private bool _warnedRaycastBufferOverflow;
        private bool _warnedMissingAttackVolume;
        private bool _warnedAmbiguousAttackVolumeComposition;

        public PegaActorAttackPhase CurrentPhase => _currentPhase;
        public long CurrentAttemptId => _currentAttemptId;
        public BoxCollider AttackVolume =>
            TryResolveAttackVolume(out BoxCollider volume) ? volume : null;

        private void Awake()
        {
            _log = PegaLogging.CreateScopedLogger<PegaActorAttackMechanic>(LogCategory, gameObject.name);
            _eventLog = PegaLogging.CreateScopedLogger<PegaActorAttackMechanic>(EventLogCategory, gameObject.name);
            _characterController = GetComponent<CharacterController>();
            _participationState = GetComponent<PegaActorParticipationState>();
            _combatState = GetComponent<PegaActorCombatState>();

            if (intentSource != null)
            {
                _intentSource = intentSource as IPegaActorAttackIntentSource;
                if (_intentSource == null || intentSource.gameObject != gameObject)
                {
                    _log.Error(
                        "Attack intent source must implement the PEGA contract on this Actor root.",
                        LogFields.Field("actorRoot", gameObject.name),
                        LogFields.Field("intentSource", intentSource.name));
                    enabled = false;
                    return;
                }
            }

            if (!ValidateConfiguration())
            {
                enabled = false;
                return;
            }

            _isConfigured = true;
            _phaseTimerScheduler = new TimerScheduler();
            _windupTimer = new CountdownTimer(windupDurationSeconds, TimerTimeMode.Scaled);
            _activeWindowTimer = new CountdownTimer(activeDurationSeconds, TimerTimeMode.Scaled);
            _recoveryTimer = new CountdownTimer(recoveryDurationSeconds, TimerTimeMode.Scaled);
            _windupTimer.Completed += OnWindupElapsed;
            _activeWindowTimer.Completed += OnActiveWindowElapsed;
            _recoveryTimer.Completed += OnRecoveryElapsed;

            _log.Info(
                "Actor attack mechanic initialized; its active Actor composition supplies the attack volume.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("intentSourceAvailable", _intentSource != null),
                LogFields.Field("attackVolumeSource", "PegaActorAttackVolume"),
                LogFields.Field("windupDurationSeconds", windupDurationSeconds),
                LogFields.Field("activeDurationSeconds", activeDurationSeconds),
                LogFields.Field("recoveryDurationSeconds", recoveryDurationSeconds));
        }

        private void Update()
        {
            if (!_isConfigured || !isActiveAndEnabled)
                return;

            if (_currentPhase != PegaActorAttackPhase.Ready &&
                (_combatState == null || !_combatState.CanAttack))
            {
                CancelCurrentAttack("The attacker lost its gameplay ability to act.");
                return;
            }

            if (_currentPhase == PegaActorAttackPhase.Active && Time.deltaTime > 0f)
                ScanActiveVolume();

            _phaseTimerScheduler.Tick(Time.deltaTime, Time.unscaledDeltaTime);

            if (_currentPhase != PegaActorAttackPhase.Ready ||
                _intentSource == null ||
                !_intentSource.TryGetIntent(out PegaActorAttackIntent intent) ||
                !intent.IsRequested)
                return;

            TryStartAttack(intent);
        }

        private void OnDisable()
        {
            if (_currentPhase != PegaActorAttackPhase.Ready)
                CancelCurrentAttack("The attack mechanic was disabled before the action completed.");
            else
                StopActivePhaseTimer();
        }

        private void OnDestroy()
        {
            StopActivePhaseTimer();
            if (_windupTimer != null)
                _windupTimer.Completed -= OnWindupElapsed;
            if (_activeWindowTimer != null)
                _activeWindowTimer.Completed -= OnActiveWindowElapsed;
            if (_recoveryTimer != null)
                _recoveryTimer.Completed -= OnRecoveryElapsed;
            _phaseTimerScheduler?.Clear();
            _attemptEvents?.Clear();
            _resolvedEvents?.Clear();
            _attemptEvents = null;
            _resolvedEvents = null;
        }

        public bool TryBindRecognitionQuery(
            IActorOccurrenceRecognitionQuery recognitionQuery,
            out string diagnostic)
        {
            diagnostic = string.Empty;
            if (recognitionQuery == null || !isActiveAndEnabled || !_isConfigured)
            {
                diagnostic = "An active configured attack mechanic and Actor recognition query are required.";
                return false;
            }

            if (_recognitionQuery != null && !ReferenceEquals(_recognitionQuery, recognitionQuery))
            {
                diagnostic = "A different Actor occurrence recognition query is already bound.";
                return false;
            }

            _recognitionQuery = recognitionQuery;
            _log.Info(
                "Route-owned Actor recognition query was connected to the attack mechanic.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("queryType", recognitionQuery.GetType().Name));
            return true;
        }

        public void UnbindRecognitionQuery(IActorOccurrenceRecognitionQuery recognitionQuery)
        {
            if (!ReferenceEquals(_recognitionQuery, recognitionQuery))
                return;

            _recognitionQuery = null;
            _log?.Info(
                "Route-owned Actor recognition query was removed from the attack mechanic.",
                LogFields.Field("actorRoot", gameObject.name));
        }

        public IEventBinding SubscribeToAttempts(Action<PegaActorAttackAttemptedEvent> handler)
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));

            _attemptEvents ??= new EventBus<PegaActorAttackAttemptedEvent>();
            return _attemptEvents.Subscribe(attempt =>
            {
                try
                {
                    handler(attempt);
                }
                catch (Exception exception)
                {
                    LogSubscriberFailure("attempt", handler, exception);
                }
            });
        }

        public bool UnsubscribeFromAttempts(IEventBinding binding) =>
            binding != null && _attemptEvents != null && _attemptEvents.Unsubscribe(binding);

        public IEventBinding SubscribeToResolutions(Action<PegaActorAttackResolvedEvent> handler)
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));

            _resolvedEvents ??= new EventBus<PegaActorAttackResolvedEvent>();
            return _resolvedEvents.Subscribe(resolved =>
            {
                try
                {
                    handler(resolved);
                }
                catch (Exception exception)
                {
                    LogSubscriberFailure("resolution", handler, exception);
                }
            });
        }

        public bool UnsubscribeFromResolutions(IEventBinding binding) =>
            binding != null && _resolvedEvents != null && _resolvedEvents.Unsubscribe(binding);

        public bool IsPositionInAttackRegion(Vector3 knownTargetPosition)
        {
            if (!_isConfigured ||
                _participationState == null ||
                !_participationState.IsParticipating ||
                _combatState == null || !_combatState.CanAttack ||
                !IsFinite(knownTargetPosition) ||
                !TryGetVolumeGeometry(out _, out _, out _))
                return false;

            Vector3 localPoint = attackVolume.transform.InverseTransformPoint(knownTargetPosition) - attackVolume.center;
            Vector3 halfSize = attackVolume.size * 0.5f;
            return Mathf.Abs(localPoint.x) <= halfSize.x && Mathf.Abs(localPoint.z) <= halfSize.z;
        }

        public bool TryStartAttack(PegaActorAttackIntent intent)
        {
            if (!intent.IsRequested || !_isConfigured || !isActiveAndEnabled ||
                _currentPhase != PegaActorAttackPhase.Ready ||
                _participationState == null || !_participationState.IsParticipating ||
                _combatState == null || !_combatState.CanAttack)
                return false;

            if (!TryGetVolumeGeometry(out Vector3 center, out _, out _))
            {
                if (!_warnedMissingAttackVolume && _log != null)
                {
                    _warnedMissingAttackVolume = true;
                    _log.Error(
                        "Actor attack requires exactly one active PegaActorAttackVolume with a valid BoxCollider in its current composition.",
                        LogFields.Field("actorRoot", gameObject.name));
                }

                return false;
            }

            _currentAttemptId = ++_nextAttemptId;
            _pendingContacts.Clear();
            _hasLastAttackVolume = false;
            SetPhase(PegaActorAttackPhase.Windup);
            StartPhaseTimer(_windupTimer);

            Vector3 direction = GetPlanarForward();
            PublishAttempt(new PegaActorAttackAttemptedEvent(
                _currentAttemptId,
                gameObject,
                center,
                direction,
                Time.timeAsDouble));

            _eventLog.Info(
                "Actor Tackle entered its gameplay windup phase.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("attemptId", _currentAttemptId),
                LogFields.Field("origin", center),
                LogFields.Field("direction", direction),
                LogFields.Field("windupDurationSeconds", windupDurationSeconds));
            return true;
        }

        private void OnWindupElapsed()
        {
            if (_currentPhase != PegaActorAttackPhase.Windup)
                return;

            SetPhase(PegaActorAttackPhase.Active);
            StartPhaseTimer(_activeWindowTimer);
            _eventLog.Debug(
                "Actor Tackle entered its active gameplay hitbox window.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("attemptId", _currentAttemptId),
                LogFields.Field("activeDurationSeconds", activeDurationSeconds));
        }

        private void OnActiveWindowElapsed()
        {
            if (_currentPhase != PegaActorAttackPhase.Active)
                return;

            ResolveActiveWindow();
            SetPhase(PegaActorAttackPhase.Recovery);
            StartPhaseTimer(_recoveryTimer);
            _eventLog.Debug(
                "Actor Tackle entered its gameplay recovery phase.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("attemptId", _currentAttemptId),
                LogFields.Field("recoveryDurationSeconds", recoveryDurationSeconds));
        }

        private void OnRecoveryElapsed()
        {
            if (_currentPhase != PegaActorAttackPhase.Recovery)
                return;

            long completedAttemptId = _currentAttemptId;
            StopActivePhaseTimer();
            _currentAttemptId = 0;
            _pendingContacts.Clear();
            SetPhase(PegaActorAttackPhase.Ready);
            _eventLog.Debug(
                "Actor Tackle gameplay recovery completed.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("attemptId", completedAttemptId));
        }

        private void StartPhaseTimer(CountdownTimer timer)
        {
            StopActivePhaseTimer();
            _activePhaseTimer = timer;
            _phaseTimerScheduler.Register(timer);
            timer.Start();
        }

        private void StopActivePhaseTimer()
        {
            if (_activePhaseTimer == null)
                return;

            _phaseTimerScheduler?.Unregister(_activePhaseTimer);
            _activePhaseTimer.Stop();
            _activePhaseTimer = null;
        }

        private void SetPhase(PegaActorAttackPhase phase) => _currentPhase = phase;

        private void ScanActiveVolume()
        {
            if (_recognitionQuery == null || _currentAttemptId == 0 ||
                _characterController == null ||
                !TryGetVolumeGeometry(out Vector3 center, out Vector3 halfExtents, out Quaternion rotation))
                return;

            _lastAttackVolumeCenter = center;
            _lastAttackVolumeHalfExtents = halfExtents;
            _lastAttackVolumeRotation = rotation;
            _hasLastAttackVolume = true;

            int candidateCount = Physics.OverlapBoxNonAlloc(
                center,
                halfExtents,
                _overlapBuffer,
                rotation,
                Physics.AllLayers,
                QueryTriggerInteraction.Ignore);
            Collider[] candidates = _overlapBuffer;
            if (candidateCount == _overlapBuffer.Length)
            {
                candidates = Physics.OverlapBox(
                    center,
                    halfExtents,
                    rotation,
                    Physics.AllLayers,
                    QueryTriggerInteraction.Ignore);
                candidateCount = candidates.Length;
                if (!_warnedOverlapBufferOverflow)
                {
                    _warnedOverlapBufferOverflow = true;
                    _log.Warning(
                        "Attack hitbox exceeded its reusable collider query buffer; this sample used the complete overlap result.",
                        LogFields.Field("actorRoot", gameObject.name),
                        LogFields.Field("bufferCapacity", OverlapBufferCapacity));
                }
            }

            ActorOccurrenceRecognitionResult attacker = _recognitionQuery.Recognize(_characterController);
            if (!attacker.Succeeded || attacker.Occurrence.ActorRoot != gameObject)
                return;

            for (int index = 0; index < candidateCount; index++)
            {
                Collider candidate = candidates[index];
                if (candidate == null || !candidate.enabled)
                    continue;

                ActorOccurrenceRecognitionResult recognized = _recognitionQuery.Recognize(candidate);
                if (!recognized.Succeeded)
                    continue;

                ActorOccurrence occurrence = recognized.Occurrence;
                if (occurrence.ActorRoot == null || occurrence.ActorRoot == gameObject ||
                    occurrence.Id.Equals(attacker.Occurrence.Id) ||
                    ContainsOccurrence(_pendingContacts, occurrence.Id))
                    continue;

                PegaActorParticipationState targetParticipation =
                    occurrence.ActorRoot.GetComponent<PegaActorParticipationState>();
                if (targetParticipation != null && !targetParticipation.IsParticipating)
                    continue;

                Vector3 contactPoint = candidate.ClosestPoint(center);
                if (IsBlockedByObstacle(center, contactPoint, occurrence.Id))
                    continue;

                PegaActorCombatState targetCombat = occurrence.ActorRoot.GetComponent<PegaActorCombatState>();
                PegaActorCombatOutcome outcome = targetCombat != null
                    ? targetCombat.ReceiveAttack(_combatState.Model)
                    : PegaActorCombatOutcome.IgnoredUnavailable;
                if (outcome == PegaActorCombatOutcome.KnockbackOnly ||
                    outcome == PegaActorCombatOutcome.Incapacitated)
                {
                    QueueKnockback(targetCombat, occurrence.ActorRoot, center, GetPlanarForward());
                }

                _pendingContacts.Add(new PegaActorAttackContact(occurrence, contactPoint, outcome));
            }
        }

        private void ResolveActiveWindow()
        {
            Vector3 origin = _hasLastAttackVolume ? _lastAttackVolumeCenter : GetAttackVolumeCenter();
            Vector3 direction = GetPlanarForward();
            PegaActorAttackResultKind result;
            string diagnostic;

            if (_recognitionQuery == null)
            {
                result = PegaActorAttackResultKind.Unavailable;
                diagnostic = "The Mission Route Actor recognition query is not available.";
            }
            else if (_pendingContacts.Count == 0)
            {
                result = PegaActorAttackResultKind.Miss;
                diagnostic = "No recognized Actor overlapped the configured BoxCollider during the active window.";
            }
            else
            {
                bool applied = false;
                for (int index = 0; index < _pendingContacts.Count; index++)
                {
                    if (_pendingContacts[index].WasApplied)
                    {
                        applied = true;
                        break;
                    }
                }

                result = applied
                    ? PegaActorAttackResultKind.Hit
                    : PegaActorAttackResultKind.Ignored;
                diagnostic = applied
                    ? "One or more Actors received an impact inside the active BoxCollider window."
                    : "Actors overlapped the active BoxCollider but their combat states ignored the attack.";
            }

            PegaActorAttackResolution resolution = CreateResolution(
                _currentAttemptId,
                result,
                origin,
                direction,
                Array.AsReadOnly(_pendingContacts.ToArray()),
                diagnostic);
            PublishResolution(resolution);
        }

        private bool IsBlockedByObstacle(
            Vector3 origin,
            Vector3 contactPoint,
            ActorOccurrenceId targetOccurrenceId)
        {
            Vector3 delta = contactPoint - origin;
            float distance = delta.magnitude;
            if (!IsPositiveFinite(distance))
                return false;

            RaycastHit[] hits = _obstacleBuffer;
            int hitCount = Physics.RaycastNonAlloc(
                origin,
                delta / distance,
                hits,
                distance,
                Physics.AllLayers,
                QueryTriggerInteraction.Ignore);
            if (hitCount == hits.Length)
            {
                hits = Physics.RaycastAll(
                    origin,
                    delta / distance,
                    distance,
                    Physics.AllLayers,
                    QueryTriggerInteraction.Ignore);
                hitCount = hits.Length;
                if (!_warnedRaycastBufferOverflow)
                {
                    _warnedRaycastBufferOverflow = true;
                    _log.Warning(
                        "Combat line-of-impact exceeded its reusable raycast buffer; this sample used the complete result.",
                        LogFields.Field("actorRoot", gameObject.name),
                        LogFields.Field("bufferCapacity", RaycastBufferCapacity));
                }
            }

            Array.Sort(hits, 0, hitCount, RaycastHitDistanceComparer.Instance);
            for (int index = 0; index < hitCount; index++)
            {
                Collider hitCollider = hits[index].collider;
                if (hitCollider == null || !hitCollider.enabled)
                    continue;

                ActorOccurrenceRecognitionResult recognized = _recognitionQuery.Recognize(hitCollider);
                if (recognized.Succeeded)
                {
                    if (recognized.Occurrence.Id.Equals(targetOccurrenceId))
                        return false;
                    continue;
                }

                return true;
            }

            return false;
        }
        private void QueueKnockback(
            PegaActorCombatState targetCombat,
            GameObject targetRoot,
            Vector3 origin,
            Vector3 attackDirection)
        {
            if (targetRoot == null || targetCombat == null || knockbackDistanceMeters <= 0f)
                return;

            Vector3 direction = targetRoot.transform.position - origin;
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.000001f)
                direction = attackDirection;

            if (!targetCombat.QueueKnockback(
                    direction,
                    knockbackDistanceMeters,
                    knockbackDurationSeconds,
                    out string diagnostic))
            {
                _log.Warning(
                    "Could not queue configured combat knockback.",
                    LogFields.Field("attackerActor", gameObject.name),
                    LogFields.Field("targetActor", targetRoot.name),
                    LogFields.Field("diagnostic", diagnostic));
            }
        }

        private void PublishAttempt(PegaActorAttackAttemptedEvent attempted)
        {
            _attemptEvents ??= new EventBus<PegaActorAttackAttemptedEvent>();
            _attemptEvents.Publish(attempted);
        }

        private void PublishResolution(PegaActorAttackResolution resolution)
        {
            CacheImpactDebug(resolution);
            string resultName = resolution.Result switch
            {
                PegaActorAttackResultKind.Hit => "hit",
                PegaActorAttackResultKind.Ignored => "ignored",
                PegaActorAttackResultKind.Miss => "miss",
                _ => "unavailable"
            };

            _eventLog.Info(
                $"Actor attack resolved as {resultName}.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("attemptId", resolution.AttemptId),
                LogFields.Field("contactCount", resolution.Contacts.Count),
                LogFields.Field("targetActorIds", DescribeTargets(resolution.Contacts)),
                LogFields.Field("diagnostic", resolution.Diagnostic));

            _resolvedEvents ??= new EventBus<PegaActorAttackResolvedEvent>();
            _resolvedEvents.Publish(new PegaActorAttackResolvedEvent(resolution));
        }

        private void CancelCurrentAttack(string diagnostic)
        {
            long canceledAttemptId = _currentAttemptId;
            if (canceledAttemptId != 0)
            {
                PegaActorAttackResolution resolution = CreateResolution(
                    canceledAttemptId,
                    PegaActorAttackResultKind.Ignored,
                    GetAttackVolumeCenter(),
                    GetPlanarForward(),
                    Array.AsReadOnly(_pendingContacts.ToArray()),
                    diagnostic);
                PublishResolution(resolution);
            }

            StopActivePhaseTimer();
            _currentAttemptId = 0;
            _pendingContacts.Clear();
            SetPhase(PegaActorAttackPhase.Ready);
        }

        private static bool ContainsOccurrence(
            IReadOnlyList<PegaActorAttackContact> contacts,
            ActorOccurrenceId occurrenceId)
        {
            for (int index = 0; index < contacts.Count; index++)
            {
                if (contacts[index].OccurrenceId.Equals(occurrenceId))
                    return true;
            }

            return false;
        }

        private static string DescribeTargets(IReadOnlyList<PegaActorAttackContact> contacts)
        {
            if (contacts == null || contacts.Count == 0)
                return string.Empty;

            string[] actorIds = new string[contacts.Count];
            for (int index = 0; index < contacts.Count; index++)
                actorIds[index] = $"{contacts[index].ActorId.StableText}:{contacts[index].Outcome}";
            return string.Join(",", actorIds);
        }

        private PegaActorAttackResolution CreateResolution(
            long attemptId,
            PegaActorAttackResultKind result,
            Vector3 origin,
            Vector3 direction,
            IReadOnlyList<PegaActorAttackContact> contacts,
            string diagnostic) =>
            new PegaActorAttackResolution(
                attemptId,
                result,
                origin,
                direction,
                contacts,
                diagnostic,
                Time.timeAsDouble);

        private Vector3 GetAttackVolumeCenter()
        {
            if (!TryResolveAttackVolume(out BoxCollider volume))
                return transform.position;
            return volume.transform.TransformPoint(volume.center);
        }

        private Vector3 GetPlanarForward()
        {
            Vector3 direction = transform.forward;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.000001f ? direction.normalized : Vector3.zero;
        }

        private bool TryResolveAttackVolume(out BoxCollider volume)
        {
            volume = null;

            if (_attackVolumeSource != null &&
                _attackVolumeSource.isActiveAndEnabled &&
                _attackVolumeSource.gameObject.activeInHierarchy &&
                _attackVolumeSource.transform.IsChildOf(transform))
            {
                BoxCollider cachedVolume = _attackVolumeSource.VolumeCollider;
                if (cachedVolume != null)
                {
                    attackVolume = cachedVolume;
                    volume = cachedVolume;
                    return true;
                }
            }

            _attackVolumeSource = null;
            attackVolume = null;
            _attackVolumeCandidates.Clear();
            GetComponentsInChildren(true, _attackVolumeCandidates);

            PegaActorAttackVolume selectedSource = null;
            for (int index = 0; index < _attackVolumeCandidates.Count; index++)
            {
                PegaActorAttackVolume candidate = _attackVolumeCandidates[index];
                if (candidate == null ||
                    !candidate.isActiveAndEnabled ||
                    !candidate.gameObject.activeInHierarchy ||
                    !candidate.transform.IsChildOf(transform))
                    continue;

                if (selectedSource != null)
                {
                    if (!_warnedAmbiguousAttackVolumeComposition && _log != null)
                    {
                        _warnedAmbiguousAttackVolumeComposition = true;
                        _log.Error(
                            "Actor composition contains more than one active attack volume.",
                            LogFields.Field("actorRoot", gameObject.name),
                            LogFields.Field("activeAttackVolumeCount", "2 or more"));
                    }

                    return false;
                }

                selectedSource = candidate;
            }

            if (selectedSource == null)
                return false;

            BoxCollider selectedVolume = selectedSource.VolumeCollider;
            if (selectedVolume == null)
                return false;

            _attackVolumeSource = selectedSource;
            attackVolume = selectedVolume;
            _warnedMissingAttackVolume = false;
            _warnedAmbiguousAttackVolumeComposition = false;
            volume = selectedVolume;
            return true;
        }

        private bool TryGetVolumeGeometry(
            out Vector3 center,
            out Vector3 halfExtents,
            out Quaternion rotation)
        {
            center = Vector3.zero;
            halfExtents = Vector3.zero;
            rotation = Quaternion.identity;
            if (!TryResolveAttackVolume(out BoxCollider volume) || volume.transform == null)
                return false;

            Vector3 scale = volume.transform.lossyScale;
            Vector3 size = volume.size;
            center = volume.transform.TransformPoint(volume.center);
            halfExtents = Vector3.Scale(size, new Vector3(
                Mathf.Abs(scale.x),
                Mathf.Abs(scale.y),
                Mathf.Abs(scale.z))) * 0.5f;
            rotation = volume.transform.rotation;
            return IsFinite(center) && IsFinite(halfExtents) &&
                halfExtents.x > 0f && halfExtents.y > 0f && halfExtents.z > 0f;
        }

        private bool ValidateConfiguration()
        {
            if (_characterController == null ||
                _participationState == null ||
                _combatState == null ||
                !IsPositiveFinite(windupDurationSeconds) ||
                !IsPositiveFinite(activeDurationSeconds) ||
                !IsPositiveFinite(recoveryDurationSeconds) ||
                !IsNonNegativeFinite(knockbackDistanceMeters) ||
                !IsPositiveFinite(knockbackDurationSeconds) ||
                !IsNonNegativeFinite(impactDebugDisplayDurationSeconds))
            {
                _log.Error(
                    "Actor attack mechanic requires its Actor components and positive finite attack phase durations.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("characterControllerAvailable", _characterController != null),
                    LogFields.Field("participationStateAvailable", _participationState != null),
                    LogFields.Field("combatStateAvailable", _combatState != null),
                    LogFields.Field("windupDurationSeconds", windupDurationSeconds),
                    LogFields.Field("activeDurationSeconds", activeDurationSeconds),
                    LogFields.Field("recoveryDurationSeconds", recoveryDurationSeconds));
                return false;
            }

            return true;
        }

        private void LogSubscriberFailure(string eventName, Delegate handler, Exception exception)
        {
            _log?.Error(
                "Actor attack event subscriber failed.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("event", eventName),
                LogFields.Field("subscriberMethod", handler.Method.Name),
                LogFields.Field("exceptionType", exception.GetType().FullName),
                LogFields.Field("exceptionMessage", exception.Message));
        }
        private void CacheImpactDebug(PegaActorAttackResolution resolution)
        {
            _lastImpactOrigin = resolution.Origin;
            _lastImpactDirection = resolution.Direction;
            _lastImpactResult = resolution.Result;
            _lastImpactAtSeconds = Time.timeAsDouble;
            _hasLastImpactDebug = true;
            if (!_hasLastAttackVolume && TryGetVolumeGeometry(
                    out _lastAttackVolumeCenter,
                    out _lastAttackVolumeHalfExtents,
                    out _lastAttackVolumeRotation))
                _hasLastAttackVolume = true;

            _lastImpactContacts.Clear();
            for (int index = 0; index < resolution.Contacts.Count; index++)
                _lastImpactContacts.Add(resolution.Contacts[index]);
        }

        private void OnDrawGizmos()
        {
            if (showRegionWhenUnselected)
                DrawAttackRegion();
        }

        private void OnDrawGizmosSelected() => DrawAttackRegion();

        private void DrawAttackRegion()
        {
            if (!TryGetVolumeGeometry(out Vector3 center, out Vector3 halfExtents, out Quaternion rotation))
                return;

            Color liveColor = _currentPhase switch
            {
                PegaActorAttackPhase.Active => new Color(1f, 0.72f, 0.12f, 0.95f),
                PegaActorAttackPhase.Windup => new Color(1f, 0.45f, 0.08f, 0.8f),
                _ => new Color(1f, 0.15f, 0.15f, 0.5f)
            };
            DrawBox(center, halfExtents, rotation, liveColor);

            double debugAgeSeconds = Time.timeAsDouble - _lastImpactAtSeconds;
            if (!_hasLastImpactDebug || !_hasLastAttackVolume || impactDebugDisplayDurationSeconds <= 0f ||
                debugAgeSeconds < 0d || debugAgeSeconds > impactDebugDisplayDurationSeconds)
                return;

            Color impactColor = _lastImpactResult switch
            {
                PegaActorAttackResultKind.Hit => new Color(0.15f, 1f, 0.25f, 0.95f),
                PegaActorAttackResultKind.Ignored => new Color(1f, 0.72f, 0.12f, 0.9f),
                _ => new Color(1f, 0.15f, 0.15f, 0.9f)
            };
            DrawBox(_lastAttackVolumeCenter, _lastAttackVolumeHalfExtents, _lastAttackVolumeRotation, impactColor);
            DrawLastImpactContacts();
        }

        private static void DrawBox(Vector3 center, Vector3 halfExtents, Quaternion rotation, Color color)
        {
            Matrix4x4 previousMatrix = Gizmos.matrix;
            Color previousColor = Gizmos.color;
            Gizmos.matrix = Matrix4x4.TRS(center, rotation, Vector3.one);
            Gizmos.color = color;
            Gizmos.DrawWireCube(Vector3.zero, halfExtents * 2f);
            Gizmos.matrix = previousMatrix;
            Gizmos.color = previousColor;
        }

        private void DrawLastImpactContacts()
        {
            for (int index = 0; index < _lastImpactContacts.Count; index++)
            {
                PegaActorAttackContact contact = _lastImpactContacts[index];
                Gizmos.color = contact.WasApplied
                    ? new Color(0.15f, 1f, 0.25f, 1f)
                    : new Color(1f, 0.72f, 0.12f, 1f);
                Gizmos.DrawSphere(contact.ContactPoint, 0.07f);
                Gizmos.DrawWireSphere(contact.ContactPoint, 0.13f);
            }
        }

        private sealed class RaycastHitDistanceComparer : IComparer<RaycastHit>
        {
            public static readonly RaycastHitDistanceComparer Instance = new RaycastHitDistanceComparer();

            public int Compare(RaycastHit left, RaycastHit right) => left.distance.CompareTo(right.distance);
        }
        private static bool IsPositiveFinite(float value) =>
            value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsNonNegativeFinite(float value) =>
            value >= 0f && !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsFinite(Vector3 value) =>
            IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);

        private static bool IsFinite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
