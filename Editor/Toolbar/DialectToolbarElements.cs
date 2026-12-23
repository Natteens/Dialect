using Unity.GraphToolkit.Editor;
using UnityEditor.Toolbars;
using UnityEngine;
using UnityEngine.UIElements;

namespace Dialect.Editor
{
    [GraphToolbarElement("Dialect/Validate", typeof(DialectGraph), 100)]
    sealed class DialectValidateToolbarButton : EditorToolbarButton
    {
        public DialectValidateToolbarButton()
        {
            text = "Validate";
            tooltip = "Save this graph and show every problem that would stop it from playing.";
            clicked += Validate;
        }

        void Validate()
        {
            if (!DialectGraph.TryFindWindow(panel, out var window, out var graph)) return;
            var problems = graph.ValidateAndSave().Count;
            window.ShowNotification(new GUIContent(problems switch
            {
                0 => "No problems found",
                1 => "1 problem found. See the Console.",
                _ => $"{problems} problems found. See the Console."
            }));
        }
    }

    [GraphToolbarElement("Dialect/Blackboards", typeof(DialectGraph), 110)]
    sealed class DialectBlackboardsToolbarButton : EditorToolbarButton
    {
        public DialectBlackboardsToolbarButton()
        {
            text = "Blackboards";
            tooltip = "Link, reorder or unlink the blackboards this graph can use.";
            clicked += Open;
        }

        void Open()
        {
            if (DialectGraph.TryFindWindow(panel, out _, out var graph)) DialectGraphBlackboardsWindow.Open(graph);
        }
    }

    [GraphToolbarElement("Dialect/RuntimeDebug", typeof(DialectGraph), 120)]
    sealed class DialectRuntimeDebugToolbarToggle : EditorToolbarToggle
    {
        public DialectRuntimeDebugToolbarToggle()
        {
            text = "Runtime Debug";
            tooltip = "Show the running dialogue session in this graph during Play Mode.";
            SetValueWithoutNotify(DialectProjectSettings.instance.RuntimeDebugEnabled);
            INotifyValueChangedExtensions.RegisterValueChangedCallback<bool>(this,
                evt => DialectProjectSettings.instance.RuntimeDebugEnabled = evt.newValue);
        }
    }
}
