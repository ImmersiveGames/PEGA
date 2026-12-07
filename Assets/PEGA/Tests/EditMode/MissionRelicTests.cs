using System;
using Immersive.Framework.ObjectEntry;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PEGA.Tests.Mission
{
    public sealed class MissionRelicTests
    {
        private const string DefinitionType = "PEGA.GameFlow.Mission.PegaMissionDefinition, Assembly-CSharp";
        private const string KnowledgeType = "PEGA.GameFlow.Mission.PegaMissionRelicKnowledge, Assembly-CSharp";

        [TestCase("")]
        [TestCase("pega.test.relic.a")]
        [TestCase("pega.test.relic.b")]
        public void DefinitionClassifiesOnlyTheAuthoredIdentity(string configuredId)
        {
            var definition = ScriptableObject.CreateInstance(Type.GetType(DefinitionType, true));
            try
            {
                var serialized = new SerializedObject(definition);
                SerializedProperty reference = serialized.FindProperty("relicId");
                Assert.That(reference, Is.Not.Null);
                reference.FindPropertyRelative("objectEntryIdText").stringValue = configuredId;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var method = definition.GetType().GetMethod("IsRelic");
                Assert.That(method.Invoke(definition, new object[] { ObjectEntryId.From("pega.test.relic.a") }),
                    Is.EqualTo(configuredId == "pega.test.relic.a"));
                Assert.That(method.Invoke(definition, new object[] { ObjectEntryId.From("pega.test.relic.b") }),
                    Is.EqualTo(configuredId == "pega.test.relic.b"));
                Assert.That(method.Invoke(definition, new object[] { default(ObjectEntryId) }), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(definition);
            }
        }

        [Test]
        public void FirstRelicDiscoveryIsIdempotentAndScopedToOneMissionExecution()
        {
            ObjectEntryId relic = ObjectEntryId.From("pega.test.relic");
            ObjectEntryId secondary = ObjectEntryId.From("pega.test.secondary");
            Type type = Type.GetType(KnowledgeType, true);
            object firstRun = Activator.CreateInstance(type, relic);
            object secondRun = Activator.CreateInstance(type, relic);
            var record = type.GetMethod("TryRecordDiscovery", System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance);
            var discovered = type.GetProperty("HasBeenDiscovered");
            int notifications = 0;
            type.GetEvent("RelicDiscovered").AddEventHandler(firstRun, (Action)(() => notifications++));

            Assert.That(record.Invoke(firstRun, new object[] { secondary }), Is.False);
            Assert.That(discovered.GetValue(firstRun), Is.False);
            Assert.That(record.Invoke(firstRun, new object[] { relic }), Is.True);
            Assert.That(discovered.GetValue(firstRun), Is.True);
            Assert.That(record.Invoke(firstRun, new object[] { relic }), Is.False);
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(discovered.GetValue(secondRun), Is.False);
        }
    }
}
