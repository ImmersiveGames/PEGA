using System;
using System.Collections;
using System.Reflection;
using Immersive.Framework.Actors;
using Immersive.Framework.ObjectEntry;
using NUnit.Framework;
using PEGA.Interactions.Core;
using UnityEngine;
using UnityEngine.TestTools;

namespace PEGA.Tests.Interactions.PlayMode
{
    public sealed class PickUpExecutionTests
    {
        private GameObject _actorRoot;
        private GameObject _itemRoot;

        [UnityTest]
        public IEnumerator MovingItemOutOfRangeAfterStartFailsWithoutInventoryOrItemEffects()
        {
            PegaObjectEntryPickUpRuntimeFixture fixture = CreateFixture();
            PegaObjectInteractionExecutionStatus completedStatus = default;
            fixture.Action.ExecutionCompleted += (_, status, _) => completedStatus = status;

            Assert.That(
                fixture.Aggregator.TryStart(
                    fixture.Action,
                    fixture.Request,
                    out long executionId,
                    out string diagnostic),
                Is.True,
                diagnostic);
            Assert.That(executionId, Is.GreaterThan(0));
            Assert.That(fixture.Action.IsExecuting, Is.True);
            Assert.That((bool)fixture.ItemType.GetProperty("IsReserved").GetValue(fixture.Item), Is.True);

            _itemRoot.transform.position = new Vector3(0f, 0f, 4f);
            yield return null;
            yield return null;

            Assert.That(completedStatus, Is.EqualTo(PegaObjectInteractionExecutionStatus.Failed));
            Assert.That(fixture.Action.IsExecuting, Is.False);
            Assert.That((int)fixture.InventoryType.GetProperty("Count").GetValue(fixture.Inventory), Is.EqualTo(0));
            Assert.That((bool)fixture.ItemType.GetProperty("IsAvailableOnGround").GetValue(fixture.Item), Is.True);
            Assert.That((bool)fixture.ItemType.GetProperty("IsReserved").GetValue(fixture.Item), Is.False);
            Assert.That(_itemRoot.GetComponent<Collider>().enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator IncapacitatedActorAfterStartFailsWithoutInventoryOrItemEffects()
        {
            PegaObjectEntryPickUpRuntimeFixture fixture = CreateFixture();
            PegaObjectInteractionExecutionStatus completedStatus = default;
            fixture.Action.ExecutionCompleted += (_, status, _) => completedStatus = status;

            Assert.That((bool)fixture.CombatStateType.GetProperty("CanInteract").GetValue(fixture.CombatState), Is.True);
            Assert.That(
                fixture.Aggregator.TryStart(
                    fixture.Action,
                    fixture.Request,
                    out long executionId,
                    out string diagnostic),
                Is.True,
                diagnostic);
            Assert.That(executionId, Is.GreaterThan(0));

            object model = fixture.CombatStateType.GetProperty("Model").GetValue(fixture.CombatState);
            PropertyInfo currentPhase = model.GetType().GetProperty("CurrentPhase");
            currentPhase.GetSetMethod(true).Invoke(
                model,
                new[] { Enum.Parse(currentPhase.PropertyType, "Knockdown") });
            Assert.That((bool)fixture.CombatStateType.GetProperty("CanInteract").GetValue(fixture.CombatState), Is.False);

            yield return null;

            Assert.That(completedStatus, Is.EqualTo(PegaObjectInteractionExecutionStatus.Failed));
            Assert.That(fixture.Action.IsExecuting, Is.False);
            Assert.That((int)fixture.InventoryType.GetProperty("Count").GetValue(fixture.Inventory), Is.EqualTo(0));
            Assert.That((bool)fixture.ItemType.GetProperty("IsAvailableOnGround").GetValue(fixture.Item), Is.True);
            Assert.That((bool)fixture.ItemType.GetProperty("IsReserved").GetValue(fixture.Item), Is.False);
            Assert.That(_itemRoot.GetComponent<Collider>().enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator DisabledPhysicalItemAfterStartFailsAndReleasesBothReservations()
        {
            PegaObjectEntryPickUpRuntimeFixture fixture = CreateFixture();
            PegaObjectInteractionExecutionStatus completedStatus = default;
            fixture.Action.ExecutionCompleted += (_, status, _) => completedStatus = status;

            Assert.That(
                fixture.Aggregator.TryStart(
                    fixture.Action,
                    fixture.Request,
                    out long executionId,
                    out string diagnostic),
                Is.True,
                diagnostic);
            Assert.That(executionId, Is.GreaterThan(0));

            ((Behaviour)fixture.Item).enabled = false;
            yield return null;

            Assert.That(completedStatus, Is.EqualTo(PegaObjectInteractionExecutionStatus.Failed));
            Assert.That(fixture.Action.IsExecuting, Is.False);
            Assert.That((int)fixture.InventoryType.GetProperty("Count").GetValue(fixture.Inventory), Is.EqualTo(0));
            Assert.That((bool)fixture.InventoryType.GetProperty("HasFreeCapacity").GetValue(fixture.Inventory), Is.True);
            Assert.That((bool)fixture.ItemType.GetProperty("IsReserved").GetValue(fixture.Item), Is.False);
            Assert.That(_itemRoot.GetComponent<Collider>().enabled, Is.True);

            ((Behaviour)fixture.Item).enabled = true;
            Assert.That((bool)fixture.ItemType.GetProperty("IsAvailableOnGround").GetValue(fixture.Item), Is.True);
        }

        [UnityTest]
        public IEnumerator ValidPickUpCommitsOnceAfterOneSecondAndKeepsThePhysicalObject()
        {
            PegaObjectEntryPickUpRuntimeFixture fixture = CreateFixture();
            PegaObjectInteractionExecutionStatus completedStatus = default;
            fixture.Action.ExecutionCompleted += (_, status, _) => completedStatus = status;

            Assert.That(
                fixture.Aggregator.TryStart(
                    fixture.Action,
                    fixture.Request,
                    out long executionId,
                    out string diagnostic),
                Is.True,
                diagnostic);
            Assert.That(executionId, Is.GreaterThan(0));

            yield return new WaitForSeconds(1.1f);
            yield return null;

            Assert.That(completedStatus, Is.EqualTo(PegaObjectInteractionExecutionStatus.Succeeded));
            Assert.That((int)fixture.InventoryType.GetProperty("Count").GetValue(fixture.Inventory), Is.EqualTo(1));
            Assert.That(
                (bool)fixture.InventoryType.GetMethod("Contains").Invoke(
                    fixture.Inventory,
                    new object[] { fixture.ObjectEntryId }),
                Is.True);
            Assert.That((bool)fixture.ItemType.GetProperty("IsAvailableOnGround").GetValue(fixture.Item), Is.False);
            Assert.That((bool)fixture.ItemType.GetProperty("IsReserved").GetValue(fixture.Item), Is.False);
            Assert.That(_itemRoot.GetComponent<Collider>().enabled, Is.False);
            Assert.That(_itemRoot == null, Is.False, "Pick Up must keep the physical Object Entry; it must not destroy the item.");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_actorRoot != null)
            {
                UnityEngine.Object.Destroy(_actorRoot);
            }

            if (_itemRoot != null)
            {
                UnityEngine.Object.Destroy(_itemRoot);
            }

            yield return null;
        }

        private PegaObjectEntryPickUpRuntimeFixture CreateFixture()
        {
            const string actorIdentity = "test.actor.pickup";
            const string itemIdentity = "test.objectentry.pickup";
            _actorRoot = new GameObject("interaction-test-actor");
            ActorDeclaration actorDeclaration = _actorRoot.AddComponent<ActorDeclaration>();
            SetPrivateField(typeof(ActorDeclaration), actorDeclaration, "actorId", actorIdentity);

            _itemRoot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _itemRoot.name = "interaction-test-item";
            _itemRoot.transform.position = new Vector3(0f, 0f, 0.8f);
            ObjectEntryDeclaration objectEntryDeclaration = _itemRoot.AddComponent<ObjectEntryDeclaration>();
            SetPrivateField(typeof(ObjectEntryDeclaration), objectEntryDeclaration, "objectEntryId", itemIdentity);

            Assembly gameAssembly = Assembly.Load("Assembly-CSharp");
            Type participationStateType = gameAssembly.GetType("PEGA.Actors.Runtime.PegaActorParticipationState", true);
            Type combatStateType = gameAssembly.GetType("PEGA.Actors.Runtime.PegaActorCombatState", true);
            Type inventoryType = gameAssembly.GetType("PEGA.Interactions.Runtime.PegaActorPhysicalInventory", true);
            Type itemType = gameAssembly.GetType("PEGA.Interactions.Runtime.ObjectEntry.PegaObjectEntryPhysicalItem", true);
            Type actionType = gameAssembly.GetType("PEGA.Interactions.Runtime.ObjectEntry.PegaObjectEntryPickUpAction", true);
            _actorRoot.AddComponent(participationStateType);
            Component combatState = _actorRoot.AddComponent(combatStateType);
            Component inventory = _actorRoot.AddComponent(inventoryType);
            Component item = _itemRoot.AddComponent(itemType);
            PegaObjectInteractionAction action = _itemRoot.AddComponent(actionType) as PegaObjectInteractionAction;
            PegaObjectEntryInteractionAggregator aggregator =
                _itemRoot.AddComponent<PegaObjectEntryInteractionAggregator>();
            SetSinglePlayerOffer(aggregator, action);

            ObjectEntryId objectEntryId = ObjectEntryId.From(itemIdentity);
            TestOccurrenceAuthority authority = new TestOccurrenceAuthority(_itemRoot, objectEntryId);
            bool requestCreated = PegaObjectInteractionRequest.TryCreate(
                PegaObjectInteractionParticipant.Player,
                _actorRoot,
                _itemRoot,
                authority,
                out PegaObjectInteractionRequest request,
                out string diagnostic);
            Assert.That(requestCreated, Is.True, diagnostic);

            return new PegaObjectEntryPickUpRuntimeFixture(
                inventoryType,
                inventory,
                combatStateType,
                combatState,
                itemType,
                item,
                action,
                aggregator,
                request,
                objectEntryId);
        }

        private static void SetSinglePlayerOffer(
            PegaObjectEntryInteractionAggregator aggregator,
            PegaObjectInteractionAction action)
        {
            object offerBox = new PegaObjectInteractionOffer();
            typeof(PegaObjectInteractionOffer)
                .GetField("action", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(offerBox, action);
            typeof(PegaObjectInteractionOffer)
                .GetField("participants", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(offerBox, PegaObjectInteractionParticipantMask.Player);
            PegaObjectInteractionOffer offer = (PegaObjectInteractionOffer)offerBox;
            typeof(PegaObjectEntryInteractionAggregator)
                .GetField("offers", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(aggregator, new[] { offer });
        }

        private static void SetPrivateField(Type declaringType, object instance, string fieldName, object value)
        {
            declaringType.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(instance, value);
        }

        private sealed class TestOccurrenceAuthority : IPegaObjectInteractionOccurrenceAuthority
        {
            private readonly GameObject _authorizedRoot;
            private readonly ObjectEntryId _authorizedId;

            public TestOccurrenceAuthority(GameObject authorizedRoot, ObjectEntryId authorizedId)
            {
                _authorizedRoot = authorizedRoot;
                _authorizedId = authorizedId;
            }

            public bool TryValidateCurrentOccurrence(
                GameObject targetRoot,
                ObjectEntryId objectEntryId,
                out string diagnostic)
            {
                bool authorized = targetRoot == _authorizedRoot && objectEntryId == _authorizedId;
                diagnostic = authorized ? string.Empty : "The test authority rejects this exact occurrence.";
                return authorized;
            }
        }

        private readonly struct PegaObjectEntryPickUpRuntimeFixture
        {
            public PegaObjectEntryPickUpRuntimeFixture(
                Type inventoryType,
                Component inventory,
                Type combatStateType,
                Component combatState,
                Type itemType,
                Component item,
                PegaObjectInteractionAction action,
                PegaObjectEntryInteractionAggregator aggregator,
                PegaObjectInteractionRequest request,
                ObjectEntryId objectEntryId)
            {
                InventoryType = inventoryType;
                Inventory = inventory;
                CombatStateType = combatStateType;
                CombatState = combatState;
                ItemType = itemType;
                Item = item;
                Action = action;
                Aggregator = aggregator;
                Request = request;
                ObjectEntryId = objectEntryId;
            }

            public Type InventoryType { get; }
            public Component Inventory { get; }
            public Type CombatStateType { get; }
            public Component CombatState { get; }
            public Type ItemType { get; }
            public Component Item { get; }
            public PegaObjectInteractionAction Action { get; }
            public PegaObjectEntryInteractionAggregator Aggregator { get; }
            public PegaObjectInteractionRequest Request { get; }
            public ObjectEntryId ObjectEntryId { get; }
        }
    }
}
