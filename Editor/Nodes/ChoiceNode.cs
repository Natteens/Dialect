using System;
using System.Collections.Generic;
using Dialect.Blackboards;
using Dialect.Core;
using Dialect.Nodes;
using Unity.GraphToolkit.Editor;

namespace Dialect.Editor.Nodes
{
    [Serializable, Node("Dialogue", DialectNodeAssets.Icons + "signpost.png", "Choice", DialectNodeAssets.Stylesheet)]
    public sealed class ChoiceNode : DialectNode, IDialectNodeCompiler
    {
        public const string CountOption = "choiceCount";
        const string Prefix = "choice";

        protected override void OnDefineOptions(IOptionDefinitionContext context) =>
            context.AddOption<DialectPortCount>(CountOption).WithDisplayName("Choices")
                .WithTooltip("Add, remove and reorder choices directly on the node.")
                .WithDefaultValue(DialectPortCount.Default).ShowInInspectorOnly();

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            DefaultColor = new UnityEngine.Color(.84f, .48f, .18f);
            Subtitle = "Player choice";
            AddFlowInput(context);
            var position = 0;
            foreach (var port in Choices.Ports)
            {
                var label = Label(position++);
                AddValueInput<DialectText>(context, TextName(port), label, "Inline or Localized choice text; a wire overrides the default.");
                AddFlowOutput(context, TargetName(port), label);
            }
        }

        public RuntimeNode Compile(DialectNodeCompilationContext context)
        {
            var choices = new List<DialectChoiceDefinition>();
            foreach (var port in Choices.Ports)
                choices.Add(new DialectChoiceDefinition(context.ReadRequiredText(TextName(port), Label(choices.Count)), context.Target(TargetName(port))));
            return new ChoiceRuntimeNode(choices);
        }

        public void Validate(DialectNodeValidationContext context)
        {
            if (!context.IsStrict) return;
            var position = 0;
            foreach (var port in Choices.Ports)
            {
                var label = Label(position++);
                context.ValidateText(TextName(port), label);
                if (!context.IsConnected(TargetName(port))) context.Error($"Connect {label}.");
            }
        }

        public bool PausesFlow => true;

        internal DialectPortCount Choices
        {
            get
            {
                var value = DialectPortCount.Default;
                GetNodeOptionByName(CountOption)?.TryGetValue(out value);
                return value;
            }
        }

        internal void ChangeChoices(string undoName, DialectPortCount choices)
        {
            Graph.UndoBeginRecordGraph(undoName, this);
            GetNodeOptionByName(CountOption).TrySetValue(choices);
            Graph.UndoEndRecordGraph();
        }

        public static string TextName(int port) => $"{Prefix}{port}Text";
        public static string TargetName(int port) => $"{Prefix}{port}Target";
        static string Label(int position) => $"Choice {position + 1}";
    }
}
