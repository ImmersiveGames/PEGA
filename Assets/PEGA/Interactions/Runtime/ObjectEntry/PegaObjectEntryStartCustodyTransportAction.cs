using Immersive.Framework.Actors;
using PEGA.Actors.Runtime;
using PEGA.Interactions.Core;
using PEGA.Interactions.Runtime.Player;
using UnityEngine;

namespace PEGA.Interactions.Runtime.ObjectEntry
{
    /// <summary>Starts dragging a non-player Actor that is already in custody.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("PEGA/Interaction/Object Entry/Actions/Start Custody Transport")]
    public sealed class PegaObjectEntryStartCustodyTransportAction : PegaObjectInteractionAction
    {
        private long _committedExecutionId;

        public override string DisplayName => "Drag to Prison";

        // Starting transport consumes the discovery occurrence by disabling the target controller.
        // The synchronous commit is authoritative; no later discovery check should turn it into failure.
        protected override bool RequiresCurrentAuthorityDuringExecution => false;

        protected override bool CanExecute(
            PegaObjectInteractionRequest request,
            out string diagnostic)
        {
            if (request.Participant != PegaObjectInteractionParticipant.Player ||
                request.ActorRoot == request.TargetRoot)
            {
                diagnostic = "Only a Player Actor can start transport for a different Actor.";
                return false;
            }

            ActorDeclaration playerDeclaration = request.ActorRoot.GetComponent<ActorDeclaration>();
            if (playerDeclaration == null || playerDeclaration.ActorKind != ActorKind.Player)
            {
                diagnostic = "The interaction source must be declared as a Player Actor.";
                return false;
            }

            ActorDeclaration targetDeclaration = request.TargetRoot.GetComponent<ActorDeclaration>();
            if (targetDeclaration == null || targetDeclaration.ActorKind != ActorKind.NonPlayer)
            {
                diagnostic = "Transport is offered only for a declared non-player Actor.";
                return false;
            }

            PegaActorCombatState combatState = request.TargetRoot.GetComponent<PegaActorCombatState>();
            if (combatState == null || !combatState.IsInCustody ||
                combatState.IsBeingCarried || combatState.IsCaptured)
            {
                diagnostic = "The target must be in custody, released, and not permanently captured.";
                return false;
            }

            if (request.TargetRoot.GetComponent<CharacterController>() == null)
            {
                diagnostic = "The target Actor requires a CharacterController on its root for transport.";
                return false;
            }

            PegaPlayerCustodyTransportMechanic transport =
                request.ActorRoot.GetComponent<PegaPlayerCustodyTransportMechanic>();
            if (transport == null || transport.IsCarrying)
            {
                diagnostic = transport == null
                    ? "The Player has no custody transport mechanic."
                    : "The Player is already carrying one Actor.";
                return false;
            }

            diagnostic = string.Empty;
            return true;
        }

        protected override bool BeginExecution(
            PegaObjectInteractionRequest request,
            long executionId,
            out string diagnostic)
        {
            _committedExecutionId = 0;
            if (!CanExecute(request, out diagnostic))
                return false;

            PegaPlayerCustodyTransportMechanic transport =
                request.ActorRoot.GetComponent<PegaPlayerCustodyTransportMechanic>();
            if (transport == null || !transport.TryBeginTransport(request.TargetRoot, out diagnostic))
                return false;

            _committedExecutionId = executionId;
            diagnostic = string.Empty;
            return true;
        }

        protected override void TickExecution(
            PegaObjectInteractionRequest request,
            long executionId)
        {
            if (_committedExecutionId != executionId)
            {
                CompleteExecution(
                    executionId,
                    PegaObjectInteractionExecutionStatus.Failed,
                    "Custody transport did not begin for this interaction execution.");
                return;
            }

            CompleteExecution(
                executionId,
                PegaObjectInteractionExecutionStatus.Succeeded,
                "The Player began dragging the Actor in custody.");
        }

        protected override void OnExecutionCompleted(
            PegaObjectInteractionRequest request,
            long executionId,
            PegaObjectInteractionExecutionStatus status,
            string diagnostic)
        {
            if (_committedExecutionId == executionId)
                _committedExecutionId = 0;
        }
    }
}