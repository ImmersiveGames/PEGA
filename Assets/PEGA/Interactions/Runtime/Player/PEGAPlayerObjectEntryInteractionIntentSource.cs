using System;
using System.Collections.Generic;
using Immersive.Framework.PlayerParticipation;
using Immersive.Framework.ObjectEntry;
using Immersive.Logging.Loggers;
using Immersive.Logging.Records;
using PEGA.Diagnostics;
using PEGA.Interactions.Core;
using PEGA.Interactions.Runtime.Actor;
using PEGA.Interactions.Runtime.ObjectEntry;
using PEGA.Player.Perception;
using PEGA.Selection.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PEGA.Interactions.Runtime.Player
{
    /// <summary>A current-focus action list awaiting a contextual menu choice.</summary>
    public sealed class PegaPlayerObjectEntryActionChoiceRequest
    {
        internal PegaPlayerObjectEntryActionChoiceRequest(
            PegaPlayerObjectEntryCandidate candidate,
            IReadOnlyList<PegaObjectInteractionAction> actions,
            PEGAPlayerObjectEntryInteractionOccurrenceAuthority authority)
        {
            Candidate = candidate;
            Actions = actions;
            Authority = authority;
        }

        public PegaPlayerObjectEntryCandidate Candidate { get; }
        public IReadOnlyList<PegaObjectInteractionAction> Actions { get; }
        internal PEGAPlayerObjectEntryInteractionOccurrenceAuthority Authority { get; }
    }

    /// <summary>Turns the authored Interact press into a request for the single current Player focus.</summary>
    [DefaultExecutionOrder(-80)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerGameplayInputReader))]
    [RequireComponent(typeof(PEGAActorObjectInteractionMechanic))]
    [RequireComponent(typeof(PegaPlayerObjectEntrySelectionSource))]
    [AddComponentMenu("PEGA/Interaction/Player/Object Entry Intent Source")]
    public sealed class PEGAPlayerObjectEntryInteractionIntentSource : MonoBehaviour
    {
        private const string LogCategory = "PEGA.Gameplay.ObjectInteraction.Input";

        [SerializeField]
        [Tooltip("Authored InputActionReference for the Interact Button action in the gameplay map.")]
        private InputActionReference interactAction;

        private PlayerGameplayInputReader _inputReader;
        private PEGAActorObjectInteractionMechanic _interactionMechanic;
        private PegaPlayerObjectEntrySelectionSource _selectionSource;
        private PegaPlayerCustodyTransportMechanic _custodyTransportMechanic;
        private ScopedLogger _log;
        private string _lastDiagnostic = string.Empty;
        private bool _hasLoggedGameplayInputAvailability;
        private bool _lastGameplayInputAvailable;

        public event Action<PegaPlayerObjectEntryActionChoiceRequest> ActionChoiceRequested;

        public PegaPlayerObjectEntryActionChoiceRequest PendingActionChoice { get; private set; }
        public string LastDiagnostic => _lastDiagnostic;

        private void Awake()
        {
            _inputReader = GetComponent<PlayerGameplayInputReader>();
            _interactionMechanic = GetComponent<PEGAActorObjectInteractionMechanic>();
            _selectionSource = GetComponent<PegaPlayerObjectEntrySelectionSource>();
            _custodyTransportMechanic = GetComponent<PegaPlayerCustodyTransportMechanic>();
            _log = PegaLogging.CreateScopedLogger<PEGAPlayerObjectEntryInteractionIntentSource>(
                LogCategory,
                gameObject.name);
            if (interactAction == null)
            {
                ReportInputFailure("An Interact InputActionReference has not been assigned to the Player Actor.");
            }
        }

        private void Update()
        {
            if (_inputReader == null)
            {
                ReportInputFailure("The Player Actor does not have a Player Gameplay Input Reader.");
                return;
            }

            bool gameplayInputAvailable = _inputReader.RuntimeGameplayAvailable;
            if (!_hasLoggedGameplayInputAvailability ||
                gameplayInputAvailable != _lastGameplayInputAvailable)
            {
                _log?.Debug(
                    "Player Object Entry input availability changed.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("inputAction", GetInteractActionName()),
                    LogFields.Field("runtimeGameplayAvailable", gameplayInputAvailable),
                    LogFields.Field("diagnostic", _inputReader.Diagnostic));
                _hasLoggedGameplayInputAvailability = true;
                _lastGameplayInputAvailable = gameplayInputAvailable;
            }

            if (!gameplayInputAvailable)
            {
                return;
            }

            if (!_inputReader.TryWasPressedThisFrame(interactAction, out bool wasPressed))
            {
                ReportInputFailure(_inputReader.Diagnostic);
                return;
            }

            if (!wasPressed)
            {
                return;
            }

            if (_custodyTransportMechanic != null && _custodyTransportMechanic.IsCarrying)
            {
                PendingActionChoice = null;
                GameObject carriedActor = _custodyTransportMechanic.CarriedActorRoot;
                if (_custodyTransportMechanic.TryRelease(out bool wasCaptured, out string releaseDiagnostic))
                {
                    _lastDiagnostic = string.Empty;
                    _log?.Info(
                        "Player Interact released the carried Actor.",
                        LogFields.Field("actorRoot", gameObject.name),
                        LogFields.Field("targetRoot", carriedActor != null ? carriedActor.name : "<missing>"),
                        LogFields.Field("captured", wasCaptured));
                }
                else
                {
                    _lastDiagnostic = releaseDiagnostic;
                    _log?.Warning(
                        "Player Interact could not release the carried Actor.",
                        LogFields.Field("actorRoot", gameObject.name),
                        LogFields.Field("targetRoot", carriedActor != null ? carriedActor.name : "<missing>"),
                        LogFields.Field("diagnostic", releaseDiagnostic));
                }

                return;
            }
            _lastDiagnostic = string.Empty;
            string selectionDiagnostic = _selectionSource != null
                ? _selectionSource.BuildInputDiagnosticSummary()
                : "selectionSource=missing";
            if (_selectionSource == null || _selectionSource.CurrentSelection == null)
            {
                PendingActionChoice = null;
                _log?.Info(
                    "Player Interact input was received without a selected Object Entry.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("inputAction", GetInteractActionName()),
                    LogFields.Field("selectionDiagnostic", selectionDiagnostic));
                return;
            }

            PegaPlayerObjectEntryCandidate candidate = _selectionSource.CurrentSelection;
            _log?.Info(
                "Player Interact input was received for the selected Object Entry.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("inputAction", GetInteractActionName()),
                LogFields.Field("objectEntryId", candidate.ObjectEntryId.StableText),
                LogFields.Field("selectionDiagnostic", selectionDiagnostic));
            if (_interactionMechanic == null)
            {
                ReportInputFailure("The Player Actor does not have an Object Interaction Mechanic.");
                return;
            }

            PEGAPlayerObjectEntryInteractionOccurrenceAuthority authority =
                new PEGAPlayerObjectEntryInteractionOccurrenceAuthority(
                    _selectionSource,
                    candidate.Occurrence,
                    candidate.ObjectEntryId);
            if (!_interactionMechanic.TryGetAvailableActions(
                    candidate.Occurrence,
                    authority,
                    out PegaObjectInteractionRequest request,
                    out IReadOnlyList<PegaObjectInteractionAction> actions,
                    out string diagnostic) || actions == null || actions.Count == 0)
            {
                PendingActionChoice = null;
                diagnostic = string.IsNullOrWhiteSpace(diagnostic)
                    ? "The selected Object Entry has no executable action for this Player."
                    : diagnostic;
                _lastDiagnostic = diagnostic;
                _log?.Warning(
                    "The selected Object Entry had no executable action for this Interact press.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("inputAction", GetInteractActionName()),
                    LogFields.Field("objectEntryId", candidate.ObjectEntryId.StableText),
                    LogFields.Field("diagnostic", diagnostic),
                    LogFields.Field("selectionDiagnostic", selectionDiagnostic));
                return;
            }

            if (actions.Count == 1)
            {
                PendingActionChoice = null;
                TryStartAction(actions[0], request, authority, out _);
                return;
            }

            PendingActionChoice = new PegaPlayerObjectEntryActionChoiceRequest(
                candidate,
                actions,
                authority);
            _log?.Info(
                "Player Interact is waiting for a contextual action choice.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("objectEntryId", candidate.ObjectEntryId.StableText),
                LogFields.Field("availableActionCount", actions.Count));
            ActionChoiceRequested?.Invoke(PendingActionChoice);
        }

        public bool TryStartActionChoice(
            PegaPlayerObjectEntryActionChoiceRequest choice,
            PegaObjectInteractionAction action,
            out long executionId,
            out string diagnostic)
        {
            executionId = 0;
            diagnostic = string.Empty;
            if (_custodyTransportMechanic != null && _custodyTransportMechanic.IsCarrying)
            {
                diagnostic = "The Player cannot start a normal Object Entry action while carrying an Actor.";
                return false;
            }
            if (choice == null || action == null || choice.Candidate == null ||
                _selectionSource == null || _selectionSource.CurrentSelection == null ||
                _selectionSource.CurrentSelection.Occurrence != choice.Candidate.Occurrence ||
                _selectionSource.CurrentSelection.ObjectEntryId != choice.Candidate.ObjectEntryId)
            {
                diagnostic = "The Player action choice is stale or no longer belongs to the current focus.";
                return false;
            }

            if (!ContainsAction(choice.Actions, action) ||
                !_interactionMechanic.TryGetAvailableActions(
                    choice.Candidate.Occurrence,
                    choice.Authority,
                    out PegaObjectInteractionRequest request,
                    out IReadOnlyList<PegaObjectInteractionAction> currentActions,
                    out diagnostic) ||
                !ContainsAction(currentActions, action))
            {
                if (string.IsNullOrWhiteSpace(diagnostic))
                {
                    diagnostic = "The chosen action is no longer offered and executable for the current focus.";
                }

                return false;
            }

            bool started = TryStartAction(action, request, choice.Authority, out executionId);
            diagnostic = _lastDiagnostic;
            return started;
        }

        private bool TryStartAction(
            PegaObjectInteractionAction action,
            PegaObjectInteractionRequest request,
            PEGAPlayerObjectEntryInteractionOccurrenceAuthority authority,
            out long executionId)
        {
            bool started = _interactionMechanic.TryStart(
                action,
                request,
                out executionId,
                out string diagnostic);
            _lastDiagnostic = diagnostic;
            if (started)
            {
                authority.MarkExecutionStarted();
                _log?.Info(
                    "Player started an Object Entry action.",
                    LogFields.Field("actorRoot", gameObject.name),
                    LogFields.Field("action", action.DisplayName),
                    LogFields.Field("objectEntryId", request.ObjectEntryId.StableText),
                    LogFields.Field("executionId", executionId));
            }
            else if (!string.IsNullOrWhiteSpace(diagnostic))
            {
                ReportInputFailure(diagnostic);
            }

            return started;
        }

        private string GetInteractActionName() =>
            interactAction != null && interactAction.action != null
                ? interactAction.action.name
                : "<unassigned>";

        private static bool ContainsAction(
            IReadOnlyList<PegaObjectInteractionAction> actions,
            PegaObjectInteractionAction action)
        {
            if (actions == null || action == null)
            {
                return false;
            }

            for (int index = 0; index < actions.Count; index++)
            {
                if (actions[index] == action)
                {
                    return true;
                }
            }

            return false;
        }

        private void ReportInputFailure(string diagnostic)
        {
            if (string.IsNullOrWhiteSpace(diagnostic) ||
                string.Equals(_lastDiagnostic, diagnostic, StringComparison.Ordinal))
            {
                return;
            }

            _lastDiagnostic = diagnostic;
            _log?.Error(
                "Player Interact input could not request an Object Entry action.",
                LogFields.Field("actorRoot", gameObject.name),
                LogFields.Field("diagnostic", diagnostic));
        }
    }
}
