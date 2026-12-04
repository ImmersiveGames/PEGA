using System;
using System.Reflection;
using NUnit.Framework;
using PEGA.Interactions.Core;
using UnityEngine;

namespace PEGA.Tests.Interactions
{
    public sealed class InteractionContractTests
    {
        [Test]
        public void RequestFactoryRejectsMissingActorAndOccurrenceAuthority()
        {
            GameObject targetRoot = new GameObject("target");
            TestOccurrenceAuthority authority = new TestOccurrenceAuthority();
            try
            {
                bool missingActorAccepted = PegaObjectInteractionRequest.TryCreate(
                    PegaObjectInteractionParticipant.Player,
                    null,
                    targetRoot,
                    authority,
                    out PegaObjectInteractionRequest missingActorRequest,
                    out string missingActorDiagnostic);
                Assert.That(missingActorAccepted, Is.False);
                Assert.That(missingActorRequest.IsValid, Is.False);
                Assert.That(missingActorDiagnostic, Is.Not.Empty);

                GameObject actorRoot = new GameObject("actor");
                try
                {
                    bool missingAuthorityAccepted = PegaObjectInteractionRequest.TryCreate(
                        PegaObjectInteractionParticipant.Player,
                        actorRoot,
                        targetRoot,
                        null,
                        out PegaObjectInteractionRequest missingAuthorityRequest,
                        out string missingAuthorityDiagnostic);
                    Assert.That(missingAuthorityAccepted, Is.False);
                    Assert.That(missingAuthorityRequest.IsValid, Is.False);
                    Assert.That(missingAuthorityDiagnostic, Is.Not.Empty);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(actorRoot);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(targetRoot);
            }
        }

        [Test]
        public void AggregatorRejectsAnOfferComposedOnAForeignObjectEntryRoot()
        {
            GameObject targetRoot = new GameObject("target");
            GameObject foreignRoot = new GameObject("foreign");
            try
            {
                PegaObjectEntryInteractionAggregator aggregator =
                    targetRoot.AddComponent<PegaObjectEntryInteractionAggregator>();
                TestInteractionAction localAction = targetRoot.AddComponent<TestInteractionAction>();
                TestInteractionAction foreignAction = foreignRoot.AddComponent<TestInteractionAction>();

                object foreignOfferBox = new PegaObjectInteractionOffer();
                typeof(PegaObjectInteractionOffer)
                    .GetField("action", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(foreignOfferBox, foreignAction);
                typeof(PegaObjectInteractionOffer)
                    .GetField("participants", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(foreignOfferBox, PegaObjectInteractionParticipantMask.Player);
                PegaObjectInteractionOffer foreignOffer = (PegaObjectInteractionOffer)foreignOfferBox;
                typeof(PegaObjectEntryInteractionAggregator)
                    .GetField("offers", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(aggregator, new[] { foreignOffer });

                Assert.That(
                    aggregator.IsOfferedTo(localAction, PegaObjectInteractionParticipant.Player),
                    Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(targetRoot);
                UnityEngine.Object.DestroyImmediate(foreignRoot);
            }
        }

        private sealed class TestOccurrenceAuthority : IPegaObjectInteractionOccurrenceAuthority
        {
            public bool TryValidateCurrentOccurrence(
                GameObject targetRoot,
                Immersive.Framework.ObjectEntry.ObjectEntryId objectEntryId,
                out string diagnostic)
            {
                diagnostic = string.Empty;
                return true;
            }
        }

        public sealed class TestInteractionAction : PegaObjectInteractionAction
        {
            public override string DisplayName => "Test";

            protected override bool CanExecute(
                PegaObjectInteractionRequest request,
                out string diagnostic)
            {
                diagnostic = string.Empty;
                return true;
            }

            protected override bool BeginExecution(
                PegaObjectInteractionRequest request,
                long executionId,
                out string diagnostic)
            {
                diagnostic = string.Empty;
                return true;
            }

            protected override void TickExecution(PegaObjectInteractionRequest request, long executionId) { }

            protected override void OnExecutionCompleted(
                PegaObjectInteractionRequest request,
                long executionId,
                PegaObjectInteractionExecutionStatus status,
                string diagnostic) { }
        }
    }
}
