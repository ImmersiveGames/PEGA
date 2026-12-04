using System.Collections.Generic;
using NUnit.Framework;
using PEGA.Interactions.Core.Selection;

namespace PEGA.Tests.Interactions
{
    public sealed class PlayerObjectEntryPriorityTests
    {
        [Test]
        public void NearestCandidateWinsOutsideCloseTieBand()
        {
            var candidates = new List<PegaPlayerObjectEntryPriorityInput>
            {
                new PegaPlayerObjectEntryPriorityInput("far-facing", 1.06f, 1f),
                new PegaPlayerObjectEntryPriorityInput("near", 1f, -1f)
            };

            Assert.That(Select(candidates, null), Is.EqualTo(1));
        }

        [Test]
        public void HorizontalFacingBreaksCandidateTieInsideTolerance()
        {
            var candidates = new List<PegaPlayerObjectEntryPriorityInput>
            {
                new PegaPlayerObjectEntryPriorityInput("off-axis", 1f, 0.2f),
                new PegaPlayerObjectEntryPriorityInput("ahead", 1.04f, 0.9f)
            };

            Assert.That(Select(candidates, null), Is.EqualTo(1));
        }

        [Test]
        public void RetainedFocusIsStableInsideCloseTieBand()
        {
            var candidates = new List<PegaPlayerObjectEntryPriorityInput>
            {
                new PegaPlayerObjectEntryPriorityInput("next", 1f, 1f),
                new PegaPlayerObjectEntryPriorityInput("current", 1.04f, -1f)
            };

            Assert.That(Select(candidates, "current"), Is.EqualTo(1));
        }

        [Test]
        public void StableIdentityBreaksExactDistanceAndFacingTieIndependentOfInputOrder()
        {
            var candidates = new List<PegaPlayerObjectEntryPriorityInput>
            {
                new PegaPlayerObjectEntryPriorityInput("entry-z", 1f, 0.5f),
                new PegaPlayerObjectEntryPriorityInput("entry-a", 1f, 0.5f)
            };

            Assert.That(Select(candidates, null), Is.EqualTo(1));
        }

        private static int Select(
            IReadOnlyList<PegaPlayerObjectEntryPriorityInput> candidates,
            string retainedIdentity)
        {
            bool selected = PegaPlayerObjectEntryCandidatePrioritizer.TrySelectIndex(
                candidates,
                0.05f,
                retainedIdentity,
                out int selectedIndex,
                out string diagnostic);
            Assert.That(selected, Is.True, diagnostic);
            return selectedIndex;
        }
    }
}
