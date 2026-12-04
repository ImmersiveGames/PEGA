using PEGA.Presentation.ObjectEntry;
using PEGA.Selection.Player;
using PEGA.Player.Perception;
using UnityEngine;

namespace PEGA.Presentation.Player
{
    /// <summary>Applies visual focus to exactly the one current Player selection.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PegaPlayerObjectEntrySelectionSource))]
    [AddComponentMenu("PEGA/Presentation/Player/Selection Feedback")]
    public sealed class PEGAPlayerSelectionFeedbackPresenter : MonoBehaviour
    {
        private PegaPlayerObjectEntrySelectionSource _selectionSource;

        private void Awake() => _selectionSource = GetComponent<PegaPlayerObjectEntrySelectionSource>();

        private void OnEnable()
        {
            _selectionSource = _selectionSource != null
                ? _selectionSource
                : GetComponent<PegaPlayerObjectEntrySelectionSource>();
            if (_selectionSource == null)
            {
                return;
            }

            _selectionSource.SelectionChanged -= OnSelectionChanged;
            _selectionSource.SelectionChanged += OnSelectionChanged;
            Apply(_selectionSource.CurrentSelection, true);
        }

        private void OnDisable()
        {
            if (_selectionSource == null)
            {
                return;
            }

            _selectionSource.SelectionChanged -= OnSelectionChanged;
            Apply(_selectionSource.CurrentSelection, false);
        }

        private void OnSelectionChanged(
            PegaPlayerObjectEntryCandidate previous,
            PegaPlayerObjectEntryCandidate current)
        {
            if (previous != null && previous.Occurrence != null)
            {
                Apply(previous, false);
            }

            if (current != null && current.Occurrence != null)
            {
                Apply(current, true);
            }
        }

        private static void Apply(PegaPlayerObjectEntryCandidate candidate, bool focused)
        {
            PEGASelectionOutlineFeedback feedback = candidate?.Occurrence != null
                ? candidate.Occurrence.GetComponent<PEGASelectionOutlineFeedback>()
                : null;
            feedback?.SetFocused(focused);
        }
    }
}
