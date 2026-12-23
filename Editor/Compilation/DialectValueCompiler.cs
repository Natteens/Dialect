using System;
using System.Collections.Generic;
using Dialect.Blackboards;
using Dialect.Editor.Nodes;
using Dialect.Values;
using Unity.GraphToolkit.Editor;
using UnityEngine.Localization;

namespace Dialect.Editor
{
    static class DialectValueCompiler
    {
        public static DialectTextExpression CompileText(DialectGraph graph, IPort input, List<string> diagnostics)
        {
            if (input == null)
            {
                diagnostics.Add("A required text port is missing.");
                return default;
            }
            if (!input.IsConnected)
            {
                input.TryGetValue(out DialectText text);
                return new DialectTextExpression(text);
            }

            var output = input.FirstConnectedPort;
            if (output == null)
            {
                diagnostics.Add($"Text input '{input.DisplayName}' has an invalid connection.");
                return default;
            }

            var resolver = CompileConnectedValue(graph, output, diagnostics);
            if (resolver == null) return default;
            if (!IsTextType(resolver.ValueType))
            {
                diagnostics.Add($"Value connected to '{input.DisplayName}' resolves as {resolver.ValueType.Name}, expected String, LocalizedString, or DialectText.");
                return default;
            }
            return new DialectTextExpression(resolver, output.ID.ToString());
        }

        public static void ValidateText(IPort input, string label, bool required, Action<string> error)
        {
            if (input == null) { error($"{label} input is missing."); return; }
            if (!input.IsConnected) { ValidateAuthoredText(input, label, required, error); return; }
            var output = input.FirstConnectedPort;
            if (output == null || !IsTextType(GetValueType(output))) error($"{label} has an incompatible value connection.");
        }

        public static void ValidateAuthoredText(IPort input, string label, bool required, Action<string> error)
        {
            input.TryGetValue(out DialectText text);
            if (!text.HasSupportedSource)
                error($"{label} uses the removed Variable mode. Choose Inline or Localized, or connect a Shared Variable node.");
            else if (text.IsEmpty)
            {
                if (required) error($"{label} is empty.");
            }
            else if (text.Source == DialectTextSource.Localized) ValidateLocalization(text.LocalizedValue, label, error);
        }

        static Type GetValueType(IPort output) =>
            output.GetNode() is IDialectValueNodeCompiler compiler ? compiler.ValueType : output.DataType;

        public static bool IsTextType(Type type) => type == typeof(string) || type == typeof(LocalizedString) || type == typeof(DialectText);

        public static DialectValueExpression CompileValue(DialectGraph graph, IPort input, Type expectedType, List<string> diagnostics)
        {
            if (input == null)
            {
                diagnostics.Add("A required value port is missing.");
                return default;
            }
            if (!input.IsConnected)
            {
                input.TryGetValue(out object raw);
                if (!TryCreateValue(expectedType, raw, out var fallback))
                    diagnostics.Add($"Value input '{input.DisplayName}' could not be read as {expectedType.Name}.");
                return new DialectValueExpression(fallback);
            }
            var output = input.FirstConnectedPort;
            var resolver = CompileConnectedValue(graph, output, diagnostics);
            if (resolver == null) return default;
            if (!expectedType.IsAssignableFrom(resolver.ValueType))
                diagnostics.Add($"Value connected to '{input.DisplayName}' resolves as {resolver.ValueType.Name}, expected {expectedType.Name}.");
            return new DialectValueExpression(resolver, output.ID.ToString());
        }

        public static DialectValueResolver CompileConnectedValue(DialectGraph graph, IPort output, List<string> diagnostics)
        {
            if (output == null) { diagnostics.Add("Connected value output is missing."); return null; }
            switch (output.GetNode())
            {
                case IVariableNode variableNode:
                    return CompileVariable(variableNode.Variable, diagnostics);
                case IConstantNode constantNode:
                    return CompileConstant(constantNode, diagnostics);
                case IDialectValueNodeCompiler compiler when output.GetNode() is Node authoringNode:
                    try { return compiler.CompileValue(new DialectValueNodeCompilationContext(graph, authoringNode, diagnostics)); }
                    catch (Exception exception)
                    { diagnostics.Add($"{output.GetNode().Title}: {exception.Message}"); return null; }
                case IDialectValueNodeCompiler:
                    diagnostics.Add("Connected value node is not a supported Graph Toolkit authoring node.");
                    return null;
                default:
                    diagnostics.Add($"{output.GetNode().Title} does not implement IDialectValueNodeCompiler.");
                    return null;
            }
        }

        static void ValidateLocalization(LocalizedString localized, string label, Action<string> error)
        {
            if (DialectTextLocalizer.TryFindEntry(localized, out var collection, out _)) return;
            error($"{label} references a missing localization {(collection == null ? "table" : "entry")}.");
        }

        static DialectValueResolver CompileVariable(IVariable variable, ICollection<string> diagnostics)
        {
            if (variable == null) { diagnostics.Add("Connected graph variable is missing."); return null; }
            if (!TryCreateValue(variable, out var value)) { diagnostics.Add(UnsupportedVariable(variable)); return null; }
            return new DialectVariableValueResolver(variable.ID.ToString(), value.Type);
        }

        static DialectValueResolver CompileConstant(IConstantNode constant, ICollection<string> diagnostics)
        {
            constant.TryGetValue(out object raw);
            if (TryCreateValue(constant.DataType, raw, out var value)) return new DialectConstantValueResolver(value);
            diagnostics.Add($"Constant uses unsupported type {constant.DataType.Name}.");
            return null;
        }

        public static string UnsupportedVariable(IVariable variable) =>
            $"Local variable '{variable.Name}' uses unsupported type {variable.DataType.Name}.";

        public static bool TryCreateValue(IVariable variable, out DialectValue value)
        {
            variable.TryGetDefaultValue(out object raw);
            return TryCreateValue(variable.DataType, raw, out value);
        }

        static bool TryCreateValue(Type type, object raw, out DialectValue value)
        {
            value = null;
            if (!DialectValueUtility.Accepts(type, raw)) return false;
            if (raw is DialectText { HasSupportedSource: true } text) value = text.ToValue();
            else if (DialectValueUtility.TryGetValueType(type, out var valueType)) value = DialectValueUtility.Create(valueType, raw);
            return value != null;
        }
    }
}
