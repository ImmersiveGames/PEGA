using Immersive.Foundation.Events;
using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Actors.Runtime;
using PEGA.Attacks.Runtime;
using PEGA.Diagnostics;
using PEGA.Movement.Actor;
using UnityEngine;

namespace PEGA.Presentation.Actor
{
    [DisallowMultipleComponent]
    [AddComponentMenu("PEGA/Presentation/Actor/Animation Presenter")]
    public sealed class PegaActorAnimationPresenter : MonoBehaviour
    {
        private const string LogCategory = "PEGA.Presentation.Animation";
        private static readonly int RunParameter = Animator.StringToHash("Run");
        private static readonly int TackleParameter = Animator.StringToHash("Tackle");
        private static readonly int TackleStateHash = Animator.StringToHash("Tackle");
        private static readonly int KnockdownParameter = Animator.StringToHash("Knockdown");
        private static readonly int KnockdownStateHash = Animator.StringToHash("Knockdown");

        [SerializeField, Min(0f)]
        private float movementThresholdMetersPerSecond = 0.1f;

        private PegaActorMovementMechanic _movement;
        private PegaActorAttackMechanic _attackMechanic;
        private PegaActorCombatState _combatState;
        private IEventBinding _attemptBinding;
        private Animator _animator;
        private PegaActorAnimationEventRelay _eventRelay;
        private RuntimeAnimatorController _boundController;
        private ScopedLogger _log;
        private long _activeAttemptId;
        private bool _sawTackleState;
        private bool _impactSent;
        private bool _hasRunParameter;
        private bool _hasTackleParameter;
        private bool _hasKnockdownParameter;
        private bool _sawKnockdownState;
        private bool _lastIncapacitated;
        private bool _hasPresentedRunState;
        private bool _lastRunState;

        private void Awake() => EnsureLogger();

        private void OnEnable()
        {
            EnsureLogger();
            BindGameplaySources();
            BindAnimatorIfAvailable();
        }

        private void OnDisable()
        {
            if (_activeAttemptId != 0 && _attackMechanic != null)
                _attackMechanic.NotifyTackleAnimationCompleted(_activeAttemptId);
            _activeAttemptId = 0;
            UnsubscribeFromAttackAttempts();
            UnbindFromCombatState();
            UnbindAnimationEventRelay();
            if (_combatState != null)
                _combatState.SetRecoveryAnimationGate(false);
            _sawKnockdownState = false;
            _lastIncapacitated = false;
            if (_animator != null && _animator.isActiveAndEnabled)
            {
                if (_hasRunParameter)
                    _animator.SetBool(RunParameter, false);
                if (_hasKnockdownParameter)
                    _animator.ResetTrigger(KnockdownParameter);
            }
            _hasPresentedRunState = false;
        }

        private void OnTransformChildrenChanged()
        {
            UnbindAnimationEventRelay();
            _animator = null;
            _boundController = null;
            _hasRunParameter = false;
            _hasTackleParameter = false;
            _hasKnockdownParameter = false;
            _sawKnockdownState = false;
            _lastIncapacitated = false;
            if (_combatState != null)
                _combatState.CancelKnockdownPresentation();
            if (_combatState != null)
                _combatState.SetRecoveryAnimationGate(false);
            _hasPresentedRunState = false;
            BindAnimatorIfAvailable();
        }

        private void LateUpdate()
        {
            BindGameplaySources();
            if (!BindAnimatorIfAvailable() || !_animator.isActiveAndEnabled) return;
            UpdateKnockdownAnimation();
            UpdateTackleTiming();
            if (_movement == null || !_hasRunParameter) return;

            float threshold = Mathf.Max(0f, movementThresholdMetersPerSecond);
            bool isRunning = _movement.CurrentPlanarVelocity.sqrMagnitude > threshold * threshold;
            if (_hasPresentedRunState && _lastRunState == isRunning) return;
            _animator.SetBool(RunParameter, isRunning);
            _lastRunState = isRunning;
            _hasPresentedRunState = true;
        }

        private void BindGameplaySources()
        {
            _movement = GetComponentInParent<PegaActorMovementMechanic>();
            PegaActorCombatState nextCombatState = GetComponentInParent<PegaActorCombatState>();
            if (_combatState != nextCombatState)
            {
                UnbindFromCombatState();
                _combatState = nextCombatState;
                if (_combatState != null)
                    _combatState.IncapacitationStarted += OnIncapacitationStarted;
            }

            PegaActorAttackMechanic nextAttackMechanic = GetComponentInParent<PegaActorAttackMechanic>();
            if (_attackMechanic != nextAttackMechanic)
            {
                UnsubscribeFromAttackAttempts();
                _attackMechanic = nextAttackMechanic;
            }

            if (_attackMechanic != null && _attemptBinding == null)
                _attemptBinding = _attackMechanic.SubscribeToAttempts(OnAttackAttempted);
        }

        private void UnbindFromCombatState()
        {
            if (_combatState != null)
            {
                _combatState.IncapacitationStarted -= OnIncapacitationStarted;
                _combatState.CancelKnockdownPresentation();
                _combatState.SetRecoveryAnimationGate(false);
            }

            _combatState = null;
        }

        private void UnsubscribeFromAttackAttempts()
        {
            if (_attackMechanic != null && _attemptBinding != null)
                _attackMechanic.UnsubscribeFromAttempts(_attemptBinding);
            _attemptBinding = null;
        }

        private void OnAttackAttempted(PegaActorAttackAttemptedEvent attempted)
        {
            if (attempted == null || _attackMechanic == null || attempted.ActorRoot != _attackMechanic.gameObject)
                return;
            if (!BindAnimatorIfAvailable() || !_animator.isActiveAndEnabled ||
                !_hasTackleParameter || _eventRelay == null)
            {
                _log.Warning("Tackle Animation Event timing is unavailable; the attack mechanic will resolve the impact immediately.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("attemptId", attempted.AttemptId));
                return;
            }

            if (!_attackMechanic.TryUseAnimationTiming(attempted.AttemptId)) return;
            _activeAttemptId = attempted.AttemptId;
            _sawTackleState = false;
            _impactSent = false;
            _animator.SetTrigger(TackleParameter);
            _log.Info("Tackle animation was triggered for the attack attempt.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("attemptId", attempted.AttemptId),
                LogFields.Field("impactTiming", "TackleImpact Animation Event"));
        }

        private void OnIncapacitationStarted(PegaActorCombatState combatState)
        {
            if (combatState == null || combatState != _combatState)
                return;

            if (!BindAnimatorIfAvailable() || !_animator.isActiveAndEnabled ||
                !_hasKnockdownParameter || _eventRelay == null)
            {
                combatState.NotifyKnockdownPresentationUnavailable();
                return;
            }

            combatState.SetRecoveryAnimationGate(true);
            _animator.ResetTrigger(KnockdownParameter);
            _animator.SetTrigger(KnockdownParameter);
            _lastIncapacitated = true;
            _sawKnockdownState = false;
            _log.Info(
                "Actor knockdown animation was triggered before impact displacement.",
                LogFields.Field("actorRoot", combatState.gameObject.name));
        }

        private void UpdateKnockdownAnimation()
        {
            if (_combatState == null)
                return;

            bool isIncapacitated = _combatState.IsIncapacitated;
            if (isIncapacitated && !_lastIncapacitated)
            {
                _animator.ResetTrigger(KnockdownParameter);
                _animator.SetTrigger(KnockdownParameter);
                _sawKnockdownState = false;
            }

            _lastIncapacitated = isIncapacitated;
            if (!_hasKnockdownParameter)
            {
                _combatState.SetRecoveryAnimationGate(false);
                return;
            }

            AnimatorStateInfo currentState = _animator.GetCurrentAnimatorStateInfo(0);
            bool isKnockdownState = currentState.shortNameHash == KnockdownStateHash;
            bool isTransitioningIntoKnockdown = _animator.IsInTransition(0) &&
                _animator.GetNextAnimatorStateInfo(0).shortNameHash == KnockdownStateHash;

            if (isKnockdownState || isTransitioningIntoKnockdown)
            {
                _sawKnockdownState = true;
                _combatState.SetRecoveryAnimationGate(true);
            }
            else if (_sawKnockdownState)
            {
                _sawKnockdownState = false;
                _combatState.SetRecoveryAnimationGate(false);
                _combatState.NotifyKnockdownAnimationCompleted();
            }
        }

        private void UpdateTackleTiming()
        {
            if (_activeAttemptId == 0 || _attackMechanic == null) return;
            if (!_attackMechanic.IsAttackAttemptActive(_activeAttemptId))
            {
                ClearActiveAttempt();
                return;
            }

            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            bool isTackle = state.shortNameHash == TackleStateHash;
            if (isTackle)
            {
                if (!_sawTackleState)
                {
                    _log.Info(
                        "Tackle animation entered its Animator state.",
                        LogFields.Field("actorRoot", gameObject.name),
                        LogFields.Field("attemptId", _activeAttemptId));
                }

                _sawTackleState = true;
            }
            else if (_sawTackleState)
            {
                _attackMechanic.NotifyTackleAnimationCompleted(_activeAttemptId);
                ClearActiveAttempt();
            }
        }

        internal void ReceiveTackleImpactAnimationEvent()
        {
            if (_activeAttemptId == 0 || _impactSent || _attackMechanic == null)
                return;

            _impactSent = _attackMechanic.NotifyTackleImpact(_activeAttemptId);
        }

        internal void ReceiveKnockdownImpactAnimationEvent()
        {
            if (_combatState == null || !_combatState.NotifyKnockdownImpact())
                return;

            _log.Info(
                "Knockdown impact Animation Event released the pending Actor knockback.",
                LogFields.Field("actorRoot", _combatState.gameObject.name));
        }

        private void ClearActiveAttempt()
        {
            _activeAttemptId = 0;
            _sawTackleState = false;
            _impactSent = false;
        }

        private bool BindAnimatorIfAvailable()
        {
            if (_animator == null)
            {
                _animator = GetComponentInChildren<Animator>(true);
                if (_animator == null) return false;
            }

            if (_eventRelay == null || _eventRelay.gameObject != _animator.gameObject)
            {
                UnbindAnimationEventRelay();
                _eventRelay = _animator.GetComponent<PegaActorAnimationEventRelay>();
                if (_eventRelay == null)
                    _eventRelay = _animator.gameObject.AddComponent<PegaActorAnimationEventRelay>();
                _eventRelay.Bind(this);
            }

            RuntimeAnimatorController controller = _animator.runtimeAnimatorController;
            if (_boundController != controller) CacheAnimatorParameters(controller);
            return true;
        }

        private void UnbindAnimationEventRelay()
        {
            if (_eventRelay != null)
                _eventRelay.Unbind(this);
            _eventRelay = null;
        }

        private void CacheAnimatorParameters(RuntimeAnimatorController controller)
        {
            _boundController = controller;
            _hasRunParameter = false;
            _hasTackleParameter = false;
            _hasKnockdownParameter = false;
            if (controller != null)
            {
                AnimatorControllerParameter[] parameters = _animator.parameters;
                for (int index = 0; index < parameters.Length; index++)
                {
                    AnimatorControllerParameter parameter = parameters[index];
                    if (parameter.nameHash == RunParameter && parameter.type == AnimatorControllerParameterType.Bool)
                        _hasRunParameter = true;
                    else if (parameter.nameHash == TackleParameter && parameter.type == AnimatorControllerParameterType.Trigger)
                        _hasTackleParameter = true;
                    else if (parameter.nameHash == KnockdownParameter && parameter.type == AnimatorControllerParameterType.Trigger)
                        _hasKnockdownParameter = true;
                }
            }

            if (!_hasRunParameter || !_hasTackleParameter || !_hasKnockdownParameter)
                _log.Warning("The composed Animator should expose Run (Bool), Tackle (Trigger), and Knockdown (Trigger) parameters.",
                    LogFields.Field("visual", _animator.gameObject.name),
                    LogFields.Field("animatorController", controller != null ? controller.name : "unassigned"));
        }

        private void EnsureLogger()
        {
            if (_log == null)
                _log = PegaLogging.CreateScopedLogger<PegaActorAnimationPresenter>(LogCategory, gameObject.name);
        }
    }
}


