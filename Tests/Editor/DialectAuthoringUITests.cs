using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Dialect.Blackboards;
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
    public sealed class DialectAuthoringUITests
    {
        sealed class AuthoringHolder : ScriptableObject
        {
            public DialectText text = DialectText.Inline("Where am I?");
            public DialectPortCount count = new(2);
            public DialectVariableReference reference;
        }

        const int FramesToRefresh = 120;
        const string GraphPath = "Assets/__DialectAuthoringUITest.dlg";
        const string BoardPath = "Assets/__DialectAuthoringUITestBoard.asset";

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(GraphPath);
            AssetDatabase.DeleteAsset(BoardPath);
        }

        [Test]
        public void DialectTextDrawerBuildsVisualTreeAndPreservesInlineValueWhenSwitchingMode()
        {
            var holder = ScriptableObject.CreateInstance<AuthoringHolder>();
            try
            {
                var serialized = new SerializedObject(holder);
                var property = serialized.FindProperty("text");
                var root = new DialectTextDrawer().CreatePropertyGUI(property);
                Assert.That(root, Is.Not.Null);
                Assert.That(root.Q<PopupField<string>>(), Is.Not.Null);
                Assert.That(root.Query<TextField>().ToList(), Has.Some.Matches<TextField>(field => field.multiline));
                property.FindPropertyRelative("source").enumValueIndex = 1;
                serialized.ApplyModifiedProperties();
                serialized.Update();
                Assert.That(property.FindPropertyRelative("source").enumValueIndex, Is.EqualTo(1));
                Assert.That(property.FindPropertyRelative("inlineText").stringValue, Is.EqualTo("Where am I?"));
            }
            finally { Object.DestroyImmediate(holder); }
        }

        [Test]
        public void PortCountDrawerBuildsAddRemoveControls()
        {
            var holder = ScriptableObject.CreateInstance<AuthoringHolder>();
            try
            {
                var serialized = new SerializedObject(holder);
                var root = new DialectPortCountDrawer().CreatePropertyGUI(serialized.FindProperty("count"));
                var buttons = root.Query<Button>().ToList();
                Assert.That(buttons, Has.Count.EqualTo(2));
                Assert.That(buttons, Has.Some.Matches<Button>(button => button.text == "+ Add"));
                Assert.That(buttons, Has.Some.Matches<Button>(button => button.text.Contains("Remove Last")));
            }
            finally { Object.DestroyImmediate(holder); }
        }

        [Test]
        public void BlackboardVariableDrawerUsesExplicitAuthoringLabels()
        {
            var board = ScriptableObject.CreateInstance<DialectBlackboard>();
            board.AddVariable("Player Name", new DialectStringValue("Player"));
            try
            {
                var serialized = new SerializedObject(board);
                var property = serialized.FindProperty("variables").GetArrayElementAtIndex(0);
                var root = new DialectVariableDefinitionDrawer().CreatePropertyGUI(property);
                var propertyLabels = root.Query<UnityEditor.UIElements.PropertyField>().ToList();
                Assert.That(propertyLabels, Has.Some.Matches<UnityEditor.UIElements.PropertyField>(field => field.label == "Name"));
                Assert.That(propertyLabels, Has.Some.Matches<UnityEditor.UIElements.PropertyField>(field => field.label == "Default Value"));
                Assert.That(root.Query<EnumField>().ToList(), Has.Some.Matches<EnumField>(field => field.label == "Type"));
            }
            finally { Object.DestroyImmediate(board); }
        }

        [UnityTest]
        public IEnumerator ChangingAVariableTypeCanBeUndone()
        {
            var board = ScriptableObject.CreateInstance<DialectBlackboard>();
            var definition = board.AddVariable("Player Name", new DialectStringValue("Player"));
            AssetDatabase.CreateAsset(board, BoardPath);
            var window = ScriptableObject.CreateInstance<EditorWindow>();
            window.Show();
            try
            {
                var property = new SerializedObject(board).FindProperty("variables").GetArrayElementAtIndex(0);
                window.rootVisualElement.Add(new DialectVariableDefinitionDrawer().CreatePropertyGUI(property));
                var type = window.rootVisualElement.Q<EnumField>();
                yield return null;

                type.value = DialectValueType.Boolean;
                Assert.That(definition.Type, Is.EqualTo(DialectValueType.Boolean));
                Undo.PerformUndo();
                for (var frame = 0; frame < FramesToRefresh && !type.value.Equals(DialectValueType.String); frame++) yield return null;

                Assert.That(board.Variables[0].DefaultValue.BoxedValue, Is.EqualTo("Player"));
                Assert.That(type.value, Is.EqualTo(DialectValueType.String));
            }
            finally { window.Close(); }
        }

        [UnityTest]
        public IEnumerator BlackboardsWindowEditsTheOpenGraphAndFollowsUndo()
        {
            var board = ScriptableObject.CreateInstance<DialectBlackboard>();
            AssetDatabase.CreateAsset(board, BoardPath);
            DialectGraph.CreateInitialized(GraphPath);
            AssetDatabase.OpenAsset(AssetDatabase.LoadMainAssetAtPath(GraphPath));
            var guid = AssetDatabase.AssetPathToGUID(GraphPath);
            Assert.That(DialectGraph.TryFindOpen(guid, out var graph), Is.True);
            DialectGraphBlackboardsWindow.Open(graph);
            var window = EditorWindow.GetWindow<DialectGraphBlackboardsWindow>();
            try
            {
                yield return null;
                var list = window.rootVisualElement.Q<ListView>();

                window.Link(board);
                Assert.That(LinkedBlackboards(guid), Is.EqualTo(new[] { board }));
                Assert.That(list.itemsSource, Has.Count.EqualTo(1));

                Undo.PerformUndo();
                for (var frame = 0; frame < FramesToRefresh && list.itemsSource.Count > 0; frame++) yield return null;
                Assert.That(LinkedBlackboards(guid), Is.Empty);
                Assert.That(list.itemsSource, Is.Empty);

                window.Link(board);
                window.Remove(board);
                Assert.That(LinkedBlackboards(guid), Is.Empty);
            }
            finally
            {
                window.Close();
                foreach (var open in Resources.FindObjectsOfTypeAll<EditorWindow>())
                    if (open is IGraphWindow { Graph: DialectGraph shown } && shown.AssetGuid.ToString() == guid) open.Close();
            }
        }

        static IReadOnlyList<DialectBlackboard> LinkedBlackboards(string guid) =>
            DialectGraph.TryFindOpen(guid, out var graph) ? graph.Blackboards : null;

        [Test]
        public void SharedVariablePickerUsesLinkedBoardAndPersistsStableReference()
        {
            var board = ScriptableObject.CreateInstance<DialectBlackboard>();
            var definition = board.AddVariable("Player Name", new DialectStringValue("Player"));
            AssetDatabase.CreateAsset(board, BoardPath);
            var graph = GraphDatabase.CreateGraph<DialectGraph>(GraphPath);
            graph.LinkBlackboard(board);
            GraphDatabase.SaveGraph(graph);
            var holder = ScriptableObject.CreateInstance<AuthoringHolder>();
            try
            {
                var serialized = new SerializedObject(holder);
                var property = serialized.FindProperty("reference");
                var root = new DialectVariableReferenceDrawer(graph).CreatePropertyGUI(property);
                var picker = root.Q<PopupField<VariableChoice>>();
                Assert.That(picker, Is.Not.Null);
                Assert.That(picker.choices.Select(choice => choice.Name), Is.EqualTo(new[] { "None", "Player Name" }),
                    "A single linked blackboard does not need its name in every choice.");

                DialectVariableReferenceDrawer.ApplySelection(property, board, definition.Id);
                serialized.Update();
                Assert.That(property.FindPropertyRelative("blackboard").objectReferenceValue, Is.SameAs(board));
                Assert.That(property.FindPropertyRelative("variableId").stringValue, Is.EqualTo(definition.Id));
            }
            finally { Object.DestroyImmediate(holder); }
        }
    }
}
