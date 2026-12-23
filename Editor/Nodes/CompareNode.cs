using System;
using System.Collections.Generic;
using System.Linq;
using Dialect.Values;
using Unity.GraphToolkit.Editor;

namespace Dialect.Editor.Nodes
{
    [Serializable, Node("Values", DialectNodeAssets.Icons + "scale.png", "Compare", DialectNodeAssets.Stylesheet)]
    public sealed class CompareNode : DialectValueNode, IDialectValueNodeCompiler
    {
        public const string SettingsOption = "settings";
        public const string LeftPort = "left";
        public const string RightPort = "right";

        protected override void OnDefineOptions(IOptionDefinitionContext context) =>
            context.AddOption<DialectCompareSettings>(SettingsOption).WithDisplayName("Operator")
                .WithTooltip("Lists the operators that make sense for the type picked on the A and B ports.")
                .WithDefaultValue(new DialectCompareSettings(DialectCompareType.String, DialectComparisonOperator.Equal));

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            DefaultColor = new UnityEngine.Color(.42f, .55f, .72f);
            var settings = ReadSettings();
            Subtitle = OperatorLabel(settings.Operator);
            Tooltip = "Compares two typed values. Pick the type on either port. Float equality is exact.";
            var types = TypesStartingWith(settings.Type).ToList();
            AddTypedInput(context, LeftPort, "A", types);
            AddTypedInput(context, RightPort, "B", types);
            AddValueOutput<bool>(context, ValueOutput, "Result");
        }

        protected override void OnPortDataTypeChanged(IPort port, Type previousType, Type newType)
        {
            var settings = ReadSettings();
            var type = CompareTypes.First(candidate => SystemType(candidate) == newType);
            if (type != settings.Type)
                GetNodeOptionByName(SettingsOption).TrySetValue(new DialectCompareSettings(type, settings.Operator));
            SetDataType(newType, GetInputPortByName(LeftPort), GetInputPortByName(RightPort));
        }

        public Type ValueType => typeof(bool);

        public DialectValueResolver CompileValue(DialectValueNodeCompilationContext context)
        {
            var settings = ReadSettings();
            if (!IsValid(settings)) context.Error("Select an operator supported by the comparison type.");
            var type = SystemType(settings.Type);
            return new CompareValueResolver(settings.Type, settings.Operator,
                context.CompileValue(LeftPort, type), context.CompileValue(RightPort, type));
        }

        public void Validate(DialectValueNodeValidationContext context)
        {
            if (context.IsStrict && !IsValid(ReadSettings())) context.Error("Select an operator supported by the comparison type.");
        }

        DialectCompareSettings ReadSettings()
        {
            var value = new DialectCompareSettings(DialectCompareType.String, DialectComparisonOperator.Equal);
            GetNodeOptionByName(SettingsOption)?.TryGetValue(out value);
            return value;
        }

        static bool IsValid(DialectCompareSettings settings) =>
            Enum.IsDefined(typeof(DialectCompareType), settings.Type) && CompareValueResolver.IsSupported(settings.Type, settings.RawOperator);

        static IEnumerable<DialectCompareType> CompareTypes => Enum.GetValues(typeof(DialectCompareType)).Cast<DialectCompareType>();

        static IEnumerable<Type> TypesStartingWith(DialectCompareType first) =>
            CompareTypes.OrderByDescending(type => type == first).Select(SystemType);

        static Type SystemType(DialectCompareType type) => type switch
        {
            DialectCompareType.Boolean => typeof(bool),
            DialectCompareType.Integer => typeof(int),
            DialectCompareType.Float => typeof(float),
            DialectCompareType.Object => typeof(UnityEngine.Object),
            _ => typeof(string)
        };

        static string OperatorLabel(DialectComparisonOperator value) => value switch
        {
            DialectComparisonOperator.NotEqual => "A is not equal to B",
            DialectComparisonOperator.Less => "A is less than B",
            DialectComparisonOperator.LessOrEqual => "A is less than or equal to B",
            DialectComparisonOperator.Greater => "A is greater than B",
            DialectComparisonOperator.GreaterOrEqual => "A is greater than or equal to B",
            _ => "A is equal to B"
        };
    }
}
