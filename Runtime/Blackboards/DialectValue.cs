using System;
using UnityEngine;
using UnityEngine.Localization;

namespace Dialect.Blackboards
{
    public enum DialectValueType { String, LocalizedString, Boolean, Integer, Float, Object }

    [Serializable]
    public abstract class DialectValue
    {
        public abstract DialectValueType Type { get; }
        public abstract object BoxedValue { get; }
        public abstract DialectValue Clone();
    }

    [Serializable]
    public abstract class DialectValue<T> : DialectValue
    {
        [SerializeField] T value;
        protected DialectValue(T value) => this.value = value;
        public T Value => value;
        public override object BoxedValue => value;
    }

    [Serializable]
    public sealed class DialectStringValue : DialectValue<string>
    {
        public DialectStringValue() : this(null) { }
        public DialectStringValue(string value) : base(value) { }
        public override DialectValueType Type => DialectValueType.String;
        public override DialectValue Clone() => new DialectStringValue(Value);
    }

    [Serializable]
    public sealed class DialectLocalizedStringValue : DialectValue<LocalizedString>
    {
        public DialectLocalizedStringValue() : this(null) { }
        public DialectLocalizedStringValue(LocalizedString value) : base(value ?? new LocalizedString()) { }
        public override DialectValueType Type => DialectValueType.LocalizedString;
        public override DialectValue Clone() => new DialectLocalizedStringValue(Value);
    }

    [Serializable]
    public sealed class DialectBoolValue : DialectValue<bool>
    {
        public DialectBoolValue() : this(false) { }
        public DialectBoolValue(bool value) : base(value) { }
        public override DialectValueType Type => DialectValueType.Boolean;
        public override DialectValue Clone() => new DialectBoolValue(Value);
    }

    [Serializable]
    public sealed class DialectIntValue : DialectValue<int>
    {
        public DialectIntValue() : this(0) { }
        public DialectIntValue(int value) : base(value) { }
        public override DialectValueType Type => DialectValueType.Integer;
        public override DialectValue Clone() => new DialectIntValue(Value);
    }

    [Serializable]
    public sealed class DialectFloatValue : DialectValue<float>
    {
        public DialectFloatValue() : this(0f) { }
        public DialectFloatValue(float value) : base(value) { }
        public override DialectValueType Type => DialectValueType.Float;
        public override DialectValue Clone() => new DialectFloatValue(Value);
    }

    [Serializable]
    public sealed class DialectObjectValue : DialectValue<UnityEngine.Object>
    {
        public DialectObjectValue() : this(null) { }
        public DialectObjectValue(UnityEngine.Object value) : base(value) { }
        public override DialectValueType Type => DialectValueType.Object;
        public override DialectValue Clone() => new DialectObjectValue(Value);
    }
}
