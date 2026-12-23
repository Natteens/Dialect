using System;
using Dialect.Core;
using Dialect.Executors;
using Dialect.Values;
using UnityEngine;

namespace Dialect.Nodes
{
    public enum WaitTimeMode { Scaled, Unscaled }

    [Serializable]
    public sealed class WaitRuntimeNode : RuntimeNode
    {
        [SerializeField] DialectValueExpression duration;
        [SerializeField] WaitTimeMode timeMode;
        [SerializeField] int next = -1;

        public WaitRuntimeNode(DialectValueExpression duration, WaitTimeMode timeMode, int next)
        {
            this.duration = duration;
            this.timeMode = timeMode;
            this.next = next;
        }

        public override DialectExecutionResult Execute(DialectExecutionContext context)
        {
            var seconds = duration.Resolve<float>(context);
            if (!float.IsFinite(seconds)) throw new InvalidOperationException("Wait Duration must be a finite number.");
            if (timeMode is not WaitTimeMode.Scaled and not WaitTimeMode.Unscaled)
                throw new InvalidOperationException("Wait Time Mode is invalid.");
            if (seconds <= 0f) return DialectExecutionResult.ContinueTo(next);
            context.Session.WaitDuration = seconds;
            context.Session.WaitRemaining = seconds;
            return DialectExecutionResult.SuspendAutomaticallyTo(next);
        }

        internal override bool IsWaitOver(DialectExecutionContext context, float deltaTime, float unscaledDeltaTime)
        {
            context.Session.WaitRemaining -= timeMode == WaitTimeMode.Scaled ? deltaTime : unscaledDeltaTime;
            return context.Session.WaitRemaining <= 0f;
        }
    }
}
