using System;
using System.Collections.Generic;
using System.Linq;
using Dialect.Blackboards;
using Dialect.Values;
using Unity.GraphToolkit.Editor;

namespace Dialect.Editor.Nodes
{
    [Serializable, Node("Values", DialectNodeAssets.Icons + "toggle-left.png", "Select", DialectNodeAssets.Stylesheet)]
    public sealed class SelectNode : DialectValueNode, IDialectValueNodeCompiler
    {
        public const string ConditionPort = "condition";
        public const string TruePort = "trueValue";
        public const string FalsePort = "falseValue";

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            DefaultColor = new UnityEngine.Color(.42f, .55f, .72f);
            Subtitle = "Condition ? True : False";
            Tooltip = "Returns exactly one of two typed values. Pick the type on any value port.";
            AddValueInput<bool>(context, ConditionPort, "Condition");
            AddTypedInput(context, TruePort, "True", SelectableTypes);
            AddTypedInput(context, FalsePort, "False", SelectableTypes);
            context.AddOutputPort(ValueOutput).WithDataTypes(SelectableTypes).WithDisplayName("Value").WithConnectorUI(PortConnectorUI.Circle)
                .WithCapacity(PortCapacity.Multi).Build();
        }

        protected override void OnPortDataTypeChanged(IPort port, Type previousType, Type newType) =>
            SetDataType(newType, GetInputPortByName(TruePort), GetInputPortByName(FalsePort), GetOutputPortByName(ValueOutput));

        public Type ValueType => GetOutputPortByName(ValueOutput)?.DataType ?? typeof(string);

        public DialectValueResolver CompileValue(DialectValueNodeCompilationContext context)
        {
            DialectValueUtility.TryGetValueType(ValueType, out var type);
            return new SelectValueResolver(type, context.CompileValue(ConditionPort, typeof(bool)),
                context.CompileValue(TruePort, ValueType), context.CompileValue(FalsePort, ValueType));
        }

        public void Validate(DialectValueNodeValidationContext context) { }

        static IEnumerable<Type> SelectableTypes =>
            Enum.GetValues(typeof(DialectValueType)).Cast<DialectValueType>().Select(DialectValueUtility.GetSystemType);
    }
}
