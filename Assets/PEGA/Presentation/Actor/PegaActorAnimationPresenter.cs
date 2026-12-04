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
        private static readonly int KnockdownParameter = Animator.StringToHash("Knockdown");
        private static readonly int GetUpParameter = Animator.StringToHash("GetUp");

        [SerializeField, Min(0f)]
        [Tooltip("Velocidade planar mínima para apresentar a animação de corrida, em metros por segundo.")]
        private float movementThresholdMetersPerSecond = 0.1f;

        private PegaActorMovementMechanic _movement;
        private PegaActorAttackMechanic _attackMechanic;
        private PegaActorCombatState _combatState;
        private IEventBinding _attemptBinding;
        private Animator _animator;
        private RuntimeAnimatorController _boundController;
        private ScopedLogger _log;
        private long _lastPresentedAttemptId;
        private PegaActorCombatPhase _lastPresentedCombatPhase;
        private bool _hasPresentedCombatPhase;
        private bool _hasRunParameter;
        private bool _hasTackleParameter;
        private bool _hasKnockdownParameter;
        private bool _hasGetUpParameter;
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
            UnsubscribeFromAttackAttempts();
            UnbindFromCombatState();
            if (_animator != null && _animator.isActiveAndEnabled && _hasRunParameter)
                _animator.SetBool(RunParameter, false);
            _hasPresentedRunState = false;
        }

        private void OnTransformChildrenChanged()
        {
            _animator = null;
            _boundController = null;
            ResetAnimatorParameters();
            _hasPresentedCombatPhase = false;
            _lastPresentedAttemptId = 0;
            _hasPresentedRunState = false;
        }

        private void LateUpdate()
        {
            BindGameplaySources();
            if (!BindAnimatorIfAvailable())
                return;

            UpdateAttackAnimation();
            UpdateCombatAnimation();
            UpdateMovementAnimation();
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
                {
                    _combatState.IncapacitationStarted += OnIncapacitationStarted;
                    _combatState.IncapacitationEnded += OnIncapacitationEnded;
                }

                _hasPresentedCombatPhase = false;
            }

            PegaActorAttackMechanic nextAttackMechanic = GetComponentInParent<PegaActorAttackMechanic>();
            if (_attackMechanic != nextAttackMechanic)
            {
                UnsubscribeFromAttackAttempts();
                _attackMechanic = nextAttackMechanic;
                _lastPresentedAttemptId = 0;
            }

            if (_attackMechanic != null && _attemptBinding == null)
                _attemptBinding = _attackMechanic.SubscribeToAttempts(OnAttackAttempted);
        }

        private void UnbindFromCombatState()
        {
            if (_combatState == null)
                return;

            _combatState.IncapacitationStarted -= OnIncapacitationStarted;
            _combatState.IncapacitationEnded -= OnIncapacitationEnded;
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
            if (attempted == null || _attackMechanic == null ||
                attempted.ActorRoot != _attackMechanic.gameObject)
                return;

            PresentAttack(attempted.AttemptId);
        }

        private void OnIncapacitationStarted(PegaActorCombatState combatState)
        {
            if (combatState == null || combatState != _combatState)
                return;

            PresentCombatPhase();
        }

        private void OnIncapacitationEnded(PegaActorCombatState combatState)
        {
            if (combatState == null || combatState != _combatState)
                return;

            PresentCombatPhase();
        }

        private bool BindAnimatorIfAvailable()
        {
            if (_animator == null)
                _animator = GetComponentInChildren<Animator>(true);
            if (_animator == null || !_animator.isActiveAndEnabled ||
                !_animator.gameObject.activeInHierarchy ||
                _animator.runtimeAnimatorController == null ||
                !_animator.isInitialized)
                return false;

            RuntimeAnimatorController controller = _animator.runtimeAnimatorController;
            if (_boundController != controller)
            {
                CacheAnimatorParameters(controller);
                _lastPresentedAttemptId = 0;
                _hasPresentedCombatPhase = false;
                _hasPresentedRunState = false;
            }
            return true;
        }

        private void CacheAnimatorParameters(RuntimeAnimatorController controller)
        {
            _boundController = controller;
            ResetAnimatorParameters();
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
                else if (parameter.nameHash == GetUpParameter && parameter.type == AnimatorControllerParameterType.Trigger)
                    _hasGetUpParameter = true;
            }

            if (!_hasRunParameter || !_hasTackleParameter ||
                !_hasKnockdownParameter || !_hasGetUpParameter)
            {
                _log.Warning(
                    "The composed Animator should expose Run (Bool), Tackle (Trigger), Knockdown (Trigger) and GetUp (Trigger).",
                    LogFields.Field("visual", _animator.gameObject.name),
                    LogFields.Field("animatorController", controller.name),
                    LogFields.Field("hasRun", _hasRunParameter),
                    LogFields.Field("hasTackle", _hasTackleParameter),
                    LogFields.Field("hasKnockdown", _hasKnockdownParameter),
                    LogFields.Field("hasGetUp", _hasGetUpParameter));
            }
        }

        private void UpdateAttackAnimation()
        {
            if (_attackMechanic == null || _attackMechanic.CurrentAttemptId == 0 ||
                (_attackMechanic.CurrentPhase != PegaActorAttackPhase.Windup &&
                 _attackMechanic.CurrentPhase != PegaActorAttackPhase.Active))
                return;

            PresentAttack(_attackMechanic.CurrentAttemptId);
        }

        private void PresentAttack(long attemptId)
        {
            if (attemptId == 0 || attemptId == _lastPresentedAttemptId ||
                _attackMechanic == null ||
                (_attackMechanic.CurrentPhase != PegaActorAttackPhase.Windup &&
                 _attackMechanic.CurrentPhase != PegaActorAttackPhase.Active))
                return;

            if (!BindAnimatorIfAvailable() || !_hasTackleParameter)
                return;

            _animator.ResetTrigger(TackleParameter);
            _animator.SetTrigger(TackleParameter);
            _lastPresentedAttemptId = attemptId;
            _log.Info(
                "Tackle animation was presented for the gameplay attack attempt.",
                LogFields.Field("actorRoot", _attackMechanic.gameObject.name),
                LogFields.Field("attemptId", attemptId));
        }

        private void UpdateCombatAnimation() => PresentCombatPhase();

        private void PresentCombatPhase()
        {
            if (_combatState == null || _animator == null ||
                !_animator.isActiveAndEnabled || !_animator.isInitialized)
                return;
            PegaActorCombatPhase phase = _combatState.CurrentPhase;
            if (_hasPresentedCombatPhase && _lastPresentedCombatPhase == phase)
                return;

            bool visualPresented = true;
            switch (phase)
            {
                case PegaActorCombatPhase.Knockdown:
                    if (_hasKnockdownParameter)
                    {
                        _animator.ResetTrigger(KnockdownParameter);
                        _animator.SetTrigger(KnockdownParameter);
                        _log.Info(
                            "Knockdown animation was presented for the gameplay knockdown phase.",
                            LogFields.Field("actorRoot", _combatState.gameObject.name));
                    }
                    else
                    {
                        visualPresented = false;
                    }
                    break;

                case PegaActorCombatPhase.Recovery:
                    if (_hasGetUpParameter)
                    {
                        _animator.ResetTrigger(GetUpParameter);
                        _animator.SetTrigger(GetUpParameter);
                        _log.Info(
                            "GetUp animation was presented for the gameplay recovery phase.",
                            LogFields.Field("actorRoot", _combatState.gameObject.name));
                    }
                    else
                    {
                        visualPresented = false;
                    }
                    break;

                default:
                    break;
            }

            if (visualPresented)
            {
                _lastPresentedCombatPhase = phase;
                _hasPresentedCombatPhase = true;
            }
        }

        private void UpdateMovementAnimation()
        {
            if (_movement == null || !_hasRunParameter)
                return;

            float threshold = Mathf.Max(0f, movementThresholdMetersPerSecond);
            bool canShowRun = _combatState == null || _combatState.CanMove;
            bool isRunning = canShowRun &&
                _movement.CurrentPlanarVelocity.sqrMagnitude > threshold * threshold;
            if (_hasPresentedRunState && _lastRunState == isRunning)
                return;

            _animator.SetBool(RunParameter, isRunning);
            _lastRunState = isRunning;
            _hasPresentedRunState = true;
        }

        private void ResetAnimatorParameters()
        {
            _hasRunParameter = false;
            _hasTackleParameter = false;
            _hasKnockdownParameter = false;
            _hasGetUpParameter = false;
        }

        private void EnsureLogger()
        {
            if (_log == null)
                _log = PegaLogging.CreateScopedLogger<PegaActorAnimationPresenter>(LogCategory, gameObject.name);
        }
    }
}
