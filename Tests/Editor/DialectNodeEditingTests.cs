using System;
using System.Collections;
using System.Linq;
using Dialect.Blackboards;
using Dialect.Core;
using Dialect.Editor;
using Dialect.Editor.Nodes;
using Dialect.Editor.Views;
using NUnit.Framework;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Dialect.Tests.Editor
{
    public sealed class DialectNodeEditingTests
    {
        const string GraphPath = "Assets/__DialectNodeEditingTest.dlg";
        const int FramesToRefresh = 120;
        static readonly string[] Options = { "Knock", "Wait", "Leave" };

        DialectGraph graph;
        SharedTableData shared;
        StringTable table;

        [SetUp]
        public void SetUp()
        {
            graph = GraphDatabase.CreateGraph<DialectGraph>(GraphPath);
            shared = ScriptableObject.CreateInstance<SharedTableData>();
            var serialized = new SerializedObject(shared);
            serialized.FindProperty("m_TableCollectionNameGuidString").stringValue = Guid.NewGuid().ToString("N");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            table = ScriptableObject.CreateInstance<StringTable>();
            table.SharedData = shared;
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(GraphPath);
            Object.DestroyImmediate(table);
            Object.DestroyImmediate(shared);
        }

        [Test]
        public void RemovingAMiddleChoiceKeepsTheOtherWiresAndTexts()
        {
            var choice = CreateChoiceWithTargets();
            choice.ChangeChoices("Remove", choice.Choices.WithRemoved(1));

            Assert.That(TextsInOrder(choice), Is.EqualTo(new[] { "Knock", "Leave" }));
            Assert.That(TargetsInOrder(choice), Is.EqualTo(new[] { "Knock", "Leave" }));
        }

        [Test]
        public void MovingAChoiceCarriesItsWireAndSurvivesReload()
        {
            var choice = CreateChoiceWithTargets();
            choice.ChangeChoices("Move", choice.Choices.WithMoved(2, 0));

            Assert.That(TextsInOrder(choice), Is.EqualTo(new[] { "Leave", "Knock", "Wait" }));
            Assert.That(TargetsInOrder(choice), Is.EqualTo(new[] { "Leave", "Knock", "Wait" }));
            Assert.That(choice.GetOutputPorts().Select(port => port.DisplayName), Is.EqualTo(new[] { "Choice 1", "Choice 2", "Choice 3" }));

            GraphDatabase.SaveGraph(graph);
            AssetDatabase.ImportAsset(GraphPath, ImportAssetOptions.ForceSynchronousImport);
            var runtime = AssetDatabase.LoadAssetAtPath<DialectRuntimeGraph>(GraphPath);
            Assert.That(runtime.IsValid, Is.True, string.Join("\n", runtime.Diagnostics));
            var reloaded = GraphDatabase.LoadGraph<DialectGraph>(GraphPath).GetNodes().OfType<ChoiceNode>().Single();
            Assert.That(TargetsInOrder(reloaded), Is.EqualTo(new[] { "Leave", "Knock", "Wait" }));
        }

        [Test]
        public void AChoiceAddedAfterARemovalStartsEmpty()
        {
            var choice = CreateChoiceWithTargets();
            choice.ChangeChoices("Remove", choice.Choices.WithRemoved(0));
            choice.ChangeChoices("Add", choice.Choices.WithAdded());

            Assert.That(TextsInOrder(choice), Is.EqualTo(new[] { "Wait", "Leave", string.Empty }));
            Assert.That(TargetsInOrder(choice), Is.EqualTo(new[] { "Wait", "Leave", null }));
        }

        [UnityTest]
        public IEnumerator TheOpenNodeFollowsAChoiceRemovalAndItsUndo()
        {
            CreateChoiceWithTargets();
            GraphDatabase.SaveGraph(graph);
            AssetDatabase.OpenAsset(AssetDatabase.LoadMainAssetAtPath(GraphPath));
            var guid = AssetDatabase.AssetPathToGUID(GraphPath);
            var window = Resources.FindObjectsOfTypeAll<EditorWindow>()
                .Single(open => open is IGraphWindow { Graph: DialectGraph shown } && shown.AssetGuid.ToString() == guid);
            try
            {
                yield return WaitForRows(window, Options.Length);
                var choice = OpenChoice(guid);
                Undo.IncrementCurrentGroup();
                choice.ChangeChoices("Remove", choice.Choices.WithRemoved(1));
                yield return WaitForRows(window, Options.Length - 1);
                Assert.That(ChoiceRows(window), Is.EqualTo(Options.Length - 1));

                Undo.PerformUndo();
                yield return WaitForRows(window, Options.Length);
                Assert.That(ChoiceRows(window), Is.EqualTo(Options.Length));
                Assert.That(TextsInOrder(OpenChoice(guid)), Is.EqualTo(Options));
                Assert.That(TargetsInOrder(OpenChoice(guid)), Is.EqualTo(Options));
            }
            finally { window.Close(); }
        }

        [Test]
        public void LocalizeMovesInlineTextsToTheTableAndReusesTheSpeaker()
        {
            const string Speaker = "<color=#ff8800>Mara</color>";
            const string Line = "Where am I?";
            var first = AddLine(Speaker, Line);
            var second = AddLine(Speaker, Line);
            Localize(first);
            Localize(second);

            var firstSpeaker = Text(first, DialogueNode.SpeakerPort);
            Assert.That(firstSpeaker.Source, Is.EqualTo(DialectTextSource.Localized));
            Assert.That(firstSpeaker.LocalizedValue.TableReference.TableCollectionNameGuid, Is.EqualTo(shared.TableCollectionNameGuid));
            Assert.That(EntryId(second, DialogueNode.SpeakerPort), Is.EqualTo(EntryId(first, DialogueNode.SpeakerPort)));
            Assert.That(EntryId(second, DialogueNode.TextPort), Is.Not.EqualTo(EntryId(first, DialogueNode.TextPort)));
            Assert.That(table.GetEntry(EntryId(first, DialogueNode.SpeakerPort)).LocalizedValue, Is.EqualTo(Speaker));
            Assert.That(table.GetEntry(EntryId(first, DialogueNode.TextPort)).LocalizedValue, Is.EqualTo(Line));
            Assert.That(shared.GetEntry("speaker.mara"), Is.Not.Null);
        }

        [Test]
        public void LocalizeIsUndoneInOneStep()
        {
            var line = AddLine("Mara", "Where am I?");
            Localize(line);
            Assert.That(shared.Entries, Has.Count.EqualTo(2));
            Undo.PerformUndo();

            var restored = graph.GetNodes().OfType<DialogueNode>().Single();
            Assert.That(Text(restored, DialogueNode.SpeakerPort).InlineValue, Is.EqualTo("Mara"));
            Assert.That(Text(restored, DialogueNode.TextPort).Source, Is.EqualTo(DialectTextSource.Inline));
            Assert.That(shared.Entries, Is.Empty);
            Assert.That(table.Values, Is.Empty);
        }

        [TestCase("<size=120%><color=#ff8800>Mara</color></size>", "Mara")]
        [TestCase("Stay<br>here", "Stay\nhere")]
        [TestCase("1 < 2 and 3 > 2", "1 < 2 and 3 > 2")]
        [TestCase(null, "")]
        public void PreviewShowsTextWithoutRichTextTags(string authored, string expected) =>
            Assert.That(DialectTextPreview.StripTags(authored), Is.EqualTo(expected));

        static IEnumerator WaitForRows(EditorWindow window, int count)
        {
            for (var frame = 0; frame < FramesToRefresh && ChoiceRows(window) != count; frame++) yield return null;
        }

        static int ChoiceRows(EditorWindow window) => window.rootVisualElement.Query(className: "dialect-preview__number").ToList().Count;

        static ChoiceNode OpenChoice(string guid)
        {
            DialectGraph.TryFindOpen(guid, out var open);
            return open.GetNodes().OfType<ChoiceNode>().Single();
        }

        ChoiceNode CreateChoiceWithTargets()
        {
            var start = new StartNode();
            var choice = new ChoiceNode();
            var end = new EndNode();
            graph.AddNode(start);
            graph.AddNode(choice);
            graph.AddNode(end);
            graph.Connect(start.GetOutputPortByName(DialectNode.FlowOutput), choice.GetInputPortByName(DialectNode.FlowInput));
            choice.GetNodeOptionByName(ChoiceNode.CountOption).TrySetValue(new DialectPortCount(Options.Length));
            for (var port = 0; port < Options.Length; port++)
            {
                choice.GetInputPortByName(ChoiceNode.TextName(port)).TrySetValue(DialectText.Inline(Options[port]));
                var target = AddLine("Mara", Options[port]);
                graph.Connect(choice.GetOutputPortByName(ChoiceNode.TargetName(port)), target.GetInputPortByName(DialectNode.FlowInput));
                graph.Connect(target.GetOutputPortByName(DialectNode.FlowOutput), end.GetInputPortByName(DialectNode.FlowInput));
            }
            return choice;
        }

        DialogueNode AddLine(string speaker, string line)
        {
            var node = new DialogueNode();
            graph.AddNode(node);
            node.GetInputPortByName(DialogueNode.SpeakerPort).TrySetValue(DialectText.Inline(speaker));
            node.GetInputPortByName(DialogueNode.TextPort).TrySetValue(DialectText.Inline(line));
            return node;
        }

        void Localize(DialogueNode node) => DialectTextLocalizer.Localize(node,
            new[] { node.GetInputPortByName(DialogueNode.SpeakerPort), node.GetInputPortByName(DialogueNode.TextPort) }, shared, table);

        static string[] TextsInOrder(ChoiceNode choice) =>
            choice.Choices.Ports.Select(port => Text(choice, ChoiceNode.TextName(port)).InlineValue ?? string.Empty).ToArray();

        static string[] TargetsInOrder(ChoiceNode choice) => choice.Choices.Ports
            .Select(port => choice.GetOutputPortByName(ChoiceNode.TargetName(port)).FirstConnectedPort?.GetNode() as DialogueNode)
            .Select(target => target == null ? null : Text(target, DialogueNode.TextPort).InlineValue).ToArray();

        static long EntryId(Node node, string port) => Text(node, port).LocalizedValue.TableEntryReference.KeyId;

        static DialectText Text(Node node, string port)
        {
            node.GetInputPortByName(port).TryGetValue(out DialectText text);
            return text;
        }
    }
}
