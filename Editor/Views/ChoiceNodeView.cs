using System;
using System.Collections.Generic;
using System.Linq;
using Dialect.Editor.Nodes;
using Unity.GraphToolkit.Editor;
using UnityEngine.UIElements;

namespace Dialect.Editor.Views
{
    sealed class ChoiceNodeView : DialectNodeView<ChoiceNode>
    {
        readonly VisualElement rows = new();
        Button add;

        protected override IEnumerable<IPort> TextPorts =>
            Node.Choices.Ports.Select(port => Node.GetInputPortByName(ChoiceNode.TextName(port)));

        protected override void Build(VisualElement content, VisualElement actions)
        {
            add = IconButton("plus", "Adds a choice at the end.", () => Node.ChangeChoices("Add choice", Node.Choices.WithAdded()));
            add.AddToClassList("dialect-preview__add");
            content.Add(rows);
            actions.Add(add);
        }

        protected override void Refresh()
        {
            rows.Clear();
            var position = 0;
            foreach (var port in TextPorts) rows.Add(CreateRow(port, position++));
            add.SetEnabled(position < DialectPortCount.Max);
        }

        VisualElement CreateRow(IPort port, int position)
        {
            var row = new DialectTextPreview("Empty choice");
            row.Show(port);
            var number = new Label($"{position + 1}");
            number.AddToClassList("dialect-preview__number");
            row.Insert(0, number);

            var up = IconButton("chevron-up", "Moves this choice up. Its wires follow it.",
                () => Node.ChangeChoices("Move choice", Node.Choices.WithMoved(position, position - 1)));
            var down = IconButton("chevron-down", "Moves this choice down. Its wires follow it.",
                () => Node.ChangeChoices("Move choice", Node.Choices.WithMoved(position, position + 1)));
            var remove = IconButton("x", "Removes this choice and its wires.",
                () => Node.ChangeChoices("Remove choice", Node.Choices.WithRemoved(position)));
            up.SetEnabled(position > 0);
            down.SetEnabled(position < Node.Choices.Count - 1);
            remove.SetEnabled(Node.Choices.Count > DialectPortCount.Min);
            row.Add(up);
            row.Add(down);
            row.Add(remove);
            return row;
        }

        static Button IconButton(string icon, string tooltip, Action action)
        {
            var button = new Button(action) { tooltip = tooltip };
            button.AddToClassList("dialect-preview__icon-button");
            var image = new VisualElement { pickingMode = PickingMode.Ignore };
            image.AddToClassList("dialect-preview__icon");
            image.AddToClassList($"dialect-preview__icon--{icon}");
            button.Add(image);
            return button;
        }
    }
}
