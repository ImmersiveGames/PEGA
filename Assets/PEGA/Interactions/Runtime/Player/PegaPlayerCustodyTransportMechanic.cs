using System;
using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Actors.Runtime;
using PEGA.Diagnostics;
using PEGA.Gameplay.Runtime;
using UnityEngine;

namespace PEGA.Interactions.Runtime.Player
{
    /// <summary>Owns the single NPC carried by one Player and resolves release into custody or capture.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("PEGA/Interaction/Player/Custody Transport Mechanic")]
    public sealed class PegaPlayerCustodyTransportMechanic : MonoBehaviour
    {
        private const string LogCategory = "PEGA.Gameplay.PlayerCustodyTransport";

        [SerializeField]
        [Tooltip("Low rear anchor on the Player gameplay root where the carried Actor is dragged.")]
        private Transform carryAnchor;

        private ScopedLogger _log;
        private GameObject _carriedActorRoot;
        private PegaActorCombatState _carriedCombatState;
        private CharacterController _carriedCharacterController;
        private Transform _previousParent;
        private Vector3 _previousLocalPosition;
        private Quaternion _previousLocalRotation;
        private Vector3 _previousLocalScale;
        private bool _previousCharacterControllerEnabled;

        public bool IsCarrying => _carriedActorRoot != null;
        public GameObject CarriedActorRoot => _carriedActorRoot;

        private void Awake()
        {
            _log = PegaLogging.CreateScopedLogger<PegaPlayerCustodyTransportMechanic>(
                LogCategory,
                gameObject.name);

            if (carryAnchor == null || carryAnchor == transform || !carryAnchor.IsChildOf(transform))
            {
                _log.Error(
                    "Player custody transport requires a dedicated child carry anchor.",
                    LogFields.Field("playerRoot", gameObject.name),
                    LogFields.Field("carryAnchorAvailable", carryAnchor != null));
                enabled = false;
                return;
            }

            _log.Info(
                "Player custody transport mechanic initialized.",
                LogFields.Field("playerRoot", gameObject.name),
                LogFields.Field("carryAnchor", carryAnchor.name));
        }

        public bool TryBeginTransport(GameObject targetRoot, out string diagnostic)
        {
            diagnostic = string.Empty;
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy || carryAnchor == null)
            {
                diagnostic = "Player custody transport is not configured or active.";
                return false;
            }

            if (IsCarrying)
            {
                diagnostic = "This Player is already carrying one Actor.";
                _log?.Warning(
                    "Player cannot carry another Actor while its carrier slot is occupied.",
                    LogFields.Field("playerRoot", gameObject.name),
                    LogFields.Field("carriedActor", _carriedActorRoot.name));
                return false;
            }

            if (targetRoot == null || targetRoot == gameObject)
            {
                diagnostic = "Transport requires a different, available Actor root.";
                return false;
            }

            PegaActorCombatState combatState = targetRoot.GetComponent<PegaActorCombatState>();
            CharacterController characterController = targetRoot.GetComponent<CharacterController>();
            if (combatState == null || characterController == null)
            {
                diagnostic = "The target requires a combat state and CharacterController on its Actor root.";
                _log?.Warning(
                    "Player cannot start transport for an Actor with an incomplete root composition.",
                    LogFields.Field("playerRoot", gameObject.name),
                    LogFields.Field("targetRoot", targetRoot.name),
                    LogFields.Field("combatStateAvailable", combatState != null),
                    LogFields.Field("characterControllerAvailable", characterController != null));
                return false;
            }

            Transform targetTransform = targetRoot.transform;
            Transform previousParent = targetTransform.parent;
            Vector3 previousLocalPosition = targetTransform.localPosition;
            Quaternion previousLocalRotation = targetTransform.localRotation;
            Vector3 previousLocalScale = targetTransform.localScale;
            bool previousControllerEnabled = characterController.enabled;

            if (!combatState.TryBeginTransport(out diagnostic))
                return false;

            try
            {
                characterController.enabled = false;
                targetTransform.SetParent(carryAnchor, true);
                targetTransform.localPosition = Vector3.zero;
                targetTransform.localRotation = Quaternion.identity;
            }
            catch (Exception exception)
            {
                RestoreBeforeTransport(
                    targetTransform,
                    previousParent,
                    previousLocalPosition,
                    previousLocalRotation,
                    previousLocalScale,
                    characterController,
                    previousControllerEnabled);
                combatState.TryEndTransport(out _);
                diagnostic = $"The Actor could not attach to the Player carry anchor: {exception.Message}";
                _log?.Error(
                    "Player custody transport failed while attaching the Actor.",
                    LogFields.Field("playerRoot", gameObject.name),
                    LogFields.Field("targetRoot", targetRoot.name),
                    LogFields.Field("diagnostic", diagnostic));
                return false;
            }

            _carriedActorRoot = targetRoot;
            _carriedCombatState = combatState;
            _carriedCharacterController = characterController;
            _previousParent = previousParent;
            _previousLocalPosition = previousLocalPosition;
            _previousLocalRotation = previousLocalRotation;
            _previousLocalScale = previousLocalScale;
            _previousCharacterControllerEnabled = previousControllerEnabled;

            _log?.Info(
                "Player began dragging an Actor at the rear carry anchor.",
                LogFields.Field("playerRoot", gameObject.name),
                LogFields.Field("targetRoot", targetRoot.name),
                LogFields.Field("carryAnchor", carryAnchor.name));
            return true;
        }

        public bool TryRelease(out bool wasCaptured, out string diagnostic)
        {
            return TryReleaseInternal("interact", out wasCaptured, out diagnostic);
        }

        private void OnDisable()
        {
            if (_carriedActorRoot != null)
                TryReleaseInternal("player-disabled", out _, out _);
        }

        private bool TryReleaseInternal(string releaseReason, out bool wasCaptured, out string diagnostic)
        {
            wasCaptured = false;
            diagnostic = string.Empty;

            if (_carriedActorRoot == null)
            {
                ClearCarriedActor();
                diagnostic = "This Player is not carrying an Actor.";
                return false;
            }

            GameObject targetRoot = _carriedActorRoot;
            Transform targetTransform = targetRoot.transform;
            PegaActorCombatState combatState = _carriedCombatState != null
                ? _carriedCombatState
                : targetRoot.GetComponent<PegaActorCombatState>();
            CharacterController characterController = _carriedCharacterController != null
                ? _carriedCharacterController
                : targetRoot.GetComponent<CharacterController>();
            bool releaseWasExplicitlyRequested = string.Equals(releaseReason, "interact", StringComparison.Ordinal);
            string regionDiagnostic = releaseWasExplicitlyRequested
                ? string.Empty
                : "Prison capture was not evaluated during Player shutdown.";
            PegaPrisonRegion prisonRegion = releaseWasExplicitlyRequested
                ? FindContainingPrisonRegion(targetTransform.position, out regionDiagnostic)
                : null;

            try
            {
                targetTransform.SetParent(_previousParent, true);
                if (characterController != null)
                    characterController.enabled = _previousCharacterControllerEnabled;
            }
            catch (Exception exception)
            {
                diagnostic = $"The Actor could not be detached from the Player: {exception.Message}";
                _log?.Error(
                    "Player custody transport could not restore the Actor hierarchy.",
                    LogFields.Field("playerRoot", gameObject.name),
                    LogFields.Field("targetRoot", targetRoot.name),
                    LogFields.Field("diagnostic", diagnostic));
                return false;
            }

            bool transitionSucceeded;
            if (releaseWasExplicitlyRequested && prisonRegion != null && combatState != null)
            {
                transitionSucceeded = combatState.TryCompleteCapture(out diagnostic);
                wasCaptured = transitionSucceeded;
                if (!transitionSucceeded && combatState.IsBeingCarried)
                    combatState.TryEndTransport(out _);
            }
            else if (combatState != null)
            {
                transitionSucceeded = combatState.TryEndTransport(out diagnostic);
                if (!releaseWasExplicitlyRequested)
                    diagnostic = "Player shutdown released the Actor into custody without evaluating prison capture.";
            }
            else
            {
                transitionSucceeded = false;
                diagnostic = "The carried Actor no longer has a combat state.";
            }

            if (!transitionSucceeded && string.IsNullOrWhiteSpace(diagnostic))
                diagnostic = regionDiagnostic;

            ClearCarriedActor();
            _log?.Info(
                wasCaptured
                    ? "Player released an Actor inside the prison; capture is permanent."
                    : "Player released an Actor outside the prison; custody and paused recovery remain.",
                LogFields.Field("playerRoot", gameObject.name),
                LogFields.Field("targetRoot", targetRoot.name),
                LogFields.Field("releaseReason", releaseReason),
                LogFields.Field("regionId", prisonRegion != null ? prisonRegion.RegionId : "<none>"),
                LogFields.Field("releasePosition", targetTransform.position),
                LogFields.Field("captured", wasCaptured),
                LogFields.Field("transitionSucceeded", transitionSucceeded),
                LogFields.Field("diagnostic", diagnostic));
            return transitionSucceeded;
        }

        private PegaPrisonRegion FindContainingPrisonRegion(
            Vector3 worldPosition,
            out string diagnostic)
        {
            diagnostic = "No active prison region contains the release position.";
            PegaPrisonRegion[] regions = FindObjectsByType<PegaPrisonRegion>(FindObjectsSortMode.None);
            for (int index = 0; index < regions.Length; index++)
            {
                PegaPrisonRegion region = regions[index];
                if (region == null)
                    continue;

                if (region.ContainsWorldPosition(worldPosition, out string regionDiagnostic))
                {
                    diagnostic = string.Empty;
                    return region;
                }

                if (!string.IsNullOrWhiteSpace(regionDiagnostic))
                    diagnostic = regionDiagnostic;
            }

            return null;
        }

        private void RestoreBeforeTransport(
            Transform targetTransform,
            Transform previousParent,
            Vector3 previousLocalPosition,
            Quaternion previousLocalRotation,
            Vector3 previousLocalScale,
            CharacterController characterController,
            bool previousControllerEnabled)
        {
            if (targetTransform != null)
            {
                targetTransform.SetParent(previousParent, false);
                targetTransform.localPosition = previousLocalPosition;
                targetTransform.localRotation = previousLocalRotation;
                targetTransform.localScale = previousLocalScale;
            }

            if (characterController != null)
                characterController.enabled = previousControllerEnabled;
        }

        private void ClearCarriedActor()
        {
            _carriedActorRoot = null;
            _carriedCombatState = null;
            _carriedCharacterController = null;
            _previousParent = null;
            _previousLocalPosition = Vector3.zero;
            _previousLocalRotation = Quaternion.identity;
            _previousLocalScale = Vector3.one;
            _previousCharacterControllerEnabled = false;
        }
    }
}