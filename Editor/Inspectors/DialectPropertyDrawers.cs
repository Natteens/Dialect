using System;
using System.Linq;
using System.Collections.Generic;
using Dialect.Blackboards;
using Dialect.Editor.Nodes;
using Dialect.Values;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace Dialect.Editor.Inspectors
{
    [CustomPropertyDrawer(typeof(DialectVariableDefinition))]
    public sealed class DialectVariableDefinitionDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = DrawerUI.Root("dialect-variable-definition");
            var serialized = property.serializedObject;
            var valuePath = property.FindPropertyRelative("defaultValue").propertyPath;
            var typeField = new EnumField("Type", DialectValueType.String);
            var valueHost = new VisualElement();
            DialectValueType? shownType = null;
            root.Add(new PropertyField(property.FindPropertyRelative("name"), "Name")
            {
                tooltip = "Name used to find this variable while authoring. Renaming does not break references."
            });
            typeField.AddToClassList(EnumField.alignedFieldUssClassName);
            root.Add(typeField);
            root.Add(valueHost);
            typeField.RegisterValueChangedCallback(evt =>
            {
                serialized.FindProperty(valuePath).managedReferenceValue = DialectValueUtility.Create((DialectValueType)evt.newValue);
                serialized.ApplyModifiedProperties();
                ShowValue();
            });
            root.TrackSerializedObjectValue(serialized, _ => ShowValue());
            ShowValue();
            return root;

            void ShowValue()
            {
                var value = serialized.FindProperty(valuePath);
                if (value == null) return;
                var type = (value.managedReferenceValue as DialectValue)?.Type ?? DialectValueType.String;
                if (shownType == type) return;
                shownType = type;
                typeField.SetValueWithoutNotify(type);
                valueHost.Clear();
                var content = value.FindPropertyRelative("value");
                if (content == null) return;
                var field = new PropertyField(content, "Default Value") { tooltip = "Initial value copied into a dialogue session." };
                field.BindProperty(content);
                valueHost.Add(field);
            }
        }
    }

    [CustomPropertyDrawer(typeof(DialectVariableReference))]
    public sealed class DialectVariableReferenceDrawer : PropertyDrawer
    {
        readonly DialectGraph graphOverride;

        public DialectVariableReferenceDrawer() { }
        public DialectVariableReferenceDrawer(DialectGraph graph) => graphOverride = graph;

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = DrawerUI.Root("dialect-variable-reference");
            if (graphOverride != null) Build(root, property, graphOverride);
            else DrawerUI.BuildForGraph(root, graph => Build(root, property, graph));
            return root;
        }

        static void Build(VisualElement root, SerializedProperty property, DialectGraph graph)
        {
            var board = property.FindPropertyRelative("blackboard").objectReferenceValue as DialectBlackboard;
            var current = VariableChoice.Shared(board, property.FindPropertyRelative("variableId").stringValue);
            VariablePicker.Build(root, graph, false, current, choice => ApplySelection(property, choice.Board, choice.Id));
        }

        public static void ApplySelection(SerializedProperty property, DialectBlackboard board, string variableId)
        {
            property.FindPropertyRelative("blackboard").objectReferenceValue = board;
            property.FindPropertyRelative("variableId").stringValue = variableId ?? string.Empty;
            property.serializedObject.ApplyModifiedProperties();
        }
    }

    [CustomPropertyDrawer(typeof(DialectVariableTarget))]
    public sealed class DialectVariableTargetDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = DrawerUI.Root("dialect-variable-target");
            DrawerUI.BuildForGraph(root, graph => VariablePicker.Build(root, graph, true, Read(property), choice => Apply(property, choice)));
            return root;
        }

        static VariableChoice Read(SerializedProperty property) =>
            (DialectVariableScope)property.FindPropertyRelative("scope").enumValueIndex == DialectVariableScope.Local
                ? VariableChoice.Local(property.FindPropertyRelative("localVariableId").stringValue)
                : VariableChoice.Shared(property.FindPropertyRelative("blackboard").objectReferenceValue as DialectBlackboard,
                    property.FindPropertyRelative("sharedVariableId").stringValue);

        static void Apply(SerializedProperty property, VariableChoice choice)
        {
            var isLocal = choice.Board == null;
            property.FindPropertyRelative("scope").enumValueIndex = (int)(isLocal ? DialectVariableScope.Local : DialectVariableScope.Shared);
            if (!isLocal) property.FindPropertyRelative("blackboard").objectReferenceValue = choice.Board;
            property.FindPropertyRelative(isLocal ? "localVariableId" : "sharedVariableId").stringValue = choice.Id;
            property.serializedObject.ApplyModifiedProperties();
        }
    }

    [CustomPropertyDrawer(typeof(DialectText))]
    public sealed class DialectTextDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = DrawerUI.Root("dialect-text");
            var source = property.FindPropertyRelative("source");
            var mode = new DropdownField(source.enumDisplayNames.ToList(), source.enumValueIndex)
            {
                tooltip = "Inline writes the text here. Localized selects a String Table entry. Connect a wire to use a variable."
            };
            mode.AddToClassList("dialect-text__mode");
            var inlineField = new TextField { multiline = true, tooltip = "Text written directly in this node." };
            inlineField.BindProperty(property.FindPropertyRelative("inlineText"));
            inlineField.AddToClassList("dialect-text__inline");
            var localizedField = new PropertyField(property.FindPropertyRelative("localizedText"), string.Empty);
            localizedField.AddToClassList("dialect-text__localized");
            root.Add(mode);
            root.Add(inlineField);
            root.Add(localizedField);
            mode.RegisterValueChangedCallback(_ =>
            {
                source.enumValueIndex = mode.index;
                property.serializedObject.ApplyModifiedProperties();
                Refresh();
            });
            root.TrackPropertyValue(source, _ => Refresh());
            Refresh();
            return root;

            void Refresh()
            {
                var index = source.enumValueIndex;
                if (index >= 0) mode.SetValueWithoutNotify(mode.choices[index]);
                inlineField.EnableInClassList(DrawerUI.HiddenClass, index != (int)DialectTextSource.Inline);
                localizedField.EnableInClassList(DrawerUI.HiddenClass, index != (int)DialectTextSource.Localized);
            }
        }
    }

    [CustomPropertyDrawer(typeof(DialectPortCount))]
    public sealed class DialectPortCountDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var row = DrawerUI.Root("dialect-count");
            var count = property.FindPropertyRelative("count");
            var number = new Label { tooltip = "Current item count." };
            number.AddToClassList("dialect-count__number");
            var remove = new Button { text = "− Remove Last", tooltip = "Removes only the last item so existing connections keep their meaning." };
            var add = new Button { text = "+ Add", tooltip = "Adds a new item after existing items." };
            remove.clicked += () => Change(-1);
            add.clicked += () => Change(1);
            row.Add(number);
            row.Add(remove);
            row.Add(add);
            Refresh();
            return row;

            void Change(int delta)
            {
                count.intValue = new DialectPortCount(count.intValue + delta).Count;
                property.serializedObject.ApplyModifiedProperties();
                Refresh();
            }

            void Refresh()
            {
                var current = new DialectPortCount(count.intValue).Count;
                number.text = current.ToString();
                remove.SetEnabled(current > DialectPortCount.Min);
                add.SetEnabled(current < DialectPortCount.Max);
            }
        }
    }

    [CustomPropertyDrawer(typeof(DialectCompareSettings))]
    public sealed class DialectCompareSettingsDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = DrawerUI.Root("dialect-compare-settings");
            var type = property.FindPropertyRelative("type");
            var comparisonOperator = property.FindPropertyRelative("comparisonOperator");
            var operatorField = new DropdownField();
            root.Add(operatorField);
            operatorField.RegisterValueChangedCallback(_ =>
            {
                if (operatorField.index < 0) return;
                comparisonOperator.enumValueIndex = (int)SupportedOperators()[operatorField.index];
                property.serializedObject.ApplyModifiedProperties();
            });
            root.TrackPropertyValue(type, _ => Refresh());
            root.TrackPropertyValue(comparisonOperator, _ => Refresh());
            Refresh();
            return root;

            void Refresh()
            {
                var current = CompareValueResolver.Normalize((DialectCompareType)type.enumValueIndex,
                    (DialectComparisonOperator)comparisonOperator.enumValueIndex);
                operatorField.choices = SupportedOperators().Select(DisplayName).ToList();
                operatorField.SetValueWithoutNotify(DisplayName(current));
            }

            List<DialectComparisonOperator> SupportedOperators() =>
                Enum.GetValues(typeof(DialectComparisonOperator)).Cast<DialectComparisonOperator>()
                    .Where(value => CompareValueResolver.IsSupported((DialectCompareType)type.enumValueIndex, value)).ToList();
        }

        static string DisplayName(DialectComparisonOperator value) => value switch
        {
            DialectComparisonOperator.NotEqual => "Not Equal",
            DialectComparisonOperator.LessOrEqual => "Less Or Equal",
            DialectComparisonOperator.GreaterOrEqual => "Greater Or Equal",
            _ => ObjectNames.NicifyVariableName(value.ToString())
        };
    }

    [CustomPropertyDrawer(typeof(DialectModifySettings))]
    public sealed class DialectModifySettingsDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = DrawerUI.Root("dialect-modify-settings");
            var target = property.FindPropertyRelative("target");
            var operation = property.FindPropertyRelative("numericOperation");
            var targetField = new PropertyField(target, "Variable");
            var operationField = new PropertyField(operation, "Operation")
            {
                tooltip = "Arithmetic applied to the current session value."
            };
            root.Add(targetField);
            root.Add(operationField);
            void Refresh()
            {
                var graph = DrawerUI.FindGraph(root.panel);
                var value = target.boxedValue is DialectVariableTarget selected ? selected : default;
                operationField.style.display = graph != null && value.TryResolve(graph, out _, out _, out var type) &&
                    type is DialectValueType.Integer or DialectValueType.Float ? DisplayStyle.Flex : DisplayStyle.None;
            }
            root.TrackPropertyValue(target.FindPropertyRelative("scope"), _ => Refresh());
            root.TrackPropertyValue(target.FindPropertyRelative("localVariableId"), _ => Refresh());
            root.TrackPropertyValue(target.FindPropertyRelative("blackboard"), _ => Refresh());
            root.TrackPropertyValue(target.FindPropertyRelative("sharedVariableId"), _ => Refresh());
            root.RegisterCallback<AttachToPanelEvent>(_ => Refresh());
            return root;
        }
    }

    readonly struct VariableChoice
    {
        VariableChoice(string name, DialectBlackboard board, string id)
        {
            Name = name;
            Board = board;
            Id = id ?? string.Empty;
        }

        public string Name { get; }
        public DialectBlackboard Board { get; }
        public string Id { get; }

        public static VariableChoice Local(string id, string name = "Missing / Local variable") => new(name, null, id);
        public static VariableChoice Shared(DialectBlackboard board, string id, string name = null) =>
            new(name ?? $"Missing / {(board != null ? board.name : "Blackboard")}", board, id);
        public bool IsSameVariable(VariableChoice other) => Board == other.Board && Id == other.Id;
    }

    static class VariablePicker
    {
        public static void Build(VisualElement root, DialectGraph graph, bool includeLocal, VariableChoice current,
            Action<VariableChoice> select)
        {
            if (graph == null)
            {
                root.Add(new HelpBox("Open this node in its dialogue graph to choose a variable.", HelpBoxMessageType.Info));
                return;
            }

            var choices = ListChoices(graph, includeLocal);
            if (choices.Count == 1)
                root.Add(new HelpBox("Link a blackboard with Blackboards in the graph toolbar, then choose a variable here.", HelpBoxMessageType.Info));
            var index = choices.FindIndex(current.IsSameVariable);
            if (index < 0)
            {
                index = choices.Count;
                choices.Add(current);
            }
            var popup = new PopupField<VariableChoice>("Variable", choices, index, choice => choice.Name, choice => choice.Name)
            {
                tooltip = "Variables from this graph and its linked blackboards. Renaming a variable keeps this selection."
            };
            popup.RegisterValueChangedCallback(evt => select(evt.newValue));
            root.Add(popup);
        }

        static List<VariableChoice> ListChoices(DialectGraph graph, bool includeLocal)
        {
            var choices = new List<VariableChoice> { VariableChoice.Local(string.Empty, "None") };
            if (includeLocal)
                foreach (var variable in graph.GetVariables())
                    choices.Add(VariableChoice.Local(variable.ID.ToString(), $"Local / {variable.Name}"));
            var showBoard = includeLocal || graph.Blackboards.Count > 1;
            foreach (var board in graph.Blackboards.Where(board => board != null))
                foreach (var variable in board.Variables.Where(variable => variable != null))
                    choices.Add(VariableChoice.Shared(board, variable.Id, showBoard ? $"{board.name} / {variable.Name}" : variable.Name));
            return choices;
        }
    }

    static class DrawerUI
    {
        public const string HiddenClass = "dialect-hidden";
        const string StylesheetPath = "Packages/com.natteens.dialect/Editor/Styles/DialectAuthoring.uss";

        public static VisualElement Root(string className)
        {
            var root = new VisualElement();
            root.AddToClassList(className);
            var stylesheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StylesheetPath);
            if (stylesheet != null) root.styleSheets.Add(stylesheet);
            return root;
        }

        public static Label EmptyLabel(string text)
        {
            var label = new Label(text);
            label.AddToClassList("dialect-empty");
            return label;
        }

        public static void BuildForGraph(VisualElement root, Action<DialectGraph> build) =>
            root.RegisterCallback<AttachToPanelEvent>(evt =>
            {
                root.Clear();
                build(FindGraph(evt.destinationPanel));
            });

        public static DialectGraph FindGraph(IPanel panel) =>
            DialectGraph.TryFindWindow(panel, out _, out var graph) ? graph : null;
    }
}
