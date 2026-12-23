using System;
using System.Collections.Generic;
using System.Linq;
using Dialect.Blackboards;
using Dialect.Values;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Dialect.Editor.Inspectors
{
    [CustomEditor(typeof(DialectBlackboard))]
    public sealed class DialectBlackboardEditor : UnityEditor.Editor
    {
        readonly List<int> shown = new();
        ToolbarSearchField search;
        ListView list;
        VisualElement problems;
        int knownCount;

        SerializedProperty Variables => serializedObject.FindProperty("variables");

        public override VisualElement CreateInspectorGUI()
        {
            var root = DrawerUI.Root("dialect-blackboard");
            search = new ToolbarSearchField { tooltip = "Filter variables by name or type." };
            search.AddToClassList("dialect-blackboard__search");
            search.RegisterValueChangedCallback(_ => ShowVariables());
            root.Add(search);

            list = new ListView
            {
                itemsSource = shown,
                makeItem = () => new VisualElement(),
                bindItem = BindRow,
                unbindItem = (row, _) => row.Clear(),
                makeNoneElement = () => DrawerUI.EmptyLabel(Variables.arraySize == 0 ? "No variables yet." : "No variable matches this search."),
                virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight,
                selectionType = SelectionType.None,
                reorderMode = ListViewReorderMode.Animated,
                showBorder = true
            };
            list.itemIndexChanged += Move;
            root.Add(list);

            var add = new Button { text = "Add Variable" };
            add.clicked += () => ShowAddMenu(add.worldBound);
            root.Add(add);

            problems = new VisualElement();
            root.Add(problems);
            root.TrackSerializedObjectValue(serializedObject, _ => OnChanged());
            ShowVariables();
            ShowProblems();
            return root;
        }

        void BindRow(VisualElement row, int position)
        {
            var index = shown[position];
            row.Clear();
            row.AddToClassList("dialect-blackboard__row");
            var variable = new PropertyField(Variables.GetArrayElementAtIndex(index));
            variable.BindProperty(Variables.GetArrayElementAtIndex(index));
            row.Add(variable);
            var actions = new VisualElement();
            actions.AddToClassList("dialect-blackboard__row-actions");
            actions.Add(new Button(() => { Duplicate(index); ShowVariables(); }) { text = "Duplicate" });
            actions.Add(new Button(() => Remove(index)) { text = "Remove" });
            row.Add(actions);
        }

        void OnChanged()
        {
            if (Variables.arraySize != knownCount) ShowVariables();
            ShowProblems();
        }

        void ShowVariables()
        {
            knownCount = Variables.arraySize;
            shown.Clear();
            shown.AddRange(Enumerable.Range(0, knownCount).Where(Matches));
            list.reorderable = string.IsNullOrWhiteSpace(search.value);
            list.Rebuild();
        }

        void ShowProblems()
        {
            var messages = new List<string>();
            ((DialectBlackboard)target).GetDiagnostics(messages);
            problems.Clear();
            foreach (var message in messages) problems.Add(new HelpBox(message, HelpBoxMessageType.Warning));
        }

        void ShowAddMenu(Rect anchor)
        {
            var menu = new GenericMenu();
            foreach (DialectValueType type in Enum.GetValues(typeof(DialectValueType)))
                menu.AddItem(new GUIContent(ObjectNames.NicifyVariableName(type.ToString())), false, () => Add(type));
            menu.DropDown(anchor);
        }

        internal void Add(DialectValueType type)
        {
            var variables = Variables;
            var element = variables.GetArrayElementAtIndex(variables.arraySize++);
            element.FindPropertyRelative("id").stringValue = Guid.NewGuid().ToString("N");
            element.FindPropertyRelative("name").stringValue = type.ToString();
            element.FindPropertyRelative("defaultValue").managedReferenceValue = DialectValueUtility.Create(type);
            serializedObject.ApplyModifiedProperties();
            search.value = string.Empty;
            ShowVariables();
        }

        internal void Duplicate(int index)
        {
            var variables = Variables;
            variables.InsertArrayElementAtIndex(index);
            var copy = variables.GetArrayElementAtIndex(index + 1);
            copy.FindPropertyRelative("id").stringValue = Guid.NewGuid().ToString("N");
            copy.FindPropertyRelative("name").stringValue += " Copy";
            var value = copy.FindPropertyRelative("defaultValue");
            value.managedReferenceValue = (value.managedReferenceValue as DialectValue)?.Clone();
            serializedObject.ApplyModifiedProperties();
        }

        internal void Remove(int index)
        {
            Variables.DeleteArrayElementAtIndex(index);
            serializedObject.ApplyModifiedProperties();
            ShowVariables();
        }

        internal void Move(int from, int to)
        {
            Variables.MoveArrayElement(from, to);
            serializedObject.ApplyModifiedProperties();
            ShowVariables();
        }

        bool Matches(int index)
        {
            if (string.IsNullOrWhiteSpace(search.value)) return true;
            var variable = ((DialectBlackboard)target).Variables[index];
            return variable != null && (Contains(variable.Name) || Contains(variable.Type.ToString()));
        }

        bool Contains(string text) => text != null && text.Contains(search.value.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
