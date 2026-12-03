using System;
using System.Collections.Generic;
using Immersive.Foundation.Events;
using Immersive.Framework.Actors;
using PEGA.Actors.Runtime;
using UnityEngine;

namespace PEGA.Attacks.Runtime
{
    public readonly struct PegaActorAttackIntent
    {
        private PegaActorAttackIntent(bool isRequested, ActorOccurrenceId? targetOccurrenceId)
        { IsRequested = isRequested; TargetOccurrenceId = targetOccurrenceId; }
        public bool IsRequested { get; }
        public ActorOccurrenceId? TargetOccurrenceId { get; }
        public static PegaActorAttackIntent None => default;
        public static PegaActorAttackIntent Request => new PegaActorAttackIntent(true, null);
        public static PegaActorAttackIntent RequestFor(ActorOccurrenceId id) => new PegaActorAttackIntent(true, id);
    }

    public interface IPegaActorAttackIntentSource
    { bool TryGetIntent(out PegaActorAttackIntent intent); }

    public enum PegaActorAttackResultKind
    { Unavailable = 0, Miss = 10, Hit = 20, Ignored = 30 }

    public readonly struct PegaActorAttackContact
    {
        internal PegaActorAttackContact(ActorOccurrence occurrence, Vector3 contactPoint, PegaActorCombatOutcome outcome)
        { Occurrence = occurrence; ContactPoint = contactPoint; Outcome = outcome; }
        public ActorOccurrence Occurrence { get; }
        public ActorId ActorId => Occurrence.ActorId;
        public ActorOccurrenceId OccurrenceId => Occurrence.Id;
        public GameObject ActorRoot => Occurrence.ActorRoot;
        public Vector3 ContactPoint { get; }
        public PegaActorCombatOutcome Outcome { get; }
        public bool WasApplied => Outcome == PegaActorCombatOutcome.KnockbackOnly || Outcome == PegaActorCombatOutcome.Incapacitated;
    }

    public readonly struct PegaActorAttackResolution
    {
        private readonly IReadOnlyList<PegaActorAttackContact> _contacts;
        internal PegaActorAttackResolution(long attemptId, PegaActorAttackResultKind result, Vector3 origin,
            Vector3 direction, IReadOnlyList<PegaActorAttackContact> contacts, string diagnostic, double resolvedAtTimeSeconds)
        {
            AttemptId = attemptId; Result = result; Origin = origin; Direction = direction;
            _contacts = contacts ?? Array.Empty<PegaActorAttackContact>();
            Diagnostic = diagnostic ?? string.Empty; ResolvedAtTimeSeconds = resolvedAtTimeSeconds;
        }
        public long AttemptId { get; }
        public PegaActorAttackResultKind Result { get; }
        public bool IsHit => Result == PegaActorAttackResultKind.Hit;
        public Vector3 Origin { get; }
        public Vector3 Direction { get; }
        public IReadOnlyList<PegaActorAttackContact> Contacts => _contacts ?? Array.Empty<PegaActorAttackContact>();
        public string Diagnostic { get; }
        public double ResolvedAtTimeSeconds { get; }
    }

    public sealed class PegaActorAttackAttemptedEvent : IEvent
    {
        internal PegaActorAttackAttemptedEvent(long attemptId, GameObject actorRoot, Vector3 origin, Vector3 direction, double attemptedAtTimeSeconds)
        { AttemptId = attemptId; ActorRoot = actorRoot; Origin = origin; Direction = direction; AttemptedAtTimeSeconds = attemptedAtTimeSeconds; }
        public long AttemptId { get; }
        public GameObject ActorRoot { get; }
        public Vector3 Origin { get; }
        public Vector3 Direction { get; }
        public double AttemptedAtTimeSeconds { get; }
    }

    public sealed class PegaActorAttackResolvedEvent : IEvent
    {
        internal PegaActorAttackResolvedEvent(PegaActorAttackResolution resolution) => Resolution = resolution;
        public PegaActorAttackResolution Resolution { get; }
    }
}
