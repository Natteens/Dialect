using System;
using Dialect.Blackboards;
using Dialect.Executors;
using UnityEngine;
using UnityEngine.Localization;

namespace Dialect.Values
{
    [Serializable]
    public abstract class DialectValueResolver
    {
        public abstract Type ValueType { get; }
        public abstract object Resolve(DialectExecutionContext context);
        public virtual T Resolve<T>(DialectExecutionContext context) => DialectValueUtility.Cast<T>(Resolve(context));
    }

    [Serializable]
    public sealed class DialectConstantValueResolver : DialectValueResolver
    {
        [SerializeReference] DialectValue value;

        public DialectConstantValueResolver(DialectValue value) => this.value = value?.Clone();
        public override Type ValueType => DialectValueUtility.GetSystemType(value?.Type ?? DialectValueType.String);
        public override object Resolve(DialectExecutionContext context) => value?.BoxedValue;
        public override T Resolve<T>(DialectExecutionContext context) => DialectValueUtility.Read<T>(value);
    }

    [Serializable]
    public sealed class DialectVariableValueResolver : DialectValueResolver
    {
        [SerializeField] string variableId;
        [SerializeField] DialectValueType valueType;

        public DialectVariableValueResolver(string variableId, DialectValueType valueType)
        { this.variableId = variableId; this.valueType = valueType; }

        public string VariableId => variableId;
        public override Type ValueType => DialectValueUtility.GetSystemType(valueType);
        public override object Resolve(DialectExecutionContext context) => Find(context)?.BoxedValue;
        public override T Resolve<T>(DialectExecutionContext context) => DialectValueUtility.Read<T>(Find(context));

        DialectValue Find(DialectExecutionContext context) =>
            context.Variables.TryGetValue(variableId, out var value) ? value : null;
    }

    public static class DialectValueUtility
    {
        internal static T Read<T>(DialectValue value) =>
            value is DialectValue<T> typed ? typed.Value : Cast<T>(value?.BoxedValue);

        internal static T Cast<T>(object value) => value switch
        {
            T typed => typed,
            null when default(T) is null => default,
            _ => throw new InvalidOperationException(
                $"Expected a {typeof(T).Name} value but resolved {value?.GetType().Name ?? "nothing"}.")
        };

        public static Type GetSystemType(DialectValueType type) => type switch
        {
            DialectValueType.LocalizedString => typeof(LocalizedString),
            DialectValueType.Boolean => typeof(bool),
            DialectValueType.Integer => typeof(int),
            DialectValueType.Float => typeof(float),
            DialectValueType.Object => typeof(UnityEngine.Object),
            _ => typeof(string)
        };

        internal static bool TryGetValueType(Type type, out DialectValueType valueType)
        {
            foreach (DialectValueType candidate in Enum.GetValues(typeof(DialectValueType)))
                if (GetSystemType(candidate).IsAssignableFrom(type))
                {
                    valueType = candidate;
                    return true;
                }
            valueType = default;
            return false;
        }

        internal static bool Accepts(Type type, object value) => value == null ? !type.IsValueType : type.IsInstanceOfType(value);

        public static DialectValue Create(DialectValueType type, object value = null) => type switch
        {
            DialectValueType.LocalizedString => new DialectLocalizedStringValue(value as LocalizedString ?? new LocalizedString()),
            DialectValueType.Boolean => new DialectBoolValue(value is bool boolean && boolean),
            DialectValueType.Integer => new DialectIntValue(value is int integer ? integer : 0),
            DialectValueType.Float => new DialectFloatValue(value is float number ? number : 0f),
            DialectValueType.Object => new DialectObjectValue(value as UnityEngine.Object),
            _ => new DialectStringValue(value as string ?? string.Empty)
        };
    }
}
