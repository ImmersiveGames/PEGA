using Immersive.Foundation.Events;
using Immersive.Foundation.Timing;
using Immersive.Foundation.Timing.Unity;
using Immersive.Framework.Authoring;
using Immersive.Framework.GameFlow;
using Immersive.Framework.RouteLifecycle;
using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Diagnostics;
using PEGA.GameFlow.Mission;
using UnityEngine;

namespace PEGA.GameFlow.Mission.Timing
{
    public enum PegaMissionPhase
    {
        Inactive = 0,
        Preparation = 1,
        Assault = 2,
        Escape = 3,
        Results = 4
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnityTimerHost))]
    [RequireComponent(typeof(ActivityRequestTrigger))]
    [AddComponentMenu("PEGA/Game Flow/Mission/Mission Flow Coordinator")]
    public sealed class PegaMissionFlowCoordinator : RouteContentBehaviour, IRouteActivityTransitionObserver
    {
        private const string LogCategory = "PEGA.GameFlow.Mission.Flow";

        [Header("Mission Definition")]
        [SerializeField]
        private PegaMissionDefinition missionDefinition;

        [Header("Route Runtime")]
        [SerializeField]
        private UnityTimerHost timerHost;

        [SerializeField]
        private ActivityRequestTrigger activityRequestTrigger;

        private CountdownTimer _missionCountdown;
        private CountdownTimer _preparationBoundary;
        private CountdownTimer _assaultBoundary;
        private ScopedLogger _log;
        private IEventBinding _requestEventBinding;
        private ActivityAsset _pendingActivity;
        private string _pendingActivityReason;
        private PegaMissionPhase _currentPhase = PegaMissionPhase.Inactive;
        private bool _isConfigured;
        private bool _isRouteActive;
        private bool _hasStarted;
        private bool _hasCompleted;

        public PegaMissionDefinition MissionDefinition => missionDefinition;

        public PegaMissionPhase CurrentPhase => _currentPhase;

        public bool HasStarted => _hasStarted;

        public bool HasCompleted => _hasCompleted;

        public float RemainingSeconds =>
            _missionCountdown != null ? _missionCountdown.RemainingSeconds : 0f;

        public float TotalDurationSeconds =>
            missionDefinition != null ? missionDefinition.TotalDurationSeconds : 0f;

        private void Awake()
        {
            _log = PegaLogging.CreateScopedLogger<PegaMissionFlowCoordinator>(
                LogCategory,
                gameObject.name);

            timerHost = timerHost != null ? timerHost : GetComponent<UnityTimerHost>();
            activityRequestTrigger = activityRequestTrigger != null
                ? activityRequestTrigger
                : GetComponent<ActivityRequestTrigger>();

            string issue = string.Empty;
            if (missionDefinition == null || !missionDefinition.TryValidate(out issue))
            {
                LogConfigurationError(
                    missionDefinition == null
                        ? "Mission Definition asset is not assigned."
                        : issue);
                enabled = false;
                return;
            }

            if (timerHost == null || activityRequestTrigger == null)
            {
                LogConfigurationError(
                    "Mission Flow Coordinator requires a UnityTimerHost and an ActivityRequestTrigger in its Route scene.");
                enabled = false;
                return;
            }

            ConfigureTimers();
            if (!_isConfigured)
            {
                enabled = false;
                return;
            }

            _requestEventBinding = activityRequestTrigger.SubscribeRequestEvents(
                OnActivityRequestEvent);
        }

        private void OnDestroy()
        {
            StopTimers();

            if (_requestEventBinding != null)
            {
                _requestEventBinding.Dispose();
                _requestEventBinding = null;
            }

            if (timerHost != null)
            {
                if (_missionCountdown != null)
                {
                    timerHost.Unregister(_missionCountdown);
                }

                if (_preparationBoundary != null)
                {
                    timerHost.Unregister(_preparationBoundary);
                }

                if (_assaultBoundary != null)
                {
                    timerHost.Unregister(_assaultBoundary);
                }
            }
        }

        protected override void OnRouteContentEntered(RouteContentLifecycleContext context)
        {
            _isRouteActive = context.Route != null &&
                context.Binding != null &&
                context.Binding.Route == context.Route;

            if (!_isRouteActive)
            {
                _log.Error(
                    "Mission Flow Coordinator entered Route Content without a matching Route binding.",
                    LogFields.Field("route", context.Route != null ? context.Route.RouteName : "<missing>"));
                return;
            }

            _log.Info(
                "Mission flow is active for this Route execution.",
                LogFields.Field("missionId", missionDefinition.MissionId),
                LogFields.Field("route", context.Route.RouteName),
                LogFields.Field("totalDurationSeconds", missionDefinition.TotalDurationSeconds));
        }

        protected override void OnRouteContentExited(RouteContentLifecycleContext context)
        {
            if (!_isRouteActive)
            {
                return;
            }

            StopTimers();
            _pendingActivity = null;
            _pendingActivityReason = null;
            _isRouteActive = false;
        }

        public void OnActivityTransitionCommitted(RouteActivityTransitionContext context)
        {
            if (!_isConfigured || !_isRouteActive)
            {
                return;
            }

            PegaMissionPhase committedPhase = ResolvePhase(context.CurrentActivity);
            if (committedPhase != PegaMissionPhase.Inactive)
            {
                _currentPhase = committedPhase;
            }

            if (context.CurrentActivity == missionDefinition.PreparationActivity)
            {
                StartTimeline();
            }
            else if (context.CurrentActivity == missionDefinition.ResultsActivity)
            {
                _hasCompleted = true;
                StopTimers();
            }
        }

        private void ConfigureTimers()
        {
            _missionCountdown = new CountdownTimer(
                missionDefinition.TotalDurationSeconds,
                TimerTimeMode.Scaled);
            _preparationBoundary = new CountdownTimer(
                missionDefinition.AssaultStartsAtSeconds,
                TimerTimeMode.Scaled);
            _assaultBoundary = new CountdownTimer(
                missionDefinition.EscapeStartsAtSeconds,
                TimerTimeMode.Scaled);

            _missionCountdown.Completed += OnMissionCountdownCompleted;
            _preparationBoundary.Completed += OnPreparationBoundaryReached;
            _assaultBoundary.Completed += OnAssaultBoundaryReached;

            bool missionRegistered = timerHost.Register(_missionCountdown);
            bool preparationRegistered = timerHost.Register(_preparationBoundary);
            bool assaultRegistered = timerHost.Register(_assaultBoundary);

            if (missionRegistered && preparationRegistered && assaultRegistered)
            {
                _isConfigured = true;
                return;
            }

            if (missionRegistered)
            {
                timerHost.Unregister(_missionCountdown);
            }

            if (preparationRegistered)
            {
                timerHost.Unregister(_preparationBoundary);
            }

            if (assaultRegistered)
            {
                timerHost.Unregister(_assaultBoundary);
            }

            LogConfigurationError(
                "Foundation timers could not all be registered with the Route-owned UnityTimerHost.");
        }

        private void StartTimeline()
        {
            if (_hasStarted || _hasCompleted)
            {
                return;
            }

            _hasStarted = true;
            _currentPhase = PegaMissionPhase.Preparation;
            _missionCountdown.Start();
            _preparationBoundary.Start();
            _assaultBoundary.Start();

            _log.Info(
                "Mission timeline started when Preparation was committed by the Framework.",
                LogFields.Field("missionId", missionDefinition.MissionId),
                LogFields.Field("preparationDurationSeconds", missionDefinition.PreparationDurationSeconds),
                LogFields.Field("assaultDurationSeconds", missionDefinition.AssaultDurationSeconds),
                LogFields.Field("escapeDurationSeconds", missionDefinition.EscapeDurationSeconds),
                LogFields.Field("totalDurationSeconds", missionDefinition.TotalDurationSeconds));
        }

        private void OnPreparationBoundaryReached()
        {
            if (_hasCompleted || !_isRouteActive)
            {
                return;
            }

            RequestActivity(
                missionDefinition.AssaultActivity,
                "Preparation duration elapsed.");
        }

        private void OnAssaultBoundaryReached()
        {
            if (_hasCompleted || !_isRouteActive)
            {
                return;
            }

            RequestActivity(
                missionDefinition.EscapeActivity,
                "Assault duration elapsed.");
        }

        private void OnMissionCountdownCompleted()
        {
            if (_hasCompleted || !_isRouteActive)
            {
                return;
            }

            RequestActivity(
                missionDefinition.ResultsActivity,
                "Mission timeline completed.");
        }

        private void RequestActivity(ActivityAsset target, string reason)
        {
            if (target == null || activityRequestTrigger == null)
            {
                LogConfigurationError(
                    "Mission phase transition requires a configured Activity target and ActivityRequestTrigger.");
                return;
            }

            _pendingActivity = target;
            _pendingActivityReason = reason;
            TrySubmitPendingActivity();
        }

        private void TrySubmitPendingActivity()
        {
            if (!_isRouteActive ||
                activityRequestTrigger == null ||
                activityRequestTrigger.IsRequestInFlight ||
                _pendingActivity == null)
            {
                return;
            }

            ActivityAsset target = _pendingActivity;
            string reason = _pendingActivityReason;
            _pendingActivity = null;
            _pendingActivityReason = null;

            activityRequestTrigger.TargetActivity = target;
            _log.Info(
                "Mission timeline requested the next Activity.",
                LogFields.Field("missionId", missionDefinition.MissionId),
                LogFields.Field("targetActivity", target.ActivityName),
                LogFields.Field("reason", reason));
            activityRequestTrigger.RequestActivity();
        }

        private void OnActivityRequestEvent(ActivityRequestTriggerEvent requestEvent)
        {
            if (requestEvent == null ||
                requestEvent.Trigger != activityRequestTrigger ||
                !requestEvent.IsCompleted)
            {
                return;
            }

            if (!requestEvent.Succeeded)
            {
                _log.Warning(
                    "Mission Activity request did not succeed; the Framework remains the authority for the committed Activity.",
                    LogFields.Field("missionId", missionDefinition.MissionId),
                    LogFields.Field("targetActivity", requestEvent.TargetActivity != null
                        ? requestEvent.TargetActivity.ActivityName
                        : "<missing>"),
                    LogFields.Field("outcome", requestEvent.Outcome),
                    LogFields.Field("message", requestEvent.Message));
            }

            TrySubmitPendingActivity();
        }

        private void StopTimers()
        {
            _missionCountdown?.Stop();
            _preparationBoundary?.Stop();
            _assaultBoundary?.Stop();
        }

        private PegaMissionPhase ResolvePhase(ActivityAsset activity)
        {
            if (activity == null)
            {
                return PegaMissionPhase.Inactive;
            }

            if (activity == missionDefinition.PreparationActivity)
            {
                return PegaMissionPhase.Preparation;
            }

            if (activity == missionDefinition.AssaultActivity)
            {
                return PegaMissionPhase.Assault;
            }

            if (activity == missionDefinition.EscapeActivity)
            {
                return PegaMissionPhase.Escape;
            }

            if (activity == missionDefinition.ResultsActivity)
            {
                return PegaMissionPhase.Results;
            }

            return PegaMissionPhase.Inactive;
        }

        private void LogConfigurationError(string issue)
        {
            if (_log == null)
            {
                _log = PegaLogging.CreateScopedLogger<PegaMissionFlowCoordinator>(
                    LogCategory,
                    gameObject.name);
            }

            _log.Error(
                "Mission Flow Coordinator configuration is invalid.",
                LogFields.Field("missionId", missionDefinition != null
                    ? missionDefinition.MissionId
                    : "<missing>"),
                LogFields.Field("issue", issue));
        }
    }
}
