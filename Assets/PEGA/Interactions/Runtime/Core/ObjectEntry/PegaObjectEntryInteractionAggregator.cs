using System.Collections.Generic;
using UnityEngine;

namespace PEGA.Interactions.Core
{
    /// <summary>Composes Object Entry offers without owning their operation rules.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("PEGA/Interaction/Object Entry/Interaction Aggregator")]
    public sealed class PegaObjectEntryInteractionAggregator : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Actions offered by this exact Object Entry root and the participants allowed to request each action.")]
        private PegaObjectInteractionOffer[] offers = System.Array.Empty<PegaObjectInteractionOffer>();

        public int OfferCount => offers != null ? offers.Length : 0;

        public bool IsOfferedTo(
            PegaObjectInteractionAction action,
            PegaObjectInteractionParticipant participant)
        {
            if (action == null || action.gameObject != gameObject ||
                !IsSupportedParticipant(participant) ||
                !TryValidateOfferComposition(out _))
            {
                return false;
            }

            PegaObjectInteractionParticipantMask participantMask = ToMask(participant);
            for (int index = 0; index < offers.Length; index++)
            {
                PegaObjectInteractionOffer offer = offers[index];
                if (offer.Action == action &&
                    (offer.Participants & participantMask) == participantMask)
                {
                    return true;
                }
            }

            return false;
        }

        public bool TryGetAvailableActions(
            PegaObjectInteractionRequest request,
            out IReadOnlyList<PegaObjectInteractionAction> actions,
            out string diagnostic)
        {
            actions = System.Array.Empty<PegaObjectInteractionAction>();
            if (!TryValidate(request, out diagnostic))
            {
                return false;
            }

            List<PegaObjectInteractionAction> available = new List<PegaObjectInteractionAction>();
            PegaObjectInteractionParticipantMask participant = ToMask(request.Participant);
            for (int index = 0; index < offers.Length; index++)
            {
                PegaObjectInteractionOffer offer = offers[index];
                if ((offer.Participants & participant) == participant &&
                    offer.Action.CanStart(request, out _))
                {
                    available.Add(offer.Action);
                }
            }

            actions = available.Count == 0
                ? System.Array.Empty<PegaObjectInteractionAction>()
                : available.AsReadOnly();
            diagnostic = string.Empty;
            return true;
        }

        public bool TryStart(
            PegaObjectInteractionAction action,
            PegaObjectInteractionRequest request,
            out long executionId,
            out string diagnostic)
        {
            executionId = 0;
            if (!TryValidate(request, out diagnostic) || action == null)
            {
                if (string.IsNullOrWhiteSpace(diagnostic))
                {
                    diagnostic = "A composed action is required.";
                }

                return false;
            }

            if (!IsOfferedTo(action, request.Participant))
            {
                diagnostic = "The action is not offered by this Object Entry to the requesting participant.";
                return false;
            }

            return action.TryStart(request, out executionId, out diagnostic);
        }

        private bool TryValidate(
            PegaObjectInteractionRequest request,
            out string diagnostic)
        {
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy || !request.IsValid ||
                request.TargetRoot != gameObject || offers == null)
            {
                diagnostic = "The aggregator requires an active Object Entry root, a valid request and explicit offers.";
                return false;
            }

            return request.TryValidateCurrentAuthority(out diagnostic) &&
                   TryValidateOfferComposition(out diagnostic);
        }

        private bool TryValidateOfferComposition(out string diagnostic)
        {
            diagnostic = string.Empty;
            if (offers == null)
            {
                diagnostic = "The aggregator requires explicit offers.";
                return false;
            }

            const PegaObjectInteractionParticipantMask supported =
                PegaObjectInteractionParticipantMask.Both;
            for (int index = 0; index < offers.Length; index++)
            {
                PegaObjectInteractionOffer offer = offers[index];
                if (offer.Action == null || offer.Action.gameObject != gameObject ||
                    offer.Participants == PegaObjectInteractionParticipantMask.None ||
                    (offer.Participants & ~supported) != 0)
                {
                    diagnostic = $"Object Interaction offer {index} must reference an action on this exact root and a supported participant.";
                    return false;
                }

                for (int previousIndex = 0; previousIndex < index; previousIndex++)
                {
                    if (offers[previousIndex].Action == offer.Action)
                    {
                        diagnostic = "Each action component can be offered only once by an aggregator.";
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool IsSupportedParticipant(PegaObjectInteractionParticipant participant) =>
            participant == PegaObjectInteractionParticipant.Player ||
            participant == PegaObjectInteractionParticipant.Npc;

        private static PegaObjectInteractionParticipantMask ToMask(
            PegaObjectInteractionParticipant participant) => participant switch
        {
            PegaObjectInteractionParticipant.Player => PegaObjectInteractionParticipantMask.Player,
            PegaObjectInteractionParticipant.Npc => PegaObjectInteractionParticipantMask.Npc,
            _ => PegaObjectInteractionParticipantMask.None
        };
    }
}
