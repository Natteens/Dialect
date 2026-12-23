using System;
using System.Collections.Generic;
using Dialect.Core;
using Unity.GraphToolkit.Editor.GraphVisualization;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace Dialect.Editor.RuntimeDebug
{
    [InitializeOnLoad]
    [NoAutoStaticsCleanup]
    static class DialectRuntimeDebug
    {
        const double RefreshInterval = .2d;
        const double ActivationTimeout = 1d;
        const float IdleWireOpacity = .42f;
        const float ActiveWireWidth = 5f;
        const float FullProgress = 100f;
        const float NodeMotionSpeed = 1.2f;
        const float WireMotionSpeed = 1.4f;
        const int MaxPreviewLength = 48;
        const string Ellipsis = "...";
        static readonly HashSet<DialectDirector> Directors = new();
        static readonly Dictionary<DialectSession, DebugState> States = new();
        static double nextRefresh;
        static bool updateSubscribed;

        sealed class DebugState : IDisposable
        {
            public DialectSession Session;
            public Context Context;
            public Hash128 ObservedActiveContextId;
            public bool HasObservedActiveContext;
            public bool WasObservedAsActive;
            public double ContextCreatedAt;
            public string RenderedNodeId;
            public DialectTransition? RenderedTransition;
            public int RenderedPreviewHash;
            public NodeReference TimedNode;
            public bool ShowsProgress;

            public void ForgetRendered()
            {
                ShowsProgress = false;
                RenderedNodeId = null;
                RenderedTransition = null;
                RenderedPreviewHash = 0;
            }

            public void Dispose()
            {
                if (Context != null && Context.IsValid)
                {
                    try { Context.ClearAllVisualization(); }
                    catch (ArgumentException) { }
                    finally { Context.Dispose(); }
                }
                Context = null;
                HasObservedActiveContext = false;
                WasObservedAsActive = false;
            }
        }

        static DialectRuntimeDebug()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            DialectDirector.EditorDirectorEnabled += OnDirectorEnabled;
            DialectDirector.EditorDirectorDisabled += OnDirectorDisabled;
            DialectProjectSettings.RuntimeDebugChanged += OnRuntimeDebugChanged;
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                foreach (var director in UnityEngine.Object.FindObjectsByType<DialectDirector>(FindObjectsInactive.Include)) Attach(director);
                ScheduleReplay();
            }
            else if (state == PlayModeStateChange.ExitingPlayMode) ClearAll();
        }

        static void OnDirectorEnabled(DialectDirector director)
        {
            if (!Application.isPlaying) return;
            Attach(director);
            Capture(director.Session);
        }

        static void OnDirectorDisabled(DialectDirector director)
        {
            if (director == null) return;
            Remove(director.Session);
            Detach(director);
        }

        static void Attach(DialectDirector director)
        {
            if (director == null || !Directors.Add(director)) return;
            director.SessionStarted += OnSessionStarted;
            director.NodeEntered += OnNodeEntered;
            director.Transitioned += OnTransitioned;
            director.ValueResolved += OnValueResolved;
            director.SessionEnded += OnSessionEnded;
            Capture(director.Session);
        }

        static void Detach(DialectDirector director)
        {
            if (director == null || !Directors.Remove(director)) return;
            director.SessionStarted -= OnSessionStarted;
            director.NodeEntered -= OnNodeEntered;
            director.Transitioned -= OnTransitioned;
            director.ValueResolved -= OnValueResolved;
            director.SessionEnded -= OnSessionEnded;
        }

        static void OnSessionStarted(DialectSession session) => Capture(session, true);
        static void OnNodeEntered(DialectSession session, RuntimeNode node) { Capture(session); Replay(session); }
        static void OnTransitioned(DialectSession session, DialectTransition transition) { Capture(session); Replay(session); }
        static void OnValueResolved(DialectSession session, DialectValuePreview preview) { Capture(session); Replay(session); }
        static void OnSessionEnded(DialectSession session, DialectTerminationReason reason) => Remove(session);

        static void OnRuntimeDebugChanged(bool enabled)
        {
            if (!enabled)
            {
                foreach (var state in States.Values)
                {
                    state.ForgetRendered();
                    if (state.Context != null && state.Context.IsValid) state.Context.ClearAllVisualization();
                }
                return;
            }
            ScheduleReplay();
        }

        static void Capture(DialectSession session, bool replaceGraphSession = false)
        {
            if (session?.Graph == null) return;
            if (replaceGraphSession)
            {
                var stale = new List<DialectSession>();
                foreach (var pair in States)
                    if (pair.Key != session && pair.Key.Graph == session.Graph) stale.Add(pair.Key);
                foreach (var oldSession in stale) Remove(oldSession);
            }
            if (!States.ContainsKey(session)) States.Add(session, new DebugState { Session = session });
            EnsureUpdateSubscription();
            ScheduleReplay();
        }

        static void ScheduleReplay()
        {
            EditorApplication.delayCall -= ReplayAll;
            EditorApplication.delayCall += ReplayAll;
        }

        static void ReplayAll()
        {
            foreach (var session in new List<DialectSession>(States.Keys)) Replay(session);
        }

        static void Replay(DialectSession session)
        {
            if (!DialectProjectSettings.instance.RuntimeDebugEnabled || session?.Graph == null || !States.TryGetValue(session, out var state)) return;
            if (!EnsureContext(state) || !state.Context.IsGraphLoaded) return;

            var nodeId = session.CurrentNodeId ?? string.Empty;
            var transition = session.LastTransition;
            var previewHash = PreviewHash(session.ValuePreviews);
            var showsProgress = session.WaitProgress.HasValue;
            if (state.RenderedNodeId == nodeId && Nullable.Equals(state.RenderedTransition, transition) &&
                state.RenderedPreviewHash == previewHash && state.ShowsProgress == showsProgress) return;

            try
            {
                var context = state.Context;
                context.NodeCustomizationEnabled = true;
                context.WireCustomizationEnabled = true;
                context.PortPreviewEnabled = true;
                context.ClearAllVisualization();
                state.ForgetRendered();

                foreach (var candidate in session.Graph.Transitions)
                {
                    if (!TryParse(candidate.OutputPortId, out var candidateOutput) ||
                        !TryParse(candidate.InputPortId, out var candidateInput)) continue;
                    var inactiveWire = context.GetWireReference(candidateOutput, candidateInput);
                    inactiveWire.Opacity = IdleWireOpacity;
                    inactiveWire.IsDashed = true;
                }

                if (TryParse(nodeId, out var parsedNode))
                {
                    var node = context.GetNodeReference(parsedNode);
                    if (showsProgress)
                    {
                        state.TimedNode = node;
                        state.ShowsProgress = true;
                        ShowProgress(state);
                    }
                    else context.Motion.Play(node, NodeMotionSpeed);
                }

                if (transition.HasValue && TryParse(transition.Value.OutputPortId, out var output) &&
                    TryParse(transition.Value.InputPortId, out var input))
                {
                    var wire = context.GetWireReference(output, input);
                    wire.ClearCustomization();
                    wire.Opacity = 1f;
                    wire.WidthOverride = ActiveWireWidth;
                    wire.IsDashed = false;
                    context.Motion.Play(wire, WireMotionSpeed);
                }

                foreach (var preview in session.ValuePreviews)
                    if (TryParse(preview.Key, out var portId)) context.GetPortReference(portId).SetPreview(Truncate(preview.Value));

                state.RenderedNodeId = nodeId;
                state.RenderedTransition = transition;
                state.RenderedPreviewHash = previewHash;
            }
            catch (Exception exception) when (exception is ArgumentException or ObjectDisposedException)
            {
                ResetContext(state);
            }
        }

        static void ShowProgress(DebugState state)
        {
            if (state.ShowsProgress && state.Context is { IsValid: true, IsGraphLoaded: true } && state.Session.WaitProgress is { } progress)
                state.TimedNode.FillAmount = progress * FullProgress;
        }

        static bool EnsureContext(DebugState state)
        {
            if (!TryParse(state.Session.Graph.GraphId, out var graphId)) return false;
            Context active;
            try { active = Registry.GetActiveContext(graphId); }
            catch (ArgumentException) { return false; }
            var activeId = active?.VisualizationContextID ?? default;

            if (state.Context != null && state.Context.IsValid)
            {
                if (ReferenceEquals(active, state.Context))
                {
                    state.WasObservedAsActive = true;
                    state.ObservedActiveContextId = activeId;
                    return true;
                }
                if (!WasReplacedInRegistry(state, activeId) && !WasDroppedBeforeActivation(state, active)) return true;
                ResetContext(state);
            }

            try { state.Context = Registry.CreateVisualizationContext(graphId); }
            catch (ArgumentException) { return false; }
            state.ObservedActiveContextId = activeId;
            state.HasObservedActiveContext = true;
            state.WasObservedAsActive = false;
            state.ContextCreatedAt = EditorApplication.timeSinceStartup;
            state.ForgetRendered();
            return state.Context != null && state.Context.IsValid;
        }

        static bool WasReplacedInRegistry(DebugState state, Hash128 activeId) =>
            state.HasObservedActiveContext && activeId != state.ObservedActiveContextId;

        static bool WasDroppedBeforeActivation(DebugState state, Context active) =>
            active == null && !state.WasObservedAsActive && state.Context.IsGraphLoaded &&
            EditorApplication.timeSinceStartup - state.ContextCreatedAt >= ActivationTimeout;

        static void ResetContext(DebugState state)
        {
            if (state.Context != null && state.Context.IsValid) state.Context.Dispose();
            state.Context = null;
            state.HasObservedActiveContext = false;
            state.WasObservedAsActive = false;
            state.ForgetRendered();
        }

        static void OnEditorUpdate()
        {
            if (States.Count == 0)
            {
                EditorApplication.update -= OnEditorUpdate;
                updateSubscribed = false;
                return;
            }
            foreach (var state in States.Values) ShowProgress(state);
            if (EditorApplication.timeSinceStartup < nextRefresh) return;
            nextRefresh = EditorApplication.timeSinceStartup + RefreshInterval;
            ReplayAll();
        }

        static void EnsureUpdateSubscription()
        {
            if (updateSubscribed) return;
            updateSubscribed = true;
            EditorApplication.update += OnEditorUpdate;
        }

        static int PreviewHash(IReadOnlyDictionary<string, string> previews)
        {
            unchecked
            {
                var hash = 17;
                foreach (var pair in previews) hash = hash * 31 + pair.Key.GetHashCode() * 7 + (pair.Value?.GetHashCode() ?? 0);
                return hash;
            }
        }

        static string Truncate(string value)
        {
            value ??= string.Empty;
            value = value.Replace('\r', ' ').Replace('\n', ' ');
            return value.Length <= MaxPreviewLength ? value : value.Substring(0, MaxPreviewLength - Ellipsis.Length) + Ellipsis;
        }

        static bool TryParse(string value, out Hash128 result)
        {
            try { result = Hash128.Parse(value); return result.isValid; }
            catch { result = default; return false; }
        }

        static void Remove(DialectSession session)
        {
            if (session == null || !States.Remove(session, out var state)) return;
            state.Dispose();
        }

        static void ClearAll()
        {
            EditorApplication.delayCall -= ReplayAll;
            EditorApplication.update -= OnEditorUpdate;
            updateSubscribed = false;
            foreach (var state in States.Values) state.Dispose();
            States.Clear();
            foreach (var director in new List<DialectDirector>(Directors)) Detach(director);
        }
    }
}
