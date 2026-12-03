using System;
using System.Collections.Generic;
using Immersive.Foundation.Events;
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

        [SerializeField]
        [Tooltip("Opcional. Fonte de intenção deste Actor, normalmente o Player.")]
        private MonoBehaviour intentSource;

        [SerializeField, Min(0.05f)]
        [Tooltip("Alcance radial medido a partir do centro do Character Controller.")]
        private float attackReachMeters = 1.25f;

        [SerializeField, Range(1f, 90f)]
        [Tooltip("Ângulo máximo para cada lado da direção física do Actor.")]
        private float frontToleranceDegrees = 55f;

        [SerializeField, Min(0.05f)]
        [Tooltip("Duração do bloqueio de outro Tackle quando não há Presenter de animação.")]
        private float fallbackAttackLockDurationSeconds = 0.75f;

        [SerializeField, Min(0.1f)]
        [Tooltip("Tempo máximo de segurança para uma animação Tackle que não sinalize término.")]
        private float maximumAnimationDrivenLockSeconds = 2.5f;

        [SerializeField, Min(0f)]
        [Tooltip("Distância de recuo aplicada ao alvo após o impacto, em metros.")]
        private float knockbackDistanceMeters = 0.45f;

        [SerializeField, Min(0.01f)]
        [Tooltip("Duração do recuo aplicado ao alvo após o impacto, em segundos.")]
        private float knockbackDurationSeconds = 0.2f;

        [SerializeField]
        [Tooltip("Mostra a região de ataque na Scene View mesmo sem selecionar o Actor.")]
        private bool showRegionWhenUnselected;

        [SerializeField, Min(0f)]
        [Tooltip("Tempo que o resultado visual do último impacto permanece visível na Scene View.")]
        private float impactDebugDisplayDurationSeconds = 1.5f;

        private CharacterController _characterController;
        private PegaActorParticipationState _participationState;
        private PegaActorCombatState _combatState;
        private IPegaActorAttackIntentSource _intentSource;
        private IActorOccurrenceRecognitionQuery _recognitionQuery;
        private ScopedLogger _log;
        private ScopedLogger _eventLog;
        private EventBus<PegaActorAttackAttemptedEvent> _attemptEvents;
        private EventBus<PegaActorAttackResolvedEvent> _resolvedEvents;
        private long _nextAttemptId;
        private bool _isConfigured;
        private bool _hasPendingAttack;
        private bool _animationDrivesTiming;
        private bool _pendingImpactResolved;
        private long _pendingAttemptId;
        private PegaActorAttackIntent _pendingIntent;
        private Vector3 _pendingOrigin;
        private Vector3 _pendingDirection;
        private double _pendingStartedAtSeconds;
        private double _fallbackCompleteAtSeconds;
        private Vector3 _lastImpactOrigin;
        private Vector3 _lastImpactDirection;
        private PegaActorAttackContact[] _lastImpactContacts = Array.Empty<PegaActorAttackContact>();
        private double _lastImpactAtSeconds;
        private PegaActorAttackResultKind _lastImpactResult;
        private bool _hasLastImpactDebug;

        public float AttackReachMeters => attackReachMeters;
        public float FrontToleranceDegrees => frontToleranceDegrees;

        private void Awake()
        {
            _log = PegaLogging.CreateScopedLogger<PegaActorAttackMechanic>(LogCategory, gameObject.name);
            _eventLog = PegaLogging.CreateScopedLogger<PegaActorAttackMechanic>(
                EventLogCategory,
                gameObject.name);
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

            _isConfigured = ValidateConfiguration();
            if (!_isConfigured)
            {
                enabled = false;
                return;
            }

            _log.Info(
                "Actor attack mechanic initialized.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("intentSourceAvailable", _intentSource != null),
                LogFields.Field("attackReachMeters", attackReachMeters),
                LogFields.Field("frontToleranceDegrees", frontToleranceDegrees));
        }

        private void Update()
        {
            if (!_isConfigured || !isActiveAndEnabled)
            {
                return;
            }

            AdvancePendingAttack(Time.timeAsDouble);
            if (_hasPendingAttack ||
                _intentSource == null ||
                !_intentSource.TryGetIntent(out PegaActorAttackIntent intent) ||
                !intent.IsRequested)
            {
                return;
            }

            TryStartAttack(intent);
        }

        public bool TryUseAnimationTiming(long attemptId)
        {
            if (!_hasPendingAttack || _pendingAttemptId != attemptId || _pendingImpactResolved)
            {
                return false;
            }

            _animationDrivesTiming = true;
            return true;
        }

        public bool NotifyTackleImpact(long attemptId)
        {
            if (!_hasPendingAttack || _pendingAttemptId != attemptId || _pendingImpactResolved)
            {
                return false;
            }

            // Position and facing can change during the Tackle wind-up.
            // Sample the attack volume on the actual animation impact frame.
            _pendingOrigin = GetImpactOrigin();
            _pendingDirection = GetPlanarForward();
            _pendingImpactResolved = true;
            ResolvePendingAttack(out _);

            return true;
        }

        public bool NotifyTackleAnimationCompleted(long attemptId)
        {
            if (!_hasPendingAttack || _pendingAttemptId != attemptId)
            {
                return false;
            }

            if (!_pendingImpactResolved)
            {
                ResolvePendingAttackAsMiss(
                    "The Tackle animation completed without its TackleImpact Animation Event.");
            }

            CompletePendingAttack("Tackle animation completed");
            return true;
        }

        public bool IsAttackAttemptActive(long attemptId) =>
            _hasPendingAttack && _pendingAttemptId == attemptId;

        private void AdvancePendingAttack(double nowSeconds)
        {
            if (!_hasPendingAttack)
            {
                return;
            }

            if (_animationDrivesTiming)
            {
                if (nowSeconds >= _pendingStartedAtSeconds + maximumAnimationDrivenLockSeconds)
                {
                    if (!_pendingImpactResolved)
                    {
                        ResolvePendingAttackAsMiss(
                            "The Tackle animation timing watchdog elapsed before its impact event.");
                    }

                    CompletePendingAttack("animation timing watchdog elapsed");
                }

                return;
            }

            if (_hasPendingAttack && nowSeconds >= _fallbackCompleteAtSeconds)
            {
                CompletePendingAttack("fallback Tackle lock elapsed");
            }
        }

        private void ResolvePendingAttackAsMiss(string diagnostic)
        {
            if (!_hasPendingAttack || _pendingImpactResolved)
            {
                return;
            }

            _pendingOrigin = GetImpactOrigin();
            _pendingDirection = GetPlanarForward();
            _pendingImpactResolved = true;
            PublishResolution(CreateResolution(
                _pendingAttemptId,
                PegaActorAttackResultKind.Miss,
                _pendingOrigin,
                _pendingDirection,
                Array.Empty<PegaActorAttackContact>(),
                diagnostic));
        }

        private void CompletePendingAttack(string reason)
        {
            _eventLog.Debug(
                "Actor Tackle attack lock ended.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("attemptId", _pendingAttemptId),
                LogFields.Field("reason", reason));
            _hasPendingAttack = false;
            _animationDrivesTiming = false;
            _pendingImpactResolved = false;
            _pendingAttemptId = 0;
            _pendingIntent = PegaActorAttackIntent.None;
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
            {
                return;
            }

            _recognitionQuery = null;
            _log?.Info(
                "Route-owned Actor recognition query was removed from the attack mechanic.",
                LogFields.Field("actorRoot", gameObject.name));
        }

        public IEventBinding SubscribeToAttempts(Action<PegaActorAttackAttemptedEvent> handler)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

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
            {
                throw new ArgumentNullException(nameof(handler));
            }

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
                !IsFinite(knownTargetPosition))
            {
                return false;
            }

            Vector3 delta = knownTargetPosition - GetImpactOrigin();
            delta.y = 0f;
            Vector3 forward = GetPlanarForward();
            return delta.sqrMagnitude > 0.000001f &&
                delta.magnitude <= attackReachMeters &&
                forward.sqrMagnitude > 0.000001f &&
                Vector3.Angle(forward, delta) <= frontToleranceDegrees;
        }

        public bool TryStartAttack(PegaActorAttackIntent intent)
        {
            if (!intent.IsRequested || !_isConfigured || !isActiveAndEnabled || _hasPendingAttack ||
                _participationState == null || !_participationState.IsParticipating ||
                _combatState == null || !_combatState.CanAttack)
            {
                return false;
            }

            _pendingAttemptId = ++_nextAttemptId;
            _pendingIntent = intent;
            _pendingOrigin = GetImpactOrigin();
            _pendingDirection = GetPlanarForward();
            _pendingStartedAtSeconds = Time.timeAsDouble;
            _fallbackCompleteAtSeconds = _pendingStartedAtSeconds + fallbackAttackLockDurationSeconds;
            _hasPendingAttack = true;
            _animationDrivesTiming = false;
            _pendingImpactResolved = false;
            PublishAttempt(new PegaActorAttackAttemptedEvent(
                _pendingAttemptId, gameObject, _pendingOrigin, _pendingDirection, _pendingStartedAtSeconds));
            if (!_animationDrivesTiming)
            {
                NotifyTackleImpact(_pendingAttemptId);
            }

            _eventLog.Info(
                _animationDrivesTiming
                    ? "Actor Tackle started; impact is waiting for the TackleImpact Animation Event."
                    : "Actor Tackle started without animation timing; impact was resolved immediately.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("attemptId", _pendingAttemptId),
                LogFields.Field("origin", _pendingOrigin),
                LogFields.Field("direction", _pendingDirection),
                LogFields.Field("animationTiming", _animationDrivesTiming));
            return true;
        }

        private bool ResolvePendingAttack(out PegaActorAttackResolution resolution)
        {
            resolution = default;
            if (!_hasPendingAttack) return false;
            long attemptId = _pendingAttemptId;
            Vector3 origin = _pendingOrigin;
            Vector3 direction = _pendingDirection;
            if (_combatState == null || !_combatState.CanAttack)
            {
                resolution = CreateResolution(
                    attemptId,
                    PegaActorAttackResultKind.Ignored,
                    origin,
                    direction,
                    Array.Empty<PegaActorAttackContact>(),
                    "The attacker became incapacitated before the Tackle impact.");
                PublishResolution(resolution);
                return true;
            }

            if (_recognitionQuery == null)
            {
                resolution = CreateResolution(attemptId, PegaActorAttackResultKind.Unavailable, origin, direction,
                    Array.Empty<PegaActorAttackContact>(), "The Mission Route Actor recognition query is not available.");
                PublishResolution(resolution);
                return true;
            }

            if (direction.sqrMagnitude <= 0.000001f)
            {
                resolution = CreateResolution(attemptId, PegaActorAttackResultKind.Miss, origin, direction,
                    Array.Empty<PegaActorAttackContact>(), "The Actor has no planar forward direction.");
                PublishResolution(resolution);
                return true;
            }

            ActorOccurrenceRecognitionResult attacker = _recognitionQuery.Recognize(_characterController);
            if (!attacker.Succeeded || attacker.Occurrence.ActorRoot != gameObject)
            {
                resolution = CreateResolution(attemptId, PegaActorAttackResultKind.Unavailable, origin, direction,
                    Array.Empty<PegaActorAttackContact>(),
                    $"The attacking Actor occurrence could not be recognized: {attacker.Status}. {attacker.Diagnostic}");
                PublishResolution(resolution);
                return true;
            }

            Collider[] candidates = Physics.OverlapSphere(origin, attackReachMeters, Physics.AllLayers,
                QueryTriggerInteraction.Ignore);
            var contacts = new List<PegaActorAttackContact>();
            int appliedImpactCount = 0;
            string missDiagnostic = candidates.Length == 0
                ? "No physical Collider overlapped the attack reach."
                : "No recognized Actor was inside the front region, reach and clear line of impact.";

            for (int index = 0; index < candidates.Length; index++)
            {
                Collider candidate = candidates[index];
                if (candidate == null || !candidate.enabled) continue;
                ActorOccurrenceRecognitionResult recognized = _recognitionQuery.Recognize(candidate);
                if (!recognized.Succeeded) continue;

                ActorOccurrence occurrence = recognized.Occurrence;
                if (occurrence.ActorRoot == null || occurrence.ActorRoot == gameObject ||
                    occurrence.Id.Equals(attacker.Occurrence.Id) ||
                    (_pendingIntent.TargetOccurrenceId.HasValue &&
                     !occurrence.Id.Equals(_pendingIntent.TargetOccurrenceId.Value)) ||
                    ContainsOccurrence(contacts, occurrence.Id)) continue;

                PegaActorParticipationState targetParticipation = occurrence.ActorRoot.GetComponent<PegaActorParticipationState>();
                if (targetParticipation != null && !targetParticipation.IsParticipating) continue;
                Vector3 contactPoint = candidate.ClosestPoint(origin);
                float distanceMeters = Vector3.Distance(origin, contactPoint);
                if (!IsFinite(distanceMeters) || distanceMeters > attackReachMeters) continue;
                Vector3 targetDirection = contactPoint - origin;
                targetDirection.y = 0f;
                if (targetDirection.sqrMagnitude <= 0.000001f)
                {
                    targetDirection = occurrence.ActorRoot.transform.position - origin;
                    targetDirection.y = 0f;
                }
                if (targetDirection.sqrMagnitude <= 0.000001f ||
                    Vector3.Angle(direction, targetDirection) > frontToleranceDegrees ||
                    IsBlockedByObstacle(origin, contactPoint, occurrence.Id)) continue;

                PegaActorCombatState targetCombat = occurrence.ActorRoot.GetComponent<PegaActorCombatState>();
                PegaActorCombatOutcome outcome = targetCombat != null
                    ? targetCombat.ReceiveAttack(_combatState.Model)
                    : PegaActorCombatOutcome.IgnoredUnavailable;
                if (outcome == PegaActorCombatOutcome.KnockbackOnly ||
                    outcome == PegaActorCombatOutcome.Incapacitated)
                {
                    appliedImpactCount++;
                    QueueKnockback(targetCombat, occurrence.ActorRoot, origin, direction);
                }
                contacts.Add(new PegaActorAttackContact(occurrence, contactPoint, outcome));
            }

            PegaActorAttackResultKind result = appliedImpactCount > 0
                ? PegaActorAttackResultKind.Hit
                : contacts.Count > 0 ? PegaActorAttackResultKind.Ignored : PegaActorAttackResultKind.Miss;
            string diagnostic = appliedImpactCount > 0
                ? "At least one Actor received a valid impact in the attack region."
                : contacts.Count > 0
                    ? "Actors were in the impact volume but their combat states ignored or could not resolve the attack."
                    : missDiagnostic;
            resolution = CreateResolution(attemptId, result, origin, direction,
                Array.AsReadOnly(contacts.ToArray()), diagnostic);
            PublishResolution(resolution);
            return true;
        }

        private bool IsBlockedByObstacle(Vector3 origin, Vector3 contactPoint, ActorOccurrenceId targetOccurrenceId)
        {
            Vector3 delta = contactPoint - origin;
            float distance = delta.magnitude;
            if (!IsFinite(distance) || distance <= 0.001f) return false;

            RaycastHit[] hits = Physics.RaycastAll(origin, delta / distance, distance,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));
            for (int index = 0; index < hits.Length; index++)
            {
                Collider hitCollider = hits[index].collider;
                if (hitCollider == null || !hitCollider.enabled) continue;
                ActorOccurrenceRecognitionResult recognized = _recognitionQuery.Recognize(hitCollider);
                if (recognized.Succeeded)
                {
                    if (recognized.Occurrence.Id.Equals(targetOccurrenceId)) return false;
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

        private static bool ContainsOccurrence(
            IReadOnlyList<PegaActorAttackContact> contacts,
            ActorOccurrenceId occurrenceId)
        {
            for (int index = 0; index < contacts.Count; index++)
            {
                if (contacts[index].OccurrenceId.Equals(occurrenceId))
                {
                    return true;
                }
            }

            return false;
        }

        private static string DescribeTargets(IReadOnlyList<PegaActorAttackContact> contacts)
        {
            if (contacts == null || contacts.Count == 0)
            {
                return string.Empty;
            }

            string[] actorIds = new string[contacts.Count];
            for (int index = 0; index < contacts.Count; index++)
            {
                actorIds[index] = $"{contacts[index].ActorId.StableText}:{contacts[index].Outcome}";
            }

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

        private Vector3 GetImpactOrigin() =>
            _characterController != null ? _characterController.bounds.center : transform.position;

        private Vector3 GetPlanarForward()
        {
            Vector3 direction = transform.forward;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.000001f ? direction.normalized : Vector3.zero;
        }

        private bool ValidateConfiguration()
        {
            if (_characterController == null ||
                _participationState == null ||
                _combatState == null ||
                !IsPositiveFinite(attackReachMeters) ||
                !IsPositiveFinite(frontToleranceDegrees) ||
                frontToleranceDegrees > 90f ||
                !IsPositiveFinite(fallbackAttackLockDurationSeconds) ||
                !IsPositiveFinite(maximumAnimationDrivenLockSeconds) ||
                !IsNonNegativeFinite(knockbackDistanceMeters) ||
                !IsPositiveFinite(knockbackDurationSeconds) ||
                !IsNonNegativeFinite(impactDebugDisplayDurationSeconds))
            {
                _log.Error(
                    "Actor attack mechanic requires a CharacterController, participation state, positive finite reach and front tolerance in (0, 90].",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("characterControllerAvailable", _characterController != null),
                    LogFields.Field("participationStateAvailable", _participationState != null),
                    LogFields.Field("attackReachMeters", attackReachMeters),
                    LogFields.Field("frontToleranceDegrees", frontToleranceDegrees));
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

        private void OnDestroy()
        {
            _attemptEvents?.Clear();
            _resolvedEvents?.Clear();
            _attemptEvents = null;
            _resolvedEvents = null;
        }

        private void CacheImpactDebug(PegaActorAttackResolution resolution)
        {
            _lastImpactOrigin = resolution.Origin;
            _lastImpactDirection = resolution.Direction;
            _lastImpactResult = resolution.Result;
            _lastImpactAtSeconds = Time.timeAsDouble;
            _hasLastImpactDebug = true;

            int contactCount = resolution.Contacts.Count;
            _lastImpactContacts = new PegaActorAttackContact[contactCount];
            for (int index = 0; index < contactCount; index++)
                _lastImpactContacts[index] = resolution.Contacts[index];
        }

        private void OnDrawGizmos()
        {
            if (showRegionWhenUnselected)
                DrawAttackRegion();
        }

        private void OnDrawGizmosSelected() => DrawAttackRegion();

        private void DrawAttackRegion()
        {
            if (!IsPositiveFinite(attackReachMeters))
                return;

            Color liveColor = _hasPendingAttack
                ? new Color(1f, 0.72f, 0.12f, 0.9f)
                : new Color(1f, 0.15f, 0.15f, 0.45f);
            DrawAttackRegion(GetImpactOrigin(), GetPlanarForward(), liveColor);

            double debugAgeSeconds = Time.timeAsDouble - _lastImpactAtSeconds;
            if (!_hasLastImpactDebug || impactDebugDisplayDurationSeconds <= 0f ||
                debugAgeSeconds < 0d || debugAgeSeconds > impactDebugDisplayDurationSeconds)
                return;

            Color impactColor = _lastImpactResult switch
            {
                PegaActorAttackResultKind.Hit => new Color(0.15f, 1f, 0.25f, 0.85f),
                PegaActorAttackResultKind.Ignored => new Color(1f, 0.72f, 0.12f, 0.85f),
                _ => new Color(1f, 0.15f, 0.15f, 0.85f)
            };
            DrawAttackRegion(_lastImpactOrigin, _lastImpactDirection, impactColor);
            DrawLastImpactContacts();
        }

        private void DrawAttackRegion(Vector3 origin, Vector3 forward, Color color)
        {
            if (!IsPositiveFinite(attackReachMeters))
                return;

            forward.y = 0f;
            if (forward.sqrMagnitude > 0.000001f)
                forward.Normalize();

            Gizmos.color = color;
            Gizmos.DrawWireSphere(origin, attackReachMeters);
            if (forward.sqrMagnitude <= 0.000001f)
                return;

            Vector3 left = Quaternion.AngleAxis(-frontToleranceDegrees, Vector3.up) * forward;
            Vector3 right = Quaternion.AngleAxis(frontToleranceDegrees, Vector3.up) * forward;
            Gizmos.DrawRay(origin, left * attackReachMeters);
            Gizmos.DrawRay(origin, right * attackReachMeters);

            const int arcSegments = 24;
            Vector3 previousPoint = origin + left * attackReachMeters;
            for (int segment = 1; segment <= arcSegments; segment++)
            {
                float t = segment / (float)arcSegments;
                float angle = Mathf.Lerp(-frontToleranceDegrees, frontToleranceDegrees, t);
                Vector3 point = origin +
                    Quaternion.AngleAxis(angle, Vector3.up) * forward * attackReachMeters;
                Gizmos.DrawLine(previousPoint, point);
                previousPoint = point;
            }

            Gizmos.DrawSphere(origin, 0.045f);
        }

        private void DrawLastImpactContacts()
        {
            for (int index = 0; index < _lastImpactContacts.Length; index++)
            {
                PegaActorAttackContact contact = _lastImpactContacts[index];
                Gizmos.color = contact.WasApplied
                    ? new Color(0.15f, 1f, 0.25f, 1f)
                    : new Color(1f, 0.72f, 0.12f, 1f);
                Gizmos.DrawSphere(contact.ContactPoint, 0.07f);
                Gizmos.DrawWireSphere(contact.ContactPoint, 0.13f);
            }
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














