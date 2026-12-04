using Immersive.Framework.ObjectEntry;
using PEGA.Interactions.Core;
using PEGA.Selection.Player;
using UnityEngine;

namespace PEGA.Interactions.Runtime.Player
{
    /// <summary>Scopes a Player request to one focused occurrence still in the current discovery snapshot.</summary>
    public sealed class PEGAPlayerObjectEntryInteractionOccurrenceAuthority :
        IPegaObjectInteractionOccurrenceAuthority
    {
        private readonly PegaPlayerObjectEntrySelectionSource _selectionSource;
        private readonly GameObject _capturedOccurrence;
        private readonly ObjectEntryId _capturedObjectEntryId;
        private bool _requiresCurrentFocus = true;

        internal PEGAPlayerObjectEntryInteractionOccurrenceAuthority(
            PegaPlayerObjectEntrySelectionSource selectionSource,
            GameObject occurrence,
            ObjectEntryId objectEntryId)
        {
            _selectionSource = selectionSource;
            _capturedOccurrence = occurrence;
            _capturedObjectEntryId = objectEntryId;
        }

        public bool TryValidateCurrentOccurrence(
            GameObject targetRoot,
            ObjectEntryId objectEntryId,
            out string diagnostic)
        {
            if (_selectionSource == null || targetRoot == null ||
                targetRoot != _capturedOccurrence || objectEntryId != _capturedObjectEntryId ||
                !_selectionSource.IsCurrentOrDiscoveredOccurrence(targetRoot, objectEntryId))
            {
                diagnostic = "The Player request no longer resolves to its exact focused and recognized Object Entry occurrence.";
                return false;
            }

            if (_requiresCurrentFocus &&
                (_selectionSource.CurrentSelection == null ||
                 _selectionSource.CurrentSelection.Occurrence != _capturedOccurrence ||
                 _selectionSource.CurrentSelection.ObjectEntryId != _capturedObjectEntryId))
            {
                diagnostic = "The Player focus changed before the interaction could start.";
                return false;
            }

            ObjectEntryDeclaration declaration = targetRoot.GetComponent<ObjectEntryDeclaration>();
            if (declaration == null || !declaration.TryGetObjectEntryId(out ObjectEntryId currentId) ||
                currentId != _capturedObjectEntryId)
            {
                diagnostic = "The focused Object Entry declaration changed after the interaction request was created.";
                return false;
            }

            diagnostic = string.Empty;
            return true;
        }

        internal void MarkExecutionStarted() => _requiresCurrentFocus = false;
    }
}
