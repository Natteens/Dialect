using System;
using Dialect.Core;
using Dialect.Executors;
using Dialect.Values;
using UnityEngine;

namespace Dialect.Nodes
{
    [Serializable]
    public sealed class BranchRuntimeNode : RuntimeNode
    {
        const int TrueOutput = 0;
        const int FalseOutput = 1;

        [SerializeField] DialectValueExpression condition;
        [SerializeField] int whenTrue = -1;
        [SerializeField] int whenFalse = -1;

        public BranchRuntimeNode(DialectValueExpression condition, int whenTrue, int whenFalse)
        {
            this.condition = condition;
            this.whenTrue = whenTrue;
            this.whenFalse = whenFalse;
        }

        public override DialectExecutionResult Execute(DialectExecutionContext context) =>
            condition.Resolve(context) is true
                ? DialectExecutionResult.ContinueTo(whenTrue, TrueOutput)
                : DialectExecutionResult.ContinueTo(whenFalse, FalseOutput);
    }
}
