using Immersive.Framework.Actors;
using Immersive.Framework.RouteLifecycle;
using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Attacks.Runtime;
using PEGA.Diagnostics;
using UnityEngine;

namespace PEGA.GameFlow.Mission
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ActorOccurrenceQueryBinding))]
    [RequireComponent(typeof(ActorOccurrenceReferenceBinding))]
    [AddComponentMenu("PEGA/Game Flow/Mission/Player Attack Recognition Access")]
    public sealed class PegaMissionPlayerAttackRecognitionAccess : RouteContentBehaviour
    {
        private const string LogCategory = "PEGA.Gameplay.Attack.Recognition";

        [SerializeField]
        [Tooltip("Consulta física de Actors pertencente à Route da missão.")]
        private ActorOccurrenceQueryBinding actorRecognitionQuery;

        [SerializeField]
        [Tooltip("Referência oficial ao Slot do Player cuja mecânica receberá a consulta.")]
        private ActorOccurrenceReferenceBinding playerActorReference;

        private PegaActorAttackMechanic _boundAttackMechanic;
        private ScopedLogger _log;
        private bool _isRouteActive;
        private string _lastDiagnostic = string.Empty;

        private void Awake()
        {
            _log = PegaLogging.CreateScopedLogger<PegaMissionPlayerAttackRecognitionAccess>(
                LogCategory,
                gameObject.name);
            actorRecognitionQuery = actorRecognitionQuery != null
                ? actorRecognitionQuery
                : GetComponent<ActorOccurrenceQueryBinding>();
            playerActorReference = playerActorReference != null
                ? playerActorReference
                : GetComponent<ActorOccurrenceReferenceBinding>();
        }

        private void OnEnable()
        {
            if (!_isRouteActive || playerActorReference == null)
            {
                return;
            }

            playerActorReference.Changed -= OnPlayerReferenceChanged;
            playerActorReference.Changed += OnPlayerReferenceChanged;
            RefreshPlayerBinding();
        }
        protected override void OnRouteContentEntered(RouteContentLifecycleContext context)
        {
            _isRouteActive = context.Route != null &&
                context.Binding != null &&
                context.Binding.Route == context.Route;
            if (!_isRouteActive)
            {
                ReportConfigurationError("Player attack recognition access entered without a matching Route binding.");
                return;
            }

            if (actorRecognitionQuery == null || playerActorReference == null)
            {
                ReportConfigurationError(
                    "Player attack recognition access requires a Route Actor query and a Player Slot reference.");
                return;
            }

            playerActorReference.Changed -= OnPlayerReferenceChanged;
            playerActorReference.Changed += OnPlayerReferenceChanged;
            RefreshPlayerBinding();
        }

        protected override void OnRouteContentExited(RouteContentLifecycleContext context)
        {
            _isRouteActive = false;
            StopWatchingPlayer();
            DetachFromPlayer();
        }

        private void OnDisable()
        {
            StopWatchingPlayer();
            DetachFromPlayer();
        }

        private void OnApplicationQuit()
        {
            StopWatchingPlayer();
            DetachFromPlayer();
        }

        private void OnPlayerReferenceChanged(ActorOccurrenceReferenceChange change) =>
            RefreshPlayerBinding();

        private void RefreshPlayerBinding()
        {
            if (!_isRouteActive ||
                actorRecognitionQuery == null ||
                playerActorReference == null ||
                !playerActorReference.TryGetCurrent(out ActorOccurrenceResolution player) ||
                !player.Succeeded ||
                player.Occurrence.ActorRoot == null)
            {
                DetachFromPlayer();
                return;
            }

            GameObject playerRoot = player.Occurrence.ActorRoot;
            PegaActorAttackMechanic attackMechanic =
                playerRoot.GetComponent<PegaActorAttackMechanic>();
            if (attackMechanic == null || attackMechanic.gameObject != playerRoot)
            {
                DetachFromPlayer();
                ReportConfigurationError(
                    "The current Player Actor root does not contain PegaActorAttackMechanic.");
                return;
            }

            if (ReferenceEquals(_boundAttackMechanic, attackMechanic))
            {
                _lastDiagnostic = string.Empty;
                return;
            }

            DetachFromPlayer();
            if (!attackMechanic.TryBindRecognitionQuery(actorRecognitionQuery, out string diagnostic))
            {
                ReportConfigurationError(diagnostic);
                return;
            }

            _boundAttackMechanic = attackMechanic;
            _lastDiagnostic = string.Empty;
            _log.Info(
                "Route Actor recognition query was connected to the current Player Actor.",
                LogFields.Field("route", gameObject.name),
                LogFields.Field("playerRoot", playerRoot.name),
                LogFields.Field("actorOccurrenceId", player.Occurrence.Id.ToString()),
                LogFields.Field("queryAnchor", actorRecognitionQuery.gameObject.name));
        }

        private void StopWatchingPlayer()
        {
            if (playerActorReference != null)
            {
                playerActorReference.Changed -= OnPlayerReferenceChanged;
            }
        }

        private void DetachFromPlayer()
        {
            PegaActorAttackMechanic attackMechanic = _boundAttackMechanic;
            _boundAttackMechanic = null;
            attackMechanic?.UnbindRecognitionQuery(actorRecognitionQuery);
        }

        private void ReportConfigurationError(string diagnostic)
        {
            if (string.IsNullOrWhiteSpace(diagnostic) ||
                string.Equals(_lastDiagnostic, diagnostic, System.StringComparison.Ordinal))
            {
                return;
            }

            _lastDiagnostic = diagnostic;
            _log.Error(
                "Player attack recognition access is not configured.",
                LogFields.Field("route", gameObject.name),
                LogFields.Field("diagnostic", diagnostic));
        }
    }
}

