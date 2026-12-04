using System.Collections.Generic;
using PEGA.Interactions.Core;
using UnityEngine;

namespace PEGA.Interactions.Runtime.Actor
{
    /// <summary>Actor-owned entry point for requesting operations offered by an Object Entry.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("PEGA/Interaction/Actor/Object Interaction Mechanic")]
    public sealed class PEGAActorObjectInteractionMechanic : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("The interaction participant represented by this Actor root.")]
        private PegaObjectInteractionParticipant participant = PegaObjectInteractionParticipant.Player;

        public PegaObjectInteractionParticipant Participant => participant;

        public bool TryGetAvailableActions(
            GameObject targetRoot,
            IPegaObjectInteractionOccurrenceAuthority occurrenceAuthority,
            out PegaObjectInteractionRequest request,
            out IReadOnlyList<PegaObjectInteractionAction> actions,
            out string diagnostic)
        {
            request = default;
            actions = System.Array.Empty<PegaObjectInteractionAction>();
            diagnostic = string.Empty;
            if (!isActiveAndEnabled ||
                !PegaObjectInteractionRequest.TryCreate(
                    participant,
                    gameObject,
                    targetRoot,
                    occurrenceAuthority,
                    out request,
                    out diagnostic))
            {
                return false;
            }

            PegaObjectEntryInteractionAggregator aggregator =
                targetRoot.GetComponent<PegaObjectEntryInteractionAggregator>();
            if (aggregator == null)
            {
                diagnostic = "The selected Object Entry root has no interaction offer aggregator.";
                return false;
            }

            return aggregator.TryGetAvailableActions(request, out actions, out diagnostic);
        }

        public bool TryStart(
            PegaObjectInteractionAction action,
            PegaObjectInteractionRequest request,
            out long executionId,
            out string diagnostic)
        {
            executionId = 0;
            if (!isActiveAndEnabled || request.ActorRoot != gameObject || request.Participant != participant)
            {
                diagnostic = "The request must belong to this active Actor and its composed participant type.";
                return false;
            }

            if (request.TargetRoot == null)
            {
                diagnostic = "The Object Entry target is no longer available.";
                return false;
            }

            PegaObjectEntryInteractionAggregator aggregator =
                request.TargetRoot.GetComponent<PegaObjectEntryInteractionAggregator>();
            if (aggregator == null)
            {
                diagnostic = "The selected Object Entry root has no interaction offer aggregator.";
                return false;
            }

            return aggregator.TryStart(action, request, out executionId, out diagnostic);
        }
    }
}
