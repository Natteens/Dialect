using System.Collections.Generic;
using System.Linq;
using Dialect.Blackboards;
using Dialect.Core;
using Dialect.Editor.Nodes;
using Unity.GraphToolkit.Editor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Dialect.Editor.AssetImport
{
    [ScriptedImporter(3, DialectGraph.AssetExtension)]
    public sealed class DialectGraphImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext context)
        {
            var runtime = ScriptableObject.CreateInstance<DialectRuntimeGraph>();
            runtime.name = System.IO.Path.GetFileNameWithoutExtension(context.assetPath);
            var diagnostics = new List<string>();
            var graph = GraphDatabase.LoadGraphForImporter<DialectGraph>(context.assetPath);
            if (graph == null)
            {
                diagnostics.Add("The authoring graph could not be loaded.");
                runtime.Configure(context.assetPath, -1, new List<RuntimeNode>(), null, diagnostics);
                AddRuntime(context, runtime);
                LogDiagnostics(context, runtime);
                return;
            }

            var authoringNodes = graph.GetNodes().OfType<DialectNode>().ToList();
            DialectBlackboardValidator.Validate(graph, (message, _) => diagnostics.Add(message));
            var localVariables = CompileLocalVariables(graph);
            var blackboards = graph.Blackboards.Where(board => board != null).Distinct().ToList();
            var indices = new Dictionary<INode, int>();
            for (var i = 0; i < authoringNodes.Count; i++) indices[authoringNodes[i]] = i;
            var compiled = new List<RuntimeNode>(authoringNodes.Count);
            foreach (var node in authoringNodes)
            {
                RuntimeNode runtimeNode = null;
                if (node is IDialectNodeCompiler compiler)
                {
                    try { runtimeNode = compiler.Compile(new DialectNodeCompilationContext(graph, node, indices, diagnostics)); }
                    catch (System.Exception exception) { diagnostics.Add($"{node.Title}: {exception.Message}"); }
                }
                else diagnostics.Add($"{node.Title}: missing IDialectNodeCompiler implementation.");
                runtimeNode ??= new InvalidRuntimeNode($"{node.Title} could not be compiled.");
                runtimeNode.SetAuthoringId(node.ID.ToString());
                compiled.Add(runtimeNode);
            }

            var starts = authoringNodes.OfType<StartNode>().ToList();
            if (starts.Count != 1) diagnostics.Add($"Expected exactly one Start node, found {starts.Count}.");
            else if (DialectGraph.HasAutomaticCycle(starts[0])) diagnostics.Add(DialectGraph.AutomaticCycleMessage);
            if (!authoringNodes.OfType<EndNode>().Any()) diagnostics.Add("Expected at least one End node.");
            var entry = starts.Count == 1 ? indices[starts[0]] : -1;
            runtime.Configure(graph.ID.ToString(), entry, compiled, localVariables, blackboards,
                CompileTransitions(authoringNodes, indices), diagnostics);
            AddRuntime(context, runtime);
            if (authoringNodes.Count > 0) LogDiagnostics(context, runtime);
        }

        static void LogDiagnostics(AssetImportContext context, DialectRuntimeGraph runtime)
        {
            foreach (var message in runtime.Diagnostics) context.LogImportError(message, runtime);
        }

        static List<DialectVariableDefinition> CompileLocalVariables(DialectGraph graph)
        {
            var definitions = new List<DialectVariableDefinition>();
            foreach (var variable in graph.GetVariables())
                if (DialectValueCompiler.TryCreateValue(variable, out var value))
                    definitions.Add(new DialectVariableDefinition(variable.ID.ToString(), variable.Name, value));
            return definitions;
        }

        static List<DialectTransition> CompileTransitions(IReadOnlyList<DialectNode> nodes,
            IReadOnlyDictionary<INode, int> indices)
        {
            var transitions = new List<DialectTransition>();
            var connected = new List<IPort>();
            for (var i = 0; i < nodes.Count; i++)
            {
                var outputIndex = 0;
                foreach (var output in nodes[i].GetOutputPorts())
                {
                    connected.Clear();
                    output.GetConnectedPorts(connected);
                    foreach (var input in connected)
                        if (indices.TryGetValue(input.GetNode(), out var target))
                            transitions.Add(new DialectTransition(i, target, output.ID.ToString(), input.ID.ToString(), outputIndex));
                    outputIndex++;
                }
            }
            return transitions;
        }

        static void AddRuntime(AssetImportContext context, DialectRuntimeGraph runtime)
        {
            context.AddObjectToAsset("RuntimeGraph", runtime);
            context.SetMainObject(runtime);
        }
    }

    [System.Serializable]
    sealed class InvalidRuntimeNode : RuntimeNode
    {
        [SerializeField] string message;
        public InvalidRuntimeNode(string message) => this.message = message;
        public override DialectExecutionResult Execute(Executors.DialectExecutionContext context) =>
            throw new System.InvalidOperationException(message);
    }
}
