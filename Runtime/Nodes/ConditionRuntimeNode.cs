using System;
using Dialect.Conditions;
using Dialect.Core;
using Dialect.Executors;
using UnityEngine;

namespace Dialect.Nodes
{
    [Serializable]
    public sealed class ConditionRuntimeNode : RuntimeNode
    {
        const int TrueOutput = 0;
        const int FalseOutput = 1;

        [SerializeField] DialectCondition condition;
        [SerializeField] int whenTrue = -1;
        [SerializeField] int whenFalse = -1;

        public ConditionRuntimeNode(DialectCondition condition, int whenTrue, int whenFalse)
        {
            this.condition = condition;
            this.whenTrue = whenTrue;
            this.whenFalse = whenFalse;
        }

        public override DialectExecutionResult Execute(DialectExecutionContext context) =>
            condition != null && condition.Evaluate(context)
                ? DialectExecutionResult.ContinueTo(whenTrue, TrueOutput)
                : DialectExecutionResult.ContinueTo(whenFalse, FalseOutput);
    }
}
