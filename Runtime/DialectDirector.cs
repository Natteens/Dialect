using System;
using System.Collections.Generic;
using Dialect.Blackboards;
using Dialect.Core;
using Dialect.Executors;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace Dialect
{
    [AddComponentMenu("Dialect/Dialect Director")]
    [NoAutoStaticsCleanup]
    public sealed class DialectDirector : MonoBehaviour
    {
        [SerializeField] DialectRuntimeGraph defaultGraph;
        [SerializeField, Min(1)] int maxAutomaticSteps = 1024;
        [SerializeField] bool useFixedSeed;
        [SerializeField] int randomSeed;

        DialectExecutionContext context;
        bool isPumping;
        bool stepLimitReached;
        bool dispatchingLine;
        bool dispatchingChoices;
        PendingCommand pendingCommand;
        int pendingChoice;

        enum PendingCommand { None, Advance, Choice, Stop }

        public DialectRuntimeGraph DefaultGraph { get => defaultGraph; set => defaultGraph = value; }
        public bool UseFixedSeed { get => useFixedSeed; set => useFixedSeed = value; }

        public int RandomSeed
        {
            get => randomSeed;
            set
            {
                randomSeed = value;
                useFixedSeed = true;
            }
        }

        public DialectSession Session => context?.Session;
        public bool IsRunning => Session != null && Session.State is DialectPlaybackState.Running
            or DialectPlaybackState.WaitingForAdvance or DialectPlaybackState.WaitingForChoice
            or DialectPlaybackState.Suspended;

        bool IsWaiting => Session is
            { State: DialectPlaybackState.Suspended, SuspensionKind: DialectSuspensionKind.Automatic };

        public event Action<DialectLine> LinePresented;
        public event Action<DialectChoiceSet> ChoicesPresented;
        public event Action<DialectSession> SessionStarted;
        public event Action<DialectSession, DialectTerminationReason> SessionEnded;
        public event Action<DialectSession, string> SessionFaulted;
        public event Action<DialectSession, RuntimeNode> NodeEntered;
        public event Action<DialectSession, DialectTransition> Transitioned;
        public event Action<DialectSession, DialectValuePreview> ValueResolved;

#if UNITY_EDITOR
        internal static event Action<DialectDirector> EditorDirectorEnabled;
        internal static event Action<DialectDirector> EditorDirectorDisabled;
#endif

        void OnEnable()
        {
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
#if UNITY_EDITOR
            EditorDirectorEnabled?.Invoke(this);
#endif
        }

        void OnDisable()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            if (IsRunning) Terminate(DialectTerminationReason.DirectorDisabled);
#if UNITY_EDITOR
            EditorDirectorDisabled?.Invoke(this);
#endif
        }

        void Update()
        {
            if (IsWaiting && Session.SuspendedFrame != Time.frameCount)
                TickWait(Time.deltaTime, Time.unscaledDeltaTime);
        }

        public void Play() => Play(defaultGraph, null);
        public void Play(DialectRuntimeGraph graph) => Play(graph, null);
        public void Play(DialectRuntimeGraph graph, object userData) => Play(graph, userData, null);

        public void Play(DialectRuntimeGraph graph, object userData,
            IReadOnlyDictionary<string, DialectValue> overrides)
        {
            if (TryPlay(graph, userData, overrides)) return;
            var details = graph == null ? "The graph is null." : string.Join(" ", graph.Diagnostics);
            throw new InvalidOperationException($"Dialect could not start the requested graph. {details}".TrimEnd());
        }

        public bool TryPlay(DialectRuntimeGraph graph) => TryPlay(graph, null);

        public bool TryPlay(DialectRuntimeGraph graph, object userData) => TryPlay(graph, userData, null);

        public bool TryPlay(DialectRuntimeGraph graph, object userData,
            IReadOnlyDictionary<string, DialectValue> overrides)
        {
            if (stepLimitReached) return false;
            if (graph == null || !graph.IsValid || !graph.TryGetNode(graph.EntryNodeIndex, out _)) return false;
            DialectVariableStore variables;
            try { variables = new DialectVariableStore(graph.LocalVariables, graph.Blackboards); }
            catch (InvalidOperationException) { return false; }
            if (overrides != null)
                foreach (var pair in overrides)
                    if (!variables.TrySet(pair.Key, pair.Value)) return false;

            if (IsRunning)
            {
                Terminate(DialectTerminationReason.Interrupted);
                if (IsRunning) return false;
            }

            pendingCommand = PendingCommand.None;
            dispatchingLine = false;
            dispatchingChoices = false;
            var seed = useFixedSeed ? randomSeed : Guid.NewGuid().GetHashCode();
            context = new DialectExecutionContext(this, new DialectSession(graph, variables, userData, seed));
            SessionStarted?.Invoke(Session);
            Pump();
            return true;
        }

        public bool Advance()
        {
            if (isPumping)
            {
                if (!dispatchingLine) return false;
                pendingCommand = PendingCommand.Advance;
                return true;
            }
            if (Session?.State != DialectPlaybackState.WaitingForAdvance) return false;
            MoveTo(Session.PendingTarget);
            Pump();
            return true;
        }

        public bool Choose(int index)
        {
            if (Session?.CurrentChoices == null || index < 0 || index >= Session.CurrentChoices.Count) return false;
            if (isPumping)
            {
                if (!dispatchingChoices) return false;
                pendingCommand = PendingCommand.Choice;
                pendingChoice = index;
                return true;
            }
            if (Session.State != DialectPlaybackState.WaitingForChoice) return false;
            MoveToChoice(index);
            Pump();
            return true;
        }

        public void Stop()
        {
            if (!IsRunning) return;
            if (isPumping) { pendingCommand = PendingCommand.Stop; return; }
            Terminate(DialectTerminationReason.Stopped);
        }

        public bool Resume()
        {
            if (Session?.State != DialectPlaybackState.Suspended || IsWaiting) return false;
            if (Session.PendingTarget >= 0) MoveTo(Session.PendingTarget);
            else
            {
                Session.SuspensionKind = DialectSuspensionKind.None;
                Session.State = DialectPlaybackState.Running;
            }
            Pump();
            return true;
        }

        internal void PresentLine(DialectSession session, DialectLine line)
        {
            if (!IsActive(session)) return;
            session.CurrentLine = line;
            session.CurrentChoices = null;
            dispatchingLine = true;
            try { LinePresented?.Invoke(line); }
            finally { dispatchingLine = false; }
        }

        internal void PresentChoices(DialectSession session, DialectChoiceSet choices)
        {
            if (!IsActive(session)) return;
            session.CurrentChoices = choices;
            session.CurrentLine = default;
            dispatchingChoices = true;
            try { ChoicesPresented?.Invoke(choices); }
            finally { dispatchingChoices = false; }
        }

        internal void ReportValue(DialectSession session, DialectValuePreview preview) =>
            ValueResolved?.Invoke(session, preview);

        internal void TickWait(float deltaTime, float unscaledDeltaTime)
        {
            var session = Session;
            if (!IsWaiting || !session.Graph.TryGetNode(session.CurrentNodeIndex, out var node)) return;
            bool isOver;
            try { isOver = node.IsWaitOver(context, deltaTime, unscaledDeltaTime); }
            catch (Exception exception) { FaultFrom(session, exception); return; }
            if (!isOver || !IsActive(session)) return;
            MoveTo(session.PendingTarget);
            Pump();
        }

        void Pump()
        {
            if (isPumping) return;
            isPumping = true;
            try
            {
                var steps = 0;
                while (Session.State == DialectPlaybackState.Running)
                {
                    if (++steps > maxAutomaticSteps)
                    {
                        stepLimitReached = true;
                        Fault("Automatic execution exceeded the configured step limit.", DialectTerminationReason.RunawayExecution);
                        break;
                    }
                    Step(context);
                    ApplyPendingCommand();
                }
            }
            finally
            {
                isPumping = false;
                stepLimitReached = false;
            }
        }

        void Step(DialectExecutionContext step)
        {
            var session = step.Session;
            if (!session.Graph.TryGetNode(session.CurrentNodeIndex, out var node))
            { Fault($"Node index {session.CurrentNodeIndex} is invalid.", DialectTerminationReason.ExecutionError); return; }

            session.CurrentNodeId = node.AuthoringId;
            NodeEntered?.Invoke(session, node);
            if (!IsActive(session)) return;

            DialectExecutionResult result;
            try { result = node.Execute(step); }
            catch (Exception exception) { FaultFrom(session, exception); return; }
            if (IsActive(session)) Apply(result);
        }

        void Apply(DialectExecutionResult result)
        {
            switch (result.Kind)
            {
                case DialectExecutionKind.Continue: MoveTo(result.TargetNodeIndex, result.OutputIndex); break;
                case DialectExecutionKind.WaitForAdvance:
                    Session.PendingTarget = result.TargetNodeIndex;
                    Session.State = DialectPlaybackState.WaitingForAdvance;
                    break;
                case DialectExecutionKind.AwaitChoice: Session.State = DialectPlaybackState.WaitingForChoice; break;
                case DialectExecutionKind.Suspended:
                    Session.PendingTarget = result.TargetNodeIndex;
                    Session.SuspensionKind = result.SuspensionKind;
                    Session.SuspendedFrame = Time.frameCount;
                    Session.State = DialectPlaybackState.Suspended;
                    break;
                case DialectExecutionKind.End: Terminate(DialectTerminationReason.Completed); break;
            }
        }

        void ApplyPendingCommand()
        {
            while (pendingCommand != PendingCommand.None)
            {
                var command = pendingCommand;
                pendingCommand = PendingCommand.None;
                switch (command)
                {
                    case PendingCommand.Stop when IsRunning:
                        Terminate(DialectTerminationReason.Stopped);
                        break;
                    case PendingCommand.Advance when Session.State == DialectPlaybackState.WaitingForAdvance:
                        MoveTo(Session.PendingTarget);
                        break;
                    case PendingCommand.Choice when Session.State == DialectPlaybackState.WaitingForChoice:
                        MoveToChoice(pendingChoice);
                        break;
                }
            }
        }

        void OnLocaleChanged(Locale locale)
        {
            if (IsRunning && Session.Graph.TryGetNode(Session.CurrentNodeIndex, out var node))
                node.RefreshPresentation(context);
        }

        void MoveToChoice(int index) => MoveTo(Session.CurrentChoices.Choices[index].TargetNodeIndex, index);

        void MoveTo(int target, int outputIndex = DialectTransition.AnyOutput)
        {
            var session = Session;
            var from = session.CurrentNodeIndex;
            session.CurrentNodeIndex = target;
            session.CurrentChoices = null;
            session.PendingTarget = -1;
            session.WaitDuration = 0f;
            session.SuspensionKind = DialectSuspensionKind.None;
            session.State = DialectPlaybackState.Running;
            if (!session.Graph.TryGetTransition(from, target, outputIndex, out var transition)) return;
            session.LastTransition = transition;
            Transitioned?.Invoke(session, transition);
        }

        bool IsActive(DialectSession session) => ReferenceEquals(Session, session) && IsRunning;

        void FaultFrom(DialectSession session, Exception exception)
        {
            if (IsActive(session)) Fault(exception.Message, DialectTerminationReason.ExecutionError);
            else Debug.LogException(exception, this);
        }

        void Fault(string message, DialectTerminationReason reason)
        {
            var session = Session;
            session.State = DialectPlaybackState.Faulted;
            session.TerminationReason = reason;
            SessionFaulted?.Invoke(session, message);
            SessionEnded?.Invoke(session, reason);
        }

        void Terminate(DialectTerminationReason reason)
        {
            var session = Session;
            session.State = DialectPlaybackState.Ended;
            session.TerminationReason = reason;
            session.CurrentLine = default;
            session.CurrentChoices = null;
            session.PendingTarget = -1;
            session.SuspensionKind = DialectSuspensionKind.None;
            SessionEnded?.Invoke(session, reason);
        }
    }
}
