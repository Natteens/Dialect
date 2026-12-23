using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Dialect.Blackboards;
using UnityEngine;

namespace Dialect.Core
{
    public enum DialectPlaybackState
    {
        Idle,
        Running,
        WaitingForAdvance,
        WaitingForChoice,
        Suspended,
        Ended,
        Faulted
    }

    public enum DialectTerminationReason
    {
        Completed,
        Stopped,
        Interrupted,
        DirectorDisabled,
        InvalidGraph,
        ExecutionError,
        RunawayExecution
    }

    public sealed class DialectSession
    {
        readonly System.Random random;
        readonly Dictionary<string, string> valuePreviews = new();
        readonly Dictionary<string, object> trackedValues = new();

        internal DialectSession(DialectRuntimeGraph graph, DialectVariableStore variables, object userData, int randomSeed)
        {
            Graph = graph;
            Variables = variables;
            UserData = userData;
            CurrentNodeIndex = graph.EntryNodeIndex;
            State = DialectPlaybackState.Running;
            RandomSeed = randomSeed;
            random = new System.Random(randomSeed);
        }

        public DialectRuntimeGraph Graph { get; }
        public DialectVariableStore Variables { get; }
        public object UserData { get; }
        public int CurrentNodeIndex { get; internal set; }
        public string CurrentNodeId { get; internal set; }
        public DialectPlaybackState State { get; internal set; }
        public DialectTerminationReason? TerminationReason { get; internal set; }
        public DialectLine CurrentLine { get; internal set; }
        public DialectChoiceSet CurrentChoices { get; internal set; }
        public DialectTransition? LastTransition { get; internal set; }
        public IReadOnlyDictionary<string, string> ValuePreviews => valuePreviews;
        public int RandomSeed { get; }
        internal int PendingTarget { get; set; } = -1;
        internal DialectSuspensionKind SuspensionKind { get; set; }
        internal int SuspendedFrame { get; set; }
        internal float WaitDuration { get; set; }
        internal float WaitRemaining { get; set; }
        internal float? WaitProgress => SuspensionKind == DialectSuspensionKind.Automatic && WaitDuration > 0f
            ? Mathf.Clamp01(1f - WaitRemaining / WaitDuration)
            : null;
        internal int NextRandom(int maximum) => random.Next(maximum);

        internal bool TrackValue<T>(string portId, T value, out string preview)
        {
            preview = null;
            if (string.IsNullOrEmpty(portId)) return false;
            if (trackedValues.TryGetValue(portId, out var stored) && stored is StrongBox<T> tracked)
            {
                if (EqualityComparer<T>.Default.Equals(tracked.Value, value)) return false;
                tracked.Value = value;
            }
            else trackedValues[portId] = new StrongBox<T>(value);

            preview = FormatPreview(value);
            if (valuePreviews.TryGetValue(portId, out var current) && current == preview) return false;
            valuePreviews[portId] = preview;
            return true;
        }

        static string FormatPreview(object value) => value switch
        {
            null => "null",
            bool boolean => boolean ? "true" : "false",
            UnityEngine.Object asset => asset != null ? asset.name : "None",
            _ => value.ToString()
        };
    }
}
