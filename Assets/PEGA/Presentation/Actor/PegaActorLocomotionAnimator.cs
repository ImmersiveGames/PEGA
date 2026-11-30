using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Diagnostics;
using PEGA.Movement.Actor;
using UnityEngine;

namespace PEGA.Presentation.Actor
{
    [DisallowMultipleComponent]
    [AddComponentMenu("PEGA/Presentation/Actor/Locomotion Animator")]
    public sealed class PegaActorLocomotionAnimator : MonoBehaviour
    {
        private const string LogCategory = "PEGA.Presentation.Animation";
        private static readonly int RunParameter = Animator.StringToHash("Run");

        [SerializeField, Min(0f)]
        [Tooltip("Planar speed at which the current visual switches to its Run state (m/s).")]
        private float movementThresholdMetersPerSecond = 0.1f;

        private PegaActorMovementMechanic _movement;
        private Animator _animator;
        private ScopedLogger _log;
        private bool _hasRunParameter;
        private bool _hasPresentedRunState;
        private bool _lastRunState;
        private bool _loggedInvalidRunParameter;

        private void Awake()
        {
            _log = PegaLogging.CreateScopedLogger<PegaActorLocomotionAnimator>(
                LogCategory,
                gameObject.name);
        }

        private void OnEnable()
        {
            _movement = GetComponentInParent<PegaActorMovementMechanic>();
            BindAnimatorIfAvailable();
        }

        private void OnDisable()
        {
            if (_animator != null && _hasRunParameter)
            {
                _animator.SetBool(RunParameter, false);
            }

            _hasPresentedRunState = false;
        }

        private void OnTransformChildrenChanged()
        {
            _animator = null;
            _hasRunParameter = false;
            _hasPresentedRunState = false;
            BindAnimatorIfAvailable();
        }

        private void LateUpdate()
        {
            if (_movement == null)
            {
                _movement = GetComponentInParent<PegaActorMovementMechanic>();
            }

            if (_movement == null)
            {
                return;
            }

            if (_animator == null && !BindAnimatorIfAvailable())
            {
                return;
            }

            if (!_hasRunParameter || !_animator.isActiveAndEnabled)
            {
                return;
            }

            float threshold = Mathf.Max(0f, movementThresholdMetersPerSecond);
            bool isRunning = _movement.CurrentPlanarVelocity.sqrMagnitude >
                threshold * threshold;
            if (_hasPresentedRunState && _lastRunState == isRunning)
            {
                return;
            }

            _animator.SetBool(RunParameter, isRunning);
            _lastRunState = isRunning;
            _hasPresentedRunState = true;
        }

        private bool BindAnimatorIfAvailable()
        {
            if (_animator != null)
            {
                return true;
            }

            _animator = GetComponentInChildren<Animator>(true);
            if (_animator == null)
            {
                return false;
            }

            _hasRunParameter = false;
            AnimatorControllerParameter[] parameters = _animator.parameters;
            for (int index = 0; index < parameters.Length; index++)
            {
                if (parameters[index].nameHash != RunParameter)
                {
                    continue;
                }

                _hasRunParameter =
                    parameters[index].type == AnimatorControllerParameterType.Bool;
                break;
            }

            if (!_hasRunParameter)
            {
                if (!_loggedInvalidRunParameter)
                {
                    _log.Warning(
                        "The composed visual Animator does not expose a Boolean Run parameter.",
                        LogFields.Field("visual", _animator.gameObject.name),
                        LogFields.Field("animatorController",
                            _animator.runtimeAnimatorController != null
                                ? _animator.runtimeAnimatorController.name
                                : "unassigned"));
                    _loggedInvalidRunParameter = true;
                }

                return true;
            }

            _loggedInvalidRunParameter = false;
            _hasPresentedRunState = false;
            _log.Debug(
                "Bound the composed visual Animator to Actor locomotion.",
                LogFields.Field("visual", _animator.gameObject.name),
                LogFields.Field("parameter", "Run"));
            return true;
        }
    }
}