using System;
using Immersive.Framework.ObjectEntry;

namespace PEGA.GameFlow.Mission
{
    /// <summary>Global objective facts belonging to one execution of a mission.</summary>
    public sealed class PegaMissionRelicKnowledge
    {
        public PegaMissionRelicKnowledge(ObjectEntryId relicId)
        {
            if (!relicId.IsValid)
            {
                throw new ArgumentException("Mission knowledge requires a valid relic ID.", nameof(relicId));
            }

            RelicId = relicId;
        }

        public ObjectEntryId RelicId { get; }
        public bool HasBeenDiscovered { get; private set; }

        public event Action RelicDiscovered;

        internal bool TryRecordDiscovery(ObjectEntryId observedItemId)
        {
            if (HasBeenDiscovered || !RelicId.Equals(observedItemId))
            {
                return false;
            }

            HasBeenDiscovered = true;
            RelicDiscovered?.Invoke();
            return true;
        }
    }
}
