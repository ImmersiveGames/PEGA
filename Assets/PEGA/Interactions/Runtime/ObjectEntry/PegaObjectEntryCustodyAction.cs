using Immersive.Framework.Actors;
using PEGA.Actors.Runtime;
using PEGA.Interactions.Core;
using UnityEngine;

namespace PEGA.Interactions.Runtime.ObjectEntry
{
    /// <summary>Places an incapacitated non-player Actor under custody for the Player.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("PEGA/Interaction/Object Entry/Actions/Take Into Custody")]
    public sealed class PegaObjectEntryCustodyAction : PegaObjectInteractionAction
    {
        private long _committedExecutionId;

        public override string DisplayName => "Take Into Custody";

        protected override bool CanExecute(
            PegaObjectInteractionRequest request,
            out string diagnostic)
        {
            if (request.Participant != PegaObjectInteractionParticipant.Player ||
                request.ActorRoot == request.TargetRoot)
            {
                diagnostic = "Only a Player Actor can place a different Actor under custody.";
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
                diagnostic = "Custody is offered only for a declared non-player Actor.";
                return false;
            }

            PegaActorCombatState combatState = request.TargetRoot.GetComponent<PegaActorCombatState>();
            if (combatState == null || !combatState.CanEnterCustody)
            {
                diagnostic = "The target must be an active non-player Actor in the seated incapacitated phase.";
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

            PegaActorCombatState combatState = request.TargetRoot.GetComponent<PegaActorCombatState>();
            if (combatState == null || !combatState.TryEnterCustody(out diagnostic))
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
                    "Custody did not commit for this interaction execution.");
                return;
            }

            CompleteExecution(
                executionId,
                PegaObjectInteractionExecutionStatus.Succeeded,
                "The NPC entered custody immediately; recovery is paused.");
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