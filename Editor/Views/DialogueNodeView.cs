using System.Collections.Generic;
using Dialect.Editor.Nodes;
using Unity.GraphToolkit.Editor;
using UnityEngine.UIElements;

namespace Dialect.Editor.Views
{
    sealed class DialogueNodeView : DialectNodeView<DialogueNode>
    {
        readonly DialectTextPreview speaker = new(string.Empty);
        readonly DialectTextPreview line = new("No line yet");

        protected override IEnumerable<IPort> TextPorts
        {
            get
            {
                yield return Node.GetInputPortByName(DialogueNode.SpeakerPort);
                yield return Node.GetInputPortByName(DialogueNode.TextPort);
            }
        }

        protected override void Build(VisualElement content, VisualElement actions)
        {
            speaker.AddToClassList("dialect-preview__speaker");
            line.AddToClassList("dialect-preview__line");
            content.Add(speaker);
            content.Add(line);
        }

        protected override void Refresh()
        {
            speaker.Show(Node.GetInputPortByName(DialogueNode.SpeakerPort));
            speaker.EnableInClassList(HiddenClass, speaker.IsEmpty);
            line.Show(Node.GetInputPortByName(DialogueNode.TextPort));
        }
    }
}
