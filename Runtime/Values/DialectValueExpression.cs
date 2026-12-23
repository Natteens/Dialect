using System;
using Dialect.Blackboards;
using Dialect.Executors;
using UnityEngine;

namespace Dialect.Values
{
    [Serializable]
    public struct DialectValueExpression
    {
        [SerializeReference] DialectValue fallback;
        [SerializeReference] DialectValueResolver resolver;
        [SerializeField] string sourcePortId;

        public DialectValueExpression(DialectValue fallback)
        {
            this.fallback = fallback?.Clone();
            resolver = null;
            sourcePortId = string.Empty;
        }

        public DialectValueExpression(DialectValueResolver resolver, string sourcePortId)
        {
            fallback = null;
            this.resolver = resolver;
            this.sourcePortId = sourcePortId ?? string.Empty;
        }

        public Type ValueType => resolver?.ValueType ?? DialectValueUtility.GetSystemType(fallback?.Type ?? DialectValueType.String);

        public object Resolve(DialectExecutionContext context) => Resolve<object>(context);

        public T Resolve<T>(DialectExecutionContext context)
        {
            var value = resolver != null ? resolver.Resolve<T>(context) : DialectValueUtility.Read<T>(fallback);
            context.TrackValue(sourcePortId, value);
            return value;
        }
    }
}
