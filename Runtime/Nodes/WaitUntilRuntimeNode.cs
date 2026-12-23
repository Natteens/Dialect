using System;
using Dialect.Core;
using Dialect.Executors;
using Dialect.Values;
using UnityEngine;

namespace Dialect.Nodes
{
    [Serializable]
    public sealed class WaitUntilRuntimeNode : RuntimeNode
    {
        [SerializeField] DialectValueExpression condition;
        [SerializeField] int next = -1;

        public WaitUntilRuntimeNode(DialectValueExpression condition, int next)
        {
            this.condition = condition;
            this.next = next;
        }

        public override DialectExecutionResult Execute(DialectExecutionContext context) =>
            condition.Resolve<bool>(context)
                ? DialectExecutionResult.ContinueTo(next)
                : DialectExecutionResult.SuspendAutomaticallyTo(next);

        internal override bool IsWaitOver(DialectExecutionContext context, float deltaTime, float unscaledDeltaTime) =>
            condition.Resolve<bool>(context);
    }
}
