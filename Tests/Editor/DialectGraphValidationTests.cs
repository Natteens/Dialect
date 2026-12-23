using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Dialect.Blackboards;
using Dialect.Core;
using Dialect.Editor;
using Dialect.Editor.Inspectors;
using Dialect.Editor.Nodes;
using NUnit.Framework;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Dialect.Tests.Editor
{
    public sealed class DialectGraphValidationTests
    {
        const string GraphPath = "Assets/__DialectValidationTest.dlg";
        const string OtherGraphPath = "Assets/__DialectValidationOtherTest.dlg";
        const string BoardPath = "Assets/__DialectValidationTestBoard.asset";

        DialectGraph graph;
        StartNode start;
        EndNode end;

        [SetUp]
        public void SetUp()
        {
            graph = GraphDatabase.CreateGraph<DialectGraph>(GraphPath);
            start = Add(new StartNode());
            end = Add(new EndNode());
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(GraphPath);
            AssetDatabase.DeleteAsset(OtherGraphPath);
            AssetDatabase.DeleteAsset(BoardPath);
        }

        [Test]
        public void LoopWithoutPauseAfterALineIsRejected()
        {
            var line = Add(new DialogueNode());
            var first = Add(new RandomBranchNode());
            var second = Add(new RandomBranchNode());
            line.GetInputPortByName(DialogueNode.TextPort).TrySetValue(DialectText.Inline("Line"));
            Flow(start, DialectNode.FlowOutput, line);
            Flow(line, DialectNode.FlowOutput, first);
            Flow(first, RandomBranchNode.OutputName(0), second);
            Flow(first, RandomBranchNode.OutputName(1), end);
            Flow(second, RandomBranchNode.OutputName(0), first);
            Flow(second, RandomBranchNode.OutputName(1), end);

            ImportRejectedWith(DialectGraph.AutomaticCycleMessage);
        }

        [TestCase(1f, true)]
        [TestCase(0f, false)]
        public void LoopThroughWaitIsValidOnlyWhenItPauses(float seconds, bool isValid)
        {
            var wait = Add(new WaitNode());
            var branch = Add(new RandomBranchNode());
            wait.GetInputPortByName(WaitNode.DurationPort).TrySetValue(seconds);
            Flow(start, DialectNode.FlowOutput, wait);
            Flow(wait, DialectNode.FlowOutput, branch);
            Flow(branch, RandomBranchNode.OutputName(0), wait);
            Flow(branch, RandomBranchNode.OutputName(1), end);

            if (isValid) Assert.That(Import().IsValid, Is.True);
            else ImportRejectedWith(DialectGraph.AutomaticCycleMessage);
        }

        [Test]
        public void TextSavedWithTheRemovedVariableModeIsRejected()
        {
            AddLine(JsonUtility.FromJson<DialectText>("{\"source\":2}"));

            ImportRejectedWith("removed Variable mode");
        }

        [Test]
        public void SpeakerWiredToAnUnlinkedBlackboardIsRejected()
        {
            var board = CreateBoard(out _);
            var name = board.AddVariable("Speaker", new DialectStringValue("Mara"));
            var line = AddLine(DialectText.Inline("Line"));
            var shared = Add(new SharedVariableNode());
            shared.GetInputPortByName(SharedVariableNode.ReferencePort).TrySetValue(new DialectVariableReference(board, name.Id));
            Assert.That(graph.Connect(shared.GetOutputPortByName(DialectValueNode.ValueOutput),
                line.GetInputPortByName(DialogueNode.SpeakerPort)), Is.True);

            ImportRejectedWith("Link the referenced blackboard");
        }

        [Test]
        public void VariableNamesMustBeUniqueAcrossTheGraphAndItsBlackboards()
        {
            var board = CreateBoard(out _);
            graph.LinkBlackboard(board);
            graph.CreateVariable("door is open", typeof(bool), true, VariableKind.Local);
            AddLine(DialectText.Inline("Line"));

            ImportRejectedWith("Variable name 'Door Is Open' is already used in this graph.");
        }

        [Test]
        public void LocalVariablesKeepTheirAuthoredDefault()
        {
            var expected = new Dictionary<string, object>
            {
                ["Text"] = "plain", ["Flag"] = true, ["Count"] = 7, ["Speed"] = 2.5f
            };
            foreach (var pair in expected) graph.CreateVariable(pair.Key, pair.Value.GetType(), pair.Value, VariableKind.Local);
            graph.CreateVariable("Authored", typeof(DialectText), DialectText.Inline("authored"), VariableKind.Local);
            expected["Authored"] = "authored";
            AddLine(DialectText.Inline("Line"));

            var runtime = Import();

            Assert.That(runtime.Diagnostics, Is.Empty);
            Assert.That(runtime.LocalVariables.ToDictionary(variable => variable.Name, variable => variable.DefaultValue.BoxedValue),
                Is.EquivalentTo(expected));
        }

        [Test]
        public void AnotherTextCanReplaceTheConnectedWire()
        {
            var line = AddLine(DialectText.Inline("Line"));
            var input = line.GetInputPortByName(DialogueNode.TextPort);
            var first = graph.CreateConstantNode(Vector2.zero, "First").GetOutputPort(0);
            var second = graph.CreateConstantNode(Vector2.zero, "Second").GetOutputPort(0);
            Assert.That(graph.Connect(first, input), Is.True);

            Assert.That(graph.IsConnectionAllowed(second, input), Is.True);
        }

        [Test]
        public void SharedBooleanCannotBeWiredIntoText()
        {
            var board = CreateBoard(out var flag);
            graph.LinkBlackboard(board);
            var line = AddLine(DialectText.Inline("Line"));
            var shared = Add(new SharedVariableNode());
            shared.GetInputPortByName(SharedVariableNode.ReferencePort).TrySetValue(new DialectVariableReference(board, flag.Id));

            Assert.That(graph.IsConnectionAllowed(shared.GetOutputPortByName(DialectValueNode.ValueOutput),
                line.GetInputPortByName(DialogueNode.TextPort)), Is.False);
        }

        [Test]
        public void ImportErrorsReachTheConsole()
        {
            Flow(start, DialectNode.FlowOutput, Add(new DialogueNode()));
            LogAssert.Expect(LogType.Error, "Dialogue: Line is empty.");
            LogAssert.Expect(LogType.Error, "Dialogue: Required output 'flowOut' is not connected.");
            GraphDatabase.SaveGraph(graph);
        }

        [Test]
        public void ValidatingASavedGraphReportsEachProblemOnce()
        {
            const string expected = "Shared Variable: Select a valid shared variable.";
            var board = CreateBoard(out var flag);
            graph.LinkBlackboard(board);
            var shared = Add(new SharedVariableNode());
            var branch = Add(new BranchNode());
            shared.GetInputPortByName(SharedVariableNode.ReferencePort).TrySetValue(new DialectVariableReference(board, flag.Id));
            Assert.That(graph.Connect(shared.GetOutputPortByName(DialectValueNode.ValueOutput),
                branch.GetInputPortByName(BranchNode.ConditionPort)), Is.True);
            Flow(start, DialectNode.FlowOutput, branch);
            Flow(branch, BranchNode.TruePort, end);
            Flow(branch, BranchNode.FalsePort, end);
            Assert.That(graph.ValidateAndSave(), Is.Empty);

            board.RemoveVariable(flag.Id);
            LogAssert.Expect(LogType.Error, expected);
            Assert.That(graph.ValidateAndSave(), Is.EqualTo(new[] { expected }));
        }

        [UnityTest]
        public IEnumerator EachOpenGraphListsOnlyItsOwnVariables()
        {
            LogAssert.ignoreFailingMessages = true;
            const int framesToBuild = 120;
            var board = CreateBoard(out _);
            graph.LinkBlackboard(board);
            Add(new SharedVariableNode());
            GraphDatabase.SaveGraph(graph);
            var other = GraphDatabase.CreateGraph<DialectGraph>(OtherGraphPath);
            other.AddNode(new SharedVariableNode());
            GraphDatabase.SaveGraph(other);
            var windows = new List<EditorWindow>();
            try
            {
                foreach (var path in new[] { GraphPath, OtherGraphPath })
                {
                    AssetDatabase.OpenAsset(AssetDatabase.LoadMainAssetAtPath(path));
                    var window = Resources.FindObjectsOfTypeAll<EditorWindow>()
                        .Single(item => item is IGraphWindow { Graph: DialectGraph open } && GraphDatabase.GetGraphAssetPath(open) == path);
                    windows.Add(window);
                    window.Focus();
                    PopupField<VariableChoice> picker = null;
                    for (var frame = 0; frame < framesToBuild && picker == null; frame++)
                    {
                        yield return null;
                        picker = window.rootVisualElement.Q(className: "dialect-variable-reference")?.Q<PopupField<VariableChoice>>();
                    }
                    Assert.That(picker, Is.Not.Null, path);
                    Assert.That(picker.choices.Any(choice => choice.Name == "Door Is Open"), Is.EqualTo(path == GraphPath), path);
                }
            }
            finally { foreach (var window in windows) window.Close(); }
        }

        [Test]
        public void DuplicatedVariableOwnsItsDefaultValue()
        {
            var board = CreateBoard(out _);
            var editor = (DialectBlackboardEditor)UnityEditor.Editor.CreateEditor(board);
            try { editor.Duplicate(0); }
            finally { Object.DestroyImmediate(editor); }

            Assert.That(board.Variables, Has.Count.EqualTo(2));
            Assert.That(board.Variables[1].Id, Is.Not.EqualTo(board.Variables[0].Id));
            Assert.That(board.Variables[1].DefaultValue, Is.TypeOf<DialectBoolValue>());
            Assert.That(board.Variables[1].DefaultValue, Is.Not.SameAs(board.Variables[0].DefaultValue));
        }

        DialogueNode AddLine(DialectText text)
        {
            var line = Add(new DialogueNode());
            line.GetInputPortByName(DialogueNode.TextPort).TrySetValue(text);
            Flow(start, DialectNode.FlowOutput, line);
            Flow(line, DialectNode.FlowOutput, end);
            return line;
        }

        T Add<T>(T node) where T : Node
        {
            graph.AddNode(node);
            return node;
        }

        void Flow(DialectNode from, string output, DialectNode to) => Assert.That(
            graph.Connect(from.GetOutputPortByName(output), to.GetInputPortByName(DialectNode.FlowInput)), Is.True);

        static DialectBlackboard CreateBoard(out DialectVariableDefinition flag)
        {
            var board = ScriptableObject.CreateInstance<DialectBlackboard>();
            flag = board.AddVariable("Door Is Open", new DialectBoolValue(true));
            AssetDatabase.CreateAsset(board, BoardPath);
            return board;
        }

        void ImportRejectedWith(string expected)
        {
            LogAssert.ignoreFailingMessages = true;
            var runtime = Import();
            Assert.That(runtime.IsValid, Is.False);
            Assert.That(runtime.Diagnostics, Has.Exactly(1).Contains(expected));
        }

        DialectRuntimeGraph Import()
        {
            GraphDatabase.SaveGraph(graph);
            AssetDatabase.ImportAsset(GraphPath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<DialectRuntimeGraph>(GraphPath);
        }
    }
}
