using System.Collections.Generic;
using System.Linq;
using Dialect.Editor.Nodes;
using Unity.GraphToolkit.Editor;
using UnityEditor.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.UIElements;

namespace Dialect.Editor.Views
{
    abstract class DialectNodeView<T> : NodeView<T> where T : DialectNode
    {
        protected const string HiddenClass = "dialect-hidden";
        const string FarClass = "dialect-preview--far";
        const float FarZoom = .5f;

        Button localize;
        VisualElement content;
        DialectGraph graph;

        protected abstract IEnumerable<IPort> TextPorts { get; }
        protected abstract void Build(VisualElement content, VisualElement actions);
        protected abstract void Refresh();

        public override void OnViewBuilt()
        {
            content = new VisualElement();
            content.AddToClassList("dialect-preview");
            var actions = new VisualElement();
            actions.AddToClassList("dialect-preview__actions");
            localize = new Button(() => DialectTextLocalizer.ShowMenu(localize.worldBound, Node, TextPorts))
            {
                text = "Localize",
                tooltip = "Moves the inline text to a String Table and links it here."
            };
            localize.AddToClassList("dialect-preview__localize");
            Build(content, actions);
            actions.Add(localize);
            content.Add(actions);
            View.Root.Add(content);
        }

        public override void OnCullingChanged(bool cullingEnabled)
        {
            if (!cullingEnabled) View.Root.Add(content);
        }

        public override void OnViewLODChanged(float zoom) => content.EnableInClassList(FarClass, zoom < FarZoom);

        public override void OnViewAttached()
        {
            graph = Node.Graph as DialectGraph;
            if (graph != null) graph.Changed += OnGraphChanged;
            LocalizationEditorSettings.EditorEvents.TableEntryModified += OnTableEntryModified;
            RefreshAll();
        }

        public override void OnViewDetached()
        {
            if (graph != null) graph.Changed -= OnGraphChanged;
            LocalizationEditorSettings.EditorEvents.TableEntryModified -= OnTableEntryModified;
        }

        void OnTableEntryModified(SharedTableData.SharedTableEntry entry) => RefreshAll();

        void OnGraphChanged(GraphChanges changes)
        {
            if (changes.ChangedNodes.Any(changed => changed.Node == Node || IsSource(changed.Node)) ||
                changes.ChangedConstantNodes.Any(changed => IsSource(changed.ConstantNode)) ||
                changes.ChangedVariables.Any(changed => IsSource(changed.Variable)))
                RefreshAll();
        }

        void RefreshAll()
        {
            Refresh();
            localize.EnableInClassList(HiddenClass, !TextPorts.Any(DialectTextLocalizer.CanLocalize));
        }

        bool IsSource(INode node) => node != null && TextPorts.Any(port => Source(port) == node);

        bool IsSource(IVariable variable) =>
            variable != null && TextPorts.Any(port => Source(port) is IVariableNode node && node.Variable == variable);

        static INode Source(IPort port) => port.FirstConnectedPort?.GetNode();
    }
}
