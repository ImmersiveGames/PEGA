using Immersive.Framework.Actors;
using Immersive.Framework.ObjectEntry;
using Immersive.Framework.RouteLifecycle;
using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Diagnostics;
using PEGA.Player.Perception;
using UnityEngine;

namespace PEGA.GameFlow.Mission
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ObjectEntryOccurrenceQueryBinding))]
    [RequireComponent(typeof(ActorOccurrenceReferenceBinding))]
    [AddComponentMenu("PEGA/Game Flow/Mission/Player Object Entry Recognition Access")]
    public sealed class PegaMissionPlayerObjectEntryRecognitionAccess : RouteContentBehaviour
    {
        private const string LogCategory = "PEGA.Gameplay.ObjectInteraction.Recognition";

        [SerializeField]
        [Tooltip("Route-scoped Object Entry query used to recognize supplied physical colliders.")]
        private ObjectEntryOccurrenceQueryBinding objectEntryRecognitionQuery;

        [SerializeField]
        [Tooltip("Official Player Slot reference used to bind discovery to the current Player Actor.")]
        private ActorOccurrenceReferenceBinding playerActorReference;

        private PegaPlayerObjectEntryDiscoverySource _boundDiscoverySource;
        private ScopedLogger _log;
        private bool _isRouteActive;
        private string _lastDiagnostic = string.Empty;

        private void Awake()
        {
            _log = PegaLogging.CreateScopedLogger<PegaMissionPlayerObjectEntryRecognitionAccess>(
                LogCategory,
                gameObject.name);
            objectEntryRecognitionQuery = objectEntryRecognitionQuery != null
                ? objectEntryRecognitionQuery
                : GetComponent<ObjectEntryOccurrenceQueryBinding>();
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
                ReportConfigurationError("Player Object Entry access entered without a matching Route binding.");
                return;
            }

            if (objectEntryRecognitionQuery == null || playerActorReference == null)
            {
                ReportConfigurationError(
                    "Player Object Entry access requires a Route recognition query and an official Player Slot reference.");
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
            if (!_isRouteActive || objectEntryRecognitionQuery == null ||
                playerActorReference == null ||
                !playerActorReference.TryGetCurrent(out ActorOccurrenceResolution player) ||
                !player.Succeeded || player.Occurrence.ActorRoot == null)
            {
                DetachFromPlayer();
                return;
            }

            GameObject playerRoot = player.Occurrence.ActorRoot;
            PegaPlayerObjectEntryDiscoverySource discoverySource =
                playerRoot.GetComponent<PegaPlayerObjectEntryDiscoverySource>();
            if (discoverySource == null || discoverySource.gameObject != playerRoot)
            {
                DetachFromPlayer();
                ReportConfigurationError(
                    "The current Player Actor root does not contain PegaPlayerObjectEntryDiscoverySource.");
                return;
            }

            if (ReferenceEquals(_boundDiscoverySource, discoverySource))
            {
                _lastDiagnostic = string.Empty;
                return;
            }

            DetachFromPlayer();
            if (!discoverySource.TryBindRecognitionQuery(objectEntryRecognitionQuery, out string diagnostic))
            {
                ReportConfigurationError(diagnostic);
                return;
            }

            _boundDiscoverySource = discoverySource;
            _lastDiagnostic = string.Empty;
            _log.Info(
                "Route Object Entry recognition was connected to the current Player Actor.",
                LogFields.Field("route", gameObject.name),
                LogFields.Field("playerRoot", playerRoot.name),
                LogFields.Field("actorOccurrenceId", player.Occurrence.Id.ToString()),
                LogFields.Field("queryAnchor", objectEntryRecognitionQuery.gameObject.name));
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
            PegaPlayerObjectEntryDiscoverySource discoverySource = _boundDiscoverySource;
            _boundDiscoverySource = null;
            discoverySource?.UnbindRecognitionQuery(objectEntryRecognitionQuery);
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
                "Player Object Entry recognition access is not configured.",
                LogFields.Field("route", gameObject.name),
                LogFields.Field("diagnostic", diagnostic));
        }
    }
}
