using System.Collections.Generic;
using System.Reflection;
using Dialect.Blackboards;
using Dialect.Core;
using Dialect.Nodes;
using Dialect.Values;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Dialect.Tests.Editor
{
    public sealed class DialectDirectorSessionTests
    {
        readonly List<Object> created = new();
        readonly List<string> lines = new();
        readonly List<string> endings = new();
        DialectDirector director;

        [SetUp]
        public void SetUp()
        {
            director = Track(new GameObject("Dialect Session Test")).AddComponent<DialectDirector>();
            director.LinePresented += line => lines.Add(line.Text);
            director.SessionEnded += (session, reason) => endings.Add($"{session.Graph.GraphId}:{reason}");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var item in created) Object.DestroyImmediate(item);
            created.Clear();
            lines.Clear();
            endings.Clear();
        }

        [Test]
        public void PlayFromLinePresentedRunsTheNewGraph()
        {
            var second = LineGraph("second");
            director.LinePresented += line => { if (line.Text == "first") director.Play(second); };
            director.Play(LineGraph("first"));

            Assert.That(lines, Is.EqualTo(new[] { "first", "second" }));
            Assert.That(endings, Is.EqualTo(new[] { "first:Interrupted" }));
            Assert.That(director.Session.Graph, Is.SameAs(second));
            Assert.That(director.Session.State, Is.EqualTo(DialectPlaybackState.WaitingForAdvance));
            Assert.That(director.Advance(), Is.True);
            Assert.That(director.Session.TerminationReason, Is.EqualTo(DialectTerminationReason.Completed));
        }

        [Test]
        public void DisablingInsideLinePresentedKeepsTheSessionEnded()
        {
            var onDisable = typeof(DialectDirector).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            director.LinePresented += _ => onDisable.Invoke(director, null);
            director.Play(LineGraph("first"));

            Assert.That(director.IsRunning, Is.False);
            Assert.That(director.Session.State, Is.EqualTo(DialectPlaybackState.Ended));
            Assert.That(endings, Is.EqualTo(new[] { "first:DirectorDisabled" }));
        }

        [Test]
        public void PlayFromSessionFaultedRunsTheNewGraphAndEndsTheFaultedOne()
        {
            var second = LineGraph("second");
            director.SessionFaulted += (_, _) => director.Play(second);
            director.Play(Graph("broken", new StartRuntimeNode(99)));

            Assert.That(lines, Is.EqualTo(new[] { "second" }));
            Assert.That(endings, Is.EqualTo(new[] { "broken:ExecutionError" }));
            Assert.That(director.Session.Graph, Is.SameAs(second));
            Assert.That(director.Session.State, Is.EqualTo(DialectPlaybackState.WaitingForAdvance));
        }

        [Test]
        public void RestartingAnEndlessGraphFromItsOwnFaultStops()
        {
            var endless = Graph("endless", new StartRuntimeNode(0));
            var restarted = true;
            director.SessionFaulted += (_, _) => restarted = director.TryPlay(endless);
            director.Play(endless);

            Assert.That(restarted, Is.False);
            Assert.That(endings, Is.EqualTo(new[] { "endless:RunawayExecution" }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ChoosingClearsThePresentedChoices(bool insideCallback)
        {
            var graph = Graph("choice", Choice(1, 1), new WaitForResumeRuntimeNode(2), new EndRuntimeNode());
            if (insideCallback) director.ChoicesPresented += _ => director.Choose(0);
            director.Play(graph);
            if (!insideCallback) director.Choose(0);

            Assert.That(director.Session.State, Is.EqualTo(DialectPlaybackState.Suspended));
            Assert.That(director.Session.CurrentChoices, Is.Null);
        }

        [Test]
        public void ChoicesSharingATargetReportTheChosenOutput()
        {
            var graph = Track(ScriptableObject.CreateInstance<DialectRuntimeGraph>());
            graph.Configure("choice", 0, new List<RuntimeNode> { Choice(1, 1), new EndRuntimeNode() }, null, null,
                new List<DialectTransition> { new(0, 1, "choice-1", "end", 0), new(0, 1, "choice-2", "end", 1) },
                new List<string>());
            DialectTransition observed = default;
            director.Transitioned += (_, transition) => observed = transition;
            director.Play(graph);
            director.Choose(1);

            Assert.That(observed.OutputPortId, Is.EqualTo("choice-2"));
        }

        [Test]
        public void SessionsUseDifferentSeedsUnlessOneIsFixed()
        {
            const int sessions = 8;
            const int fixedSeed = 42;
            var graph = Graph("end", new EndRuntimeNode());
            var seeds = new HashSet<int>();
            for (var i = 0; i < sessions; i++)
            {
                director.Play(graph);
                seeds.Add(director.Session.RandomSeed);
            }
            Assert.That(seeds, Has.Count.GreaterThan(1));

            director.RandomSeed = fixedSeed;
            director.Play(graph);
            Assert.That(director.UseFixedSeed, Is.True);
            Assert.That(director.Session.RandomSeed, Is.EqualTo(fixedSeed));
        }

        [Test]
        public void WaitUntilTicksWithoutAllocatingAndContinuesWhenTrue()
        {
            const float frame = 1f / 60f;
            const int goal = 3;
            var count = new DialectVariableDefinition("count", "Count", new DialectIntValue(0));
            var condition = new DialectValueExpression(new CompareValueResolver(DialectCompareType.Integer,
                DialectComparisonOperator.GreaterOrEqual,
                new DialectValueExpression(new DialectVariableValueResolver(count.Id, DialectValueType.Integer), "count-port"),
                new DialectValueExpression(new DialectIntValue(goal))), "condition-port");
            var graph = Track(ScriptableObject.CreateInstance<DialectRuntimeGraph>());
            graph.Configure("wait", 0, new List<RuntimeNode> { new WaitUntilRuntimeNode(condition, 1), new EndRuntimeNode() },
                new List<DialectVariableDefinition> { count }, null, null, new List<string>());
            director.Play(graph);
            director.TickWait(frame, frame);

            Assert.That(() => director.TickWait(frame, frame), Is.Not.AllocatingGCMemory());
            Assert.That(director.Session.State, Is.EqualTo(DialectPlaybackState.Suspended));
            Assert.That(director.Session.ValuePreviews["condition-port"], Is.EqualTo("false"));

            director.Session.Variables.TrySet(count.Id, new DialectIntValue(goal));
            director.TickWait(frame, frame);
            Assert.That(director.Session.TerminationReason, Is.EqualTo(DialectTerminationReason.Completed));
            Assert.That(director.Session.ValuePreviews["count-port"], Is.EqualTo("3"));
        }

        [TestCase(WaitTimeMode.Scaled, 1f, 0f)]
        [TestCase(WaitTimeMode.Unscaled, 0f, 1f)]
        public void WaitCountsOnlyItsOwnClock(WaitTimeMode mode, float scaled, float unscaled)
        {
            var graph = Graph("wait", new WaitRuntimeNode(new DialectValueExpression(new DialectFloatValue(1f)), mode, 1),
                new EndRuntimeNode());
            director.Play(graph);
            director.TickWait(unscaled, scaled);
            Assert.That(director.Session.State, Is.EqualTo(DialectPlaybackState.Suspended));
            director.TickWait(scaled, unscaled);
            Assert.That(director.Session.State, Is.EqualTo(DialectPlaybackState.Ended));
        }

        [Test]
        public void OnlyATimedWaitReportsProgress()
        {
            var never = new DialectValueExpression(new DialectBoolValue(false));
            director.Play(Graph("wait", new WaitRuntimeNode(new DialectValueExpression(new DialectFloatValue(2f)), WaitTimeMode.Scaled, 1),
                new WaitUntilRuntimeNode(never, 2), new EndRuntimeNode()));
            Assert.That(director.Session.WaitProgress, Is.EqualTo(0f));

            director.TickWait(.5f, 0f);
            Assert.That(director.Session.WaitProgress, Is.EqualTo(.25f));
            Assert.That(() => director.TickWait(.5f, 0f), Is.Not.AllocatingGCMemory());
            Assert.That(director.Session.WaitProgress, Is.EqualTo(.5f));

            director.TickWait(1f, 0f);
            Assert.That(director.Session.CurrentNodeIndex, Is.EqualTo(1));
            Assert.That(director.Session.WaitProgress, Is.Null);
        }

        DialectRuntimeGraph LineGraph(string text) => Graph(text,
            new DialogueRuntimeNode(DialectText.Inline(string.Empty), DialectText.Inline(text), 1), new EndRuntimeNode());

        DialectRuntimeGraph Graph(string id, params RuntimeNode[] nodes)
        {
            var graph = Track(ScriptableObject.CreateInstance<DialectRuntimeGraph>());
            graph.Configure(id, 0, new List<RuntimeNode>(nodes), null, new List<string>());
            return graph;
        }

        T Track<T>(T item) where T : Object
        {
            created.Add(item);
            return item;
        }

        static ChoiceRuntimeNode Choice(params int[] targets)
        {
            var choices = new List<DialectChoiceDefinition>();
            foreach (var target in targets) choices.Add(new DialectChoiceDefinition(DialectText.Inline("Option"), target));
            return new ChoiceRuntimeNode(choices);
        }
    }
}
