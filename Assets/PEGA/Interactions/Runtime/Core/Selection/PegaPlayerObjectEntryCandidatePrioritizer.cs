using System;
using System.Collections.Generic;

namespace PEGA.Interactions.Core.Selection
{
    /// <summary>Measured priority data for one already-eligible physical Object Entry.</summary>
    public readonly struct PegaPlayerObjectEntryPriorityInput
    {
        public PegaPlayerObjectEntryPriorityInput(
            string stableIdentity,
            float surfaceDistanceMeters,
            float horizontalFacingAlignment)
        {
            StableIdentity = stableIdentity ?? string.Empty;
            SurfaceDistanceMeters = surfaceDistanceMeters;
            HorizontalFacingAlignment = horizontalFacingAlignment;
        }

        public string StableIdentity { get; }
        public float SurfaceDistanceMeters { get; }
        public float HorizontalFacingAlignment { get; }
    }

    /// <summary>Implements nearest-first selection with a bounded close-tie band.</summary>
    public static class PegaPlayerObjectEntryCandidatePrioritizer
    {
        private const float AlignmentComparisonEpsilon = 0.00001f;

        public static bool TrySelectIndex(
            IReadOnlyList<PegaPlayerObjectEntryPriorityInput> candidates,
            float tieToleranceMeters,
            string retainedStableIdentity,
            out int selectedIndex,
            out string diagnostic)
        {
            selectedIndex = -1;
            if (candidates == null || !IsFinite(tieToleranceMeters) || tieToleranceMeters < 0f)
            {
                diagnostic = "Candidate priorities and a finite non-negative tie tolerance are required.";
                return false;
            }

            float nearestDistance = float.PositiveInfinity;
            for (int index = 0; index < candidates.Count; index++)
            {
                PegaPlayerObjectEntryPriorityInput candidate = candidates[index];
                if (string.IsNullOrWhiteSpace(candidate.StableIdentity) ||
                    !IsFinite(candidate.SurfaceDistanceMeters) || candidate.SurfaceDistanceMeters < 0f ||
                    !IsFinite(candidate.HorizontalFacingAlignment) ||
                    candidate.HorizontalFacingAlignment < -1.0001f ||
                    candidate.HorizontalFacingAlignment > 1.0001f)
                {
                    diagnostic = $"Candidate priority at index {index} contains invalid identity, distance or facing data.";
                    return false;
                }

                nearestDistance = Math.Min(nearestDistance, candidate.SurfaceDistanceMeters);
            }

            if (candidates.Count == 0)
            {
                diagnostic = string.Empty;
                return true;
            }

            float tieBandMaximum = nearestDistance + tieToleranceMeters;
            if (!string.IsNullOrEmpty(retainedStableIdentity))
            {
                for (int index = 0; index < candidates.Count; index++)
                {
                    PegaPlayerObjectEntryPriorityInput candidate = candidates[index];
                    if (candidate.SurfaceDistanceMeters <= tieBandMaximum &&
                        string.Equals(candidate.StableIdentity, retainedStableIdentity, StringComparison.Ordinal))
                    {
                        selectedIndex = index;
                        diagnostic = string.Empty;
                        return true;
                    }
                }
            }

            int bestIndex = -1;
            for (int index = 0; index < candidates.Count; index++)
            {
                PegaPlayerObjectEntryPriorityInput candidate = candidates[index];
                if (candidate.SurfaceDistanceMeters > tieBandMaximum)
                {
                    continue;
                }

                if (bestIndex < 0)
                {
                    bestIndex = index;
                    continue;
                }

                PegaPlayerObjectEntryPriorityInput best = candidates[bestIndex];
                float alignmentDifference = candidate.HorizontalFacingAlignment - best.HorizontalFacingAlignment;
                if (alignmentDifference > AlignmentComparisonEpsilon ||
                    (Math.Abs(alignmentDifference) <= AlignmentComparisonEpsilon &&
                     string.Compare(candidate.StableIdentity, best.StableIdentity, StringComparison.Ordinal) < 0))
                {
                    bestIndex = index;
                }
            }

            selectedIndex = bestIndex;
            diagnostic = string.Empty;
            return true;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
