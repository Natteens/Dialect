using System;
using System.Collections.Generic;
using Dialect.Core;
using Dialect.Editor.Utils;
using Dialect.Values;
using Unity.GraphToolkit.Editor;

namespace Dialect.Editor.Nodes
{
    public enum DialectValidationMode { Live, Strict }

    [Serializable]
    public abstract class DialectNode : Node
    {
        public const string FlowInput = "flowIn";
        public const string FlowOutput = "flowOut";
        protected static void AddFlowInput(IPortDefinitionContext context, string name = FlowInput, string label = "In") =>
            context.AddInputPort(name).WithDisplayName(label).WithConnectorUI(PortConnectorUI.Arrowhead)
                .WithCapacity(PortCapacity.Multi).Build();
        protected static void AddFlowOutput(IPortDefinitionContext context, string name = FlowOutput, string label = "Out") =>
            context.AddOutputPort(name).WithDisplayName(label).WithConnectorUI(PortConnectorUI.Arrowhead)
                .WithCapacity(PortCapacity.Single).Build();
        protected static void AddValueInput<T>(IPortDefinitionContext context, string name, string label, string tooltip = "") =>
            context.AddInputPort<T>(name).WithDisplayName(label).WithTooltip(tooltip).WithConnectorUI(PortConnectorUI.Circle)
                .WithCapacity(PortCapacity.Single).Build();

        protected static void AddValueOutput<T>(IPortDefinitionContext context, string name, string label) =>
            context.AddOutputPort<T>(name).WithDisplayName(label).WithConnectorUI(PortConnectorUI.Circle)
                .WithCapacity(PortCapacity.Multi).Build();
    }

    [Serializable]
    public abstract class DialectValueNode : Node
    {
        public const string ValueOutput = "value";
        protected static void AddValueInput<T>(IPortDefinitionContext context, string name, string label) =>
            context.AddInputPort<T>(name).WithDisplayName(label).WithConnectorUI(PortConnectorUI.Circle)
                .WithCapacity(PortCapacity.Single).Build();
        protected static void AddValueOutput<T>(IPortDefinitionContext context, string name = ValueOutput, string label = "Value") =>
            context.AddOutputPort<T>(name).WithDisplayName(label).WithConnectorUI(PortConnectorUI.Circle)
                .WithCapacity(PortCapacity.Multi).Build();

        private protected static void AddTypedInput(IPortDefinitionContext context, string name, string label, IEnumerable<Type> types) =>
            context.AddInputPort(name).WithDataTypes(types).WithDisplayName(label).WithConnectorUI(PortConnectorUI.Circle)
                .WithCapacity(PortCapacity.Single).Build();

        private protected static void SetDataType(Type type, params IPort[] ports)
        {
            foreach (var port in ports)
                if (port != null && port.DataType != type) port.TrySetDataType(type);
        }
    }

    public interface IDialectNodeCompiler
    {
        RuntimeNode Compile(DialectNodeCompilationContext context);
        void Validate(DialectNodeValidationContext context);
        bool PausesFlow { get; }
    }

    public interface IDialectValueNodeCompiler
    {
        Type ValueType { get; }
        DialectValueResolver CompileValue(DialectValueNodeCompilationContext context);
        void Validate(DialectValueNodeValidationContext context);
    }

    public sealed class DialectNodeCompilationContext
    {
        readonly IReadOnlyDictionary<INode, int> indices;
        readonly List<string> diagnostics;
        internal DialectNodeCompilationContext(DialectGraph graph, DialectNode node, IReadOnlyDictionary<INode, int> indices,
            List<string> diagnostics) { Graph = graph; Node = node; this.indices = indices; this.diagnostics = diagnostics; }
        public DialectGraph Graph { get; }
        public DialectNode Node { get; }
        public T Read<T>(string portName) => NodeUtility.GetInputPortValue<T>(Node.GetInputPortByName(portName));
        public DialectTextExpression ReadText(string portName, string label) => ReadText(portName, label, false);
        public DialectTextExpression ReadRequiredText(string portName, string label) => ReadText(portName, label, true);
        DialectTextExpression ReadText(string portName, string label, bool required)
        {
            var port = Node.GetInputPortByName(portName);
            if (port is { IsConnected: false }) DialectValueCompiler.ValidateAuthoredText(port, label, required, Error);
            return DialectValueCompiler.CompileText(Graph, port, diagnostics);
        }
        public DialectValueExpression CompileValue(string portName, Type expectedType) =>
            DialectValueCompiler.CompileValue(Graph, Node.GetInputPortByName(portName), expectedType, diagnostics);
        public int Target(string portName, bool required = true)
        {
            var port = Node.GetOutputPortByName(portName);
            if (port != null && port.IsConnected && port.FirstConnectedPort != null &&
                indices.TryGetValue(port.FirstConnectedPort.GetNode(), out var index)) return index;
            if (required) Error($"Required output '{portName}' is not connected.");
            return -1;
        }
        public void Error(string message) => diagnostics.Add($"{Node.Title}: {message}");
    }

    public sealed class DialectValueNodeCompilationContext
    {
        readonly List<string> diagnostics;
        internal DialectValueNodeCompilationContext(DialectGraph graph, Node node, List<string> diagnostics)
        { Graph = graph; Node = node; this.diagnostics = diagnostics; }
        public DialectGraph Graph { get; }
        public Node Node { get; }
        public T Read<T>(string portName) => NodeUtility.GetInputPortValue<T>(Node.GetInputPortByName(portName));
        public DialectValueExpression CompileValue(string portName, Type expectedType) =>
            DialectValueCompiler.CompileValue(Graph, Node.GetInputPortByName(portName), expectedType, diagnostics);
        public void Error(string message) => diagnostics.Add($"{Node.Title}: {message}");
    }

    public sealed class DialectNodeValidationContext
    {
        readonly GraphLogger logger;
        internal DialectNodeValidationContext(DialectGraph graph, DialectNode node, GraphLogger logger, DialectValidationMode mode)
        { Graph = graph; Node = node; this.logger = logger; Mode = mode; }
        public DialectGraph Graph { get; }
        public DialectNode Node { get; }
        public DialectValidationMode Mode { get; }
        public bool IsStrict => Mode == DialectValidationMode.Strict;
        public bool IsConnected(string portName)
        {
            var port = Node.GetInputPortByName(portName) ?? Node.GetOutputPortByName(portName);
            return port != null && port.IsConnected;
        }
        public T Read<T>(string portName) => NodeUtility.GetInputPortValue<T>(Node.GetInputPortByName(portName));
        public void ValidateText(string portName, string label, bool required = true) => DialectValueCompiler.ValidateText(
            Node.GetInputPortByName(portName), label, required, Error);
        public void Error(string message) => logger.LogError(message, Node);
        public void Warning(string message) => logger.LogWarning(message, Node);
    }

    public sealed class DialectValueNodeValidationContext
    {
        readonly GraphLogger logger;
        internal DialectValueNodeValidationContext(DialectGraph graph, Node node, GraphLogger logger, DialectValidationMode mode)
        { Graph = graph; Node = node; this.logger = logger; Mode = mode; }
        public DialectGraph Graph { get; }
        public Node Node { get; }
        public DialectValidationMode Mode { get; }
        public bool IsStrict => Mode == DialectValidationMode.Strict;
        public bool IsConnected(string portName) => Node.GetInputPortByName(portName)?.IsConnected == true;
        public T Read<T>(string portName) => NodeUtility.GetInputPortValue<T>(Node.GetInputPortByName(portName));
        public void Error(string message) => logger.LogError(message, Node);
        public void Warning(string message) => logger.LogWarning(message, Node);
    }
}
