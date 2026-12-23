using System.Text.RegularExpressions;
using Dialect.Blackboards;
using Dialect.Editor.Nodes;
using Unity.GraphToolkit.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Localization;
using UnityEngine.UIElements;

namespace Dialect.Editor.Views
{
    [NoAutoStaticsCleanup]
    sealed class DialectTextPreview : VisualElement
    {
        const int MaxLength = 180;
        const string Ellipsis = "…";
        const string EmptyClass = "dialect-preview__text--empty";
        const string WiredBadge = "Wired";
        static readonly Regex LineBreak = new(@"<br\s*/?>", RegexOptions.IgnoreCase);
        static readonly Regex RichTextTag = new(@"</?[a-z][^<>]*>|</?#[0-9a-f]*>", RegexOptions.IgnoreCase);

        readonly Label text = new() { enableRichText = false };
        readonly Label badge = new();
        readonly string placeholder;

        public DialectTextPreview(string placeholder)
        {
            this.placeholder = placeholder;
            AddToClassList("dialect-preview__row");
            text.AddToClassList("dialect-preview__text");
            badge.AddToClassList("dialect-preview__badge");
            Add(text);
            Add(badge);
        }

        public bool IsEmpty { get; private set; }

        public void Show(IPort port)
        {
            var value = StripTags(Read(port, out var source));
            IsEmpty = string.IsNullOrWhiteSpace(value);
            text.text = IsEmpty ? placeholder : Shorten(value);
            text.tooltip = value;
            text.EnableInClassList(EmptyClass, IsEmpty);
            badge.text = source;
        }

        internal static string StripTags(string value) =>
            string.IsNullOrEmpty(value) ? string.Empty : RichTextTag.Replace(LineBreak.Replace(value, "\n"), string.Empty).Trim();

        static string Shorten(string value) =>
            value.Length <= MaxLength ? value : value.Substring(0, MaxLength).TrimEnd() + Ellipsis;

        static string Read(IPort port, out string source)
        {
            if (port.IsConnected)
            {
                source = WiredBadge;
                return Describe(port.FirstConnectedPort?.GetNode());
            }
            port.TryGetValue(out DialectText value);
            source = value.Source.ToString();
            return Resolve(value);
        }

        static string Describe(INode node)
        {
            switch (node)
            {
                case IVariableNode variable: return variable.Variable?.Name;
                case SharedVariableNode shared: return shared.VariableName;
                case IConstantNode constant:
                    constant.TryGetValue(out object value);
                    return Resolve(value);
                default: return node?.Title;
            }
        }

        static string Resolve(object value) => value switch
        {
            DialectText { Source: DialectTextSource.Localized } text => DialectTextLocalizer.Read(text.LocalizedValue),
            DialectText text => text.InlineValue,
            LocalizedString localized => DialectTextLocalizer.Read(localized),
            _ => value as string
        };
    }
}
