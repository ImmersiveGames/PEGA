using Immersive.Framework.Actors;
using Immersive.Framework.ObjectEntry;
using UnityEngine;

namespace PEGA.Interactions.Core
{
    public enum PegaObjectInteractionParticipant
    {
        Player = 1,
        Npc = 2
    }

    [System.Flags]
    public enum PegaObjectInteractionParticipantMask
    {
        None = 0,
        Player = 1,
        Npc = 2,
        Both = Player | Npc
    }

    public enum PegaObjectInteractionExecutionStatus
    {
        Succeeded = 1,
        Failed = 2,
        Cancelled = 3
    }

    /// <summary>Validates a caller's current authority for one exact Object Entry occurrence.</summary>
    public interface IPegaObjectInteractionOccurrenceAuthority
    {
        bool TryValidateCurrentOccurrence(
            GameObject targetRoot,
            ObjectEntryId objectEntryId,
            out string diagnostic);
    }

    /// <summary>An immutable request carrying exact Actor and Object Entry identities.</summary>
    public readonly struct PegaObjectInteractionRequest
    {
        public PegaObjectInteractionParticipant Participant { get; }
        public GameObject ActorRoot { get; }
        public ActorId ActorId { get; }
        public GameObject TargetRoot { get; }
        public ObjectEntryId ObjectEntryId { get; }
        public IPegaObjectInteractionOccurrenceAuthority OccurrenceAuthority { get; }
        public bool IsValid { get; }

        private PegaObjectInteractionRequest(
            PegaObjectInteractionParticipant participant,
            GameObject actorRoot,
            ActorId actorId,
            GameObject targetRoot,
            ObjectEntryId objectEntryId,
            IPegaObjectInteractionOccurrenceAuthority occurrenceAuthority)
        {
            Participant = participant;
            ActorRoot = actorRoot;
            ActorId = actorId;
            TargetRoot = targetRoot;
            ObjectEntryId = objectEntryId;
            OccurrenceAuthority = occurrenceAuthority;
            IsValid = true;
        }

        public bool TryValidateCurrentAuthority(out string diagnostic)
        {
            if (!IsValid || ActorRoot == null || TargetRoot == null ||
                !IsOccurrenceAuthorityAlive(OccurrenceAuthority))
            {
                diagnostic = "Interaction request or occurrence authority is no longer valid.";
                return false;
            }

            ActorDeclaration actorDeclaration = ActorRoot.GetComponent<ActorDeclaration>();
            ObjectEntryDeclaration targetDeclaration = TargetRoot.GetComponent<ObjectEntryDeclaration>();
            if (actorDeclaration == null || targetDeclaration == null ||
                !targetDeclaration.TryGetObjectEntryId(out ObjectEntryId currentObjectEntryId) ||
                currentObjectEntryId != ObjectEntryId)
            {
                diagnostic = "The request no longer resolves its exact Actor and Object Entry declarations.";
                return false;
            }

            try
            {
                if (actorDeclaration.ActorId != ActorId)
                {
                    diagnostic = "The Actor identity changed while the interaction was active.";
                    return false;
                }
            }
            catch (System.ArgumentException exception)
            {
                diagnostic = exception.Message;
                return false;
            }

            return OccurrenceAuthority.TryValidateCurrentOccurrence(
                TargetRoot,
                ObjectEntryId,
                out diagnostic);
        }

        public static bool TryCreate(
            PegaObjectInteractionParticipant participant,
            GameObject actorRoot,
            GameObject targetRoot,
            IPegaObjectInteractionOccurrenceAuthority occurrenceAuthority,
            out PegaObjectInteractionRequest request,
            out string diagnostic)
        {
            request = default;
            if ((participant != PegaObjectInteractionParticipant.Player &&
                 participant != PegaObjectInteractionParticipant.Npc) ||
                actorRoot == null || targetRoot == null || occurrenceAuthority == null)
            {
                diagnostic = "Interaction requires an explicit participant, Actor root, Object Entry root and occurrence authority.";
                return false;
            }

            ActorDeclaration actorDeclaration = actorRoot.GetComponent<ActorDeclaration>();
            ObjectEntryDeclaration objectEntryDeclaration = targetRoot.GetComponent<ObjectEntryDeclaration>();
            if (actorDeclaration == null || objectEntryDeclaration == null ||
                !objectEntryDeclaration.TryGetObjectEntryId(out ObjectEntryId objectEntryId))
            {
                diagnostic = "Interaction requires exact Framework Actor and Object Entry declarations on the supplied roots.";
                return false;
            }

            ActorId actorId;
            try
            {
                actorId = actorDeclaration.ActorId;
            }
            catch (System.ArgumentException exception)
            {
                diagnostic = exception.Message;
                return false;
            }

            request = new PegaObjectInteractionRequest(
                participant,
                actorRoot,
                actorId,
                targetRoot,
                objectEntryId,
                occurrenceAuthority);
            if (!request.TryValidateCurrentAuthority(out diagnostic))
            {
                request = default;
                return false;
            }

            diagnostic = string.Empty;
            return true;
        }

        private static bool IsOccurrenceAuthorityAlive(
            IPegaObjectInteractionOccurrenceAuthority occurrenceAuthority) =>
            occurrenceAuthority != null &&
            (!(occurrenceAuthority is Object unityAuthority) || unityAuthority != null);
    }

    [System.Serializable]
    public struct PegaObjectInteractionOffer
    {
        [SerializeField]
        private PegaObjectInteractionAction action;

        [SerializeField]
        private PegaObjectInteractionParticipantMask participants;

        public PegaObjectInteractionAction Action => action;
        public PegaObjectInteractionParticipantMask Participants => participants;
    }
}
