using System;
using System.Collections.Generic;
using System.Linq;
using Dialect.Blackboards;
using Dialect.Core;
using Dialect.Editor.Nodes;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Dialect.Editor
{
    [Serializable, Graph(AssetExtension)]
    public sealed class DialectGraph : Graph
    {
        public const string AssetExtension = "dlg";
        internal const string AutomaticCycleMessage = "The graph contains a loop that never pauses. Add a Dialogue, Choice or Wait node inside it.";
        [SerializeField] List<DialectBlackboard> blackboards = new();
        [NonSerialized] bool strictValidation;
        [NonSerialized] bool hasImportErrors;
        [field: NonSerialized] internal event Action<GraphChanges> Changed;
        public IReadOnlyList<DialectBlackboard> Blackboards => blackboards;

        public bool LinkBlackboard(DialectBlackboard blackboard)
        {
            if (blackboard == null || blackboards.Contains(blackboard)) return false;
            blackboards.Add(blackboard);
            return true;
        }

        public bool UnlinkBlackboard(DialectBlackboard blackboard) => blackboards.Remove(blackboard);
        public bool IsBlackboardLinked(DialectBlackboard blackboard) => blackboard != null && blackboards.Contains(blackboard);

        internal void SetBlackboards(IEnumerable<DialectBlackboard> values)
        {
            blackboards.Clear();
            foreach (var value in values)
                if (value != null && !blackboards.Contains(value)) blackboards.Add(value);
        }

        public static DialectGraph CreateInitialized(string path)
        {
            var graph = GraphDatabase.CreateGraph<DialectGraph>(path);
            if (graph.NodeCount != 0) return graph;
            graph.UndoBeginRecordGraph("Create dialogue flow");
            var start = new StartNode { Position = new Vector2(120, 180) };
            var end = new EndNode { Position = new Vector2(480, 180) };
            graph.AddNode(start);
            graph.AddNode(end);
            graph.Connect(start.GetOutputPortByName(DialectNode.FlowOutput), end.GetInputPortByName(DialectNode.FlowInput));
            foreach (var blackboard in DialectProjectSettings.instance.DefaultBlackboards) graph.LinkBlackboard(blackboard);
            graph.UndoEndRecordGraph();
            GraphDatabase.SaveGraph(graph);
            return graph;
        }

        internal static bool TryFindWindow(IPanel panel, out EditorWindow window, out DialectGraph graph)
        {
            window = panel == null ? null : GraphWindows().FirstOrDefault(candidate => candidate.rootVisualElement.panel == panel);
            graph = OpenGraph(window);
            return graph != null;
        }

        internal static bool TryFindOpen(string assetGuid, out DialectGraph graph)
        {
            graph = GraphWindows().Select(OpenGraph).FirstOrDefault(open => open.AssetGuid.ToString() == assetGuid);
            return graph != null;
        }

        static IEnumerable<EditorWindow> GraphWindows() =>
            Resources.FindObjectsOfTypeAll<EditorWindow>().Where(window => OpenGraph(window) != null);

        static DialectGraph OpenGraph(EditorWindow window) => (window as IGraphWindow)?.Graph as DialectGraph;

        public override bool IsConnectionAllowed(IPort source, IPort destination)
        {
            if (source == null || destination == null || source.GetNode() == destination.GetNode() || source.Direction == destination.Direction)
                return false;
            var input = source.Direction == PortDirection.Input ? source : destination;
            var output = source.Direction == PortDirection.Output ? source : destination;
            if (output.GetNode() is SharedVariableNode shared && shared.TryGetResolvedType(out var sharedType))
                return Accepts(input.DataType, sharedType);
            return base.IsConnectionAllowed(source, destination) || Accepts(input.DataType, output.DataType);
        }

        static bool Accepts(Type input, Type output) =>
            input == typeof(DialectText) ? DialectValueCompiler.IsTextType(output) : input.IsAssignableFrom(output);

        public override void OnGraphChanged(GraphLogger logger)
        {
            Validate(logger, strictValidation ? DialectValidationMode.Strict : DialectValidationMode.Live);
            strictValidation = hasImportErrors;
            Changed?.Invoke(logger.GraphChanges);
        }

        public IReadOnlyList<string> ValidateAndSave()
        {
            strictValidation = true;
            RefreshView();
            var path = GraphDatabase.GetGraphAssetPath(this);
            using (new AssetDatabase.AssetEditingScope())
            {
                GraphDatabase.SaveGraph(this);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            var diagnostics = AssetDatabase.LoadAssetAtPath<DialectRuntimeGraph>(path).Diagnostics;
            hasImportErrors = diagnostics.Count > 0;
            return diagnostics;
        }

        void RefreshView()
        {
            var node = GetNodes().OfType<Node>().FirstOrDefault();
            if (node == null) return;
            UndoBeginRecordGraph("Validate dialogue graph", node);
            UndoEndRecordGraph();
        }

        public void Validate(GraphLogger logger) => Validate(logger, DialectValidationMode.Strict);

        public void Validate(GraphLogger logger, DialectValidationMode mode)
        {
            var nodes = GetNodes().ToList();
            var starts = nodes.OfType<StartNode>().ToList();
            var ends = nodes.OfType<EndNode>().ToList();
            if (starts.Count == 0) logger.LogError("The graph needs one Start node.", this,
                new GraphLogAction("Create Start", context => ((DialectGraph)context).CreateStart()));
            else if (starts.Count > 1) logger.LogError("The graph has multiple Start nodes.", this);
            if (ends.Count == 0) logger.LogError("The graph needs at least one End node.", this,
                new GraphLogAction("Create End", context => ((DialectGraph)context).CreateEnd()));

            DialectBlackboardValidator.Validate(this, (message, board) => ReportBlackboardProblem(logger, message, board));

            foreach (var node in nodes.OfType<DialectNode>())
            {
                if (node is IDialectNodeCompiler compiler) compiler.Validate(new DialectNodeValidationContext(this, node, logger, mode));
                else logger.LogError($"{node.Title} does not implement IDialectNodeCompiler.", node);
            }

            foreach (var node in nodes.OfType<DialectValueNode>())
            {
                if (node is IDialectValueNodeCompiler compiler)
                    compiler.Validate(new DialectValueNodeValidationContext(this, node, logger, mode));
                else logger.LogError($"{node.Title} does not implement IDialectValueNodeCompiler.", node);
            }

            if (mode != DialectValidationMode.Strict || starts.Count != 1) return;
            var reachable = FindReachable(starts[0]);
            foreach (var node in nodes.OfType<DialectNode>().Where(node => !reachable.Contains(node)))
                logger.LogWarning($"{node.Title} is unreachable from Start.", node);
            if (HasAutomaticCycle(reachable)) logger.LogError(AutomaticCycleMessage, this);
        }

        internal static bool HasAutomaticCycle(StartNode start) => HasAutomaticCycle(FindReachable(start));

        void ReportBlackboardProblem(GraphLogger logger, string message, DialectBlackboard board)
        {
            if (board == null) logger.LogError(message, this);
            else logger.LogError(message, this, new GraphLogAction("Select Blackboard", _ => Selection.activeObject = board));
        }

        void CreateStart()
        {
            UndoBeginRecordGraph("Create Start node");
            AddNode(new StartNode { Position = new Vector2(120, 180) });
            UndoEndRecordGraph();
            GraphDatabase.SaveGraph(this);
        }

        void CreateEnd()
        {
            UndoBeginRecordGraph("Create End node");
            AddNode(new EndNode { Position = new Vector2(480, 180) });
            UndoEndRecordGraph();
            GraphDatabase.SaveGraph(this);
        }

        static bool HasAutomaticCycle(IEnumerable<INode> nodes)
        {
            var visiting = new HashSet<INode>();
            var visited = new HashSet<INode>();
            return nodes.Any(node => Visit(node, visiting, visited));
        }

        static bool Visit(INode node, ISet<INode> visiting, ISet<INode> visited)
        {
            if (node is IDialectNodeCompiler compiler && compiler.PausesFlow) return false;
            if (visiting.Contains(node)) return true;
            if (!visited.Add(node)) return false;
            visiting.Add(node);
            var connected = new List<IPort>();
            for (var i = 0; i < node.OutputPortCount; i++)
            {
                connected.Clear();
                node.GetOutputPort(i).GetConnectedPorts(connected);
                foreach (var port in connected)
                    if (port.GetNode() is DialectNode && Visit(port.GetNode(), visiting, visited)) return true;
            }
            visiting.Remove(node);
            return false;
        }

        static HashSet<INode> FindReachable(INode start)
        {
            var found = new HashSet<INode>();
            var pending = new Stack<INode>();
            pending.Push(start);
            while (pending.Count > 0)
            {
                var node = pending.Pop();
                if (!found.Add(node)) continue;
                for (var i = 0; i < node.OutputPortCount; i++)
                {
                    var port = node.GetOutputPort(i);
                    if (port.IsConnected)
                    {
                        var connected = new List<IPort>();
                        port.GetConnectedPorts(connected);
                        foreach (var target in connected) pending.Push(target.GetNode());
                    }
                }
            }
            return found;
        }
    }
}
