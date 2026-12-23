using System;
using Dialect.Executors;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Dialect.Values
{
    public enum DialectCompareType { String, Boolean, Integer, Float, Object }
    public enum DialectComparisonOperator { Equal, NotEqual, Less, LessOrEqual, Greater, GreaterOrEqual }

    [Serializable]
    [NoAutoStaticsCleanup]
    public sealed class CompareValueResolver : DialectValueResolver
    {
        static readonly object True = true;
        static readonly object False = false;

        [SerializeField] DialectCompareType comparisonType;
        [SerializeField] DialectComparisonOperator comparisonOperator;
        [SerializeField] DialectValueExpression left;
        [SerializeField] DialectValueExpression right;

        public CompareValueResolver(DialectCompareType comparisonType, DialectComparisonOperator comparisonOperator,
            DialectValueExpression left, DialectValueExpression right)
        {
            this.comparisonType = comparisonType;
            this.comparisonOperator = comparisonOperator;
            this.left = left;
            this.right = right;
        }

        public override Type ValueType => typeof(bool);

        public override object Resolve(DialectExecutionContext context) => Evaluate(context) ? True : False;

        bool Evaluate(DialectExecutionContext context)
        {
            if (!IsSupported(comparisonType, comparisonOperator))
                throw new InvalidOperationException("Compare contains an unsupported operator for its selected type.");
            return comparisonType switch
            {
                DialectCompareType.String => CompareEquality(string.Equals(
                    left.Resolve<string>(context), right.Resolve<string>(context), StringComparison.Ordinal)),
                DialectCompareType.Boolean => CompareEquality(left.Resolve<bool>(context) == right.Resolve<bool>(context)),
                DialectCompareType.Integer => Compare(left.Resolve<int>(context), right.Resolve<int>(context)),
                DialectCompareType.Float => Compare(left.Resolve<float>(context), right.Resolve<float>(context)),
                DialectCompareType.Object => CompareEquality(
                    left.Resolve<UnityEngine.Object>(context) == right.Resolve<UnityEngine.Object>(context)),
                _ => throw new InvalidOperationException("Compare contains an invalid type.")
            };
        }

        bool CompareEquality(bool equal) => comparisonOperator == DialectComparisonOperator.Equal ? equal : !equal;

        bool Compare(int a, int b) => comparisonOperator switch
        {
            DialectComparisonOperator.Equal => a == b,
            DialectComparisonOperator.NotEqual => a != b,
            DialectComparisonOperator.Less => a < b,
            DialectComparisonOperator.LessOrEqual => a <= b,
            DialectComparisonOperator.Greater => a > b,
            DialectComparisonOperator.GreaterOrEqual => a >= b,
            _ => false
        };

        bool Compare(float a, float b) => comparisonOperator switch
        {
            DialectComparisonOperator.Equal => a == b,
            DialectComparisonOperator.NotEqual => a != b,
            DialectComparisonOperator.Less => a < b,
            DialectComparisonOperator.LessOrEqual => a <= b,
            DialectComparisonOperator.Greater => a > b,
            DialectComparisonOperator.GreaterOrEqual => a >= b,
            _ => false
        };

        public static bool IsSupported(DialectCompareType type, DialectComparisonOperator comparisonOperator) =>
            type is DialectCompareType.Integer or DialectCompareType.Float ||
            comparisonOperator is DialectComparisonOperator.Equal or DialectComparisonOperator.NotEqual;

        public static DialectComparisonOperator Normalize(DialectCompareType type,
            DialectComparisonOperator comparisonOperator) =>
            IsSupported(type, comparisonOperator) ? comparisonOperator : DialectComparisonOperator.Equal;
    }
}
