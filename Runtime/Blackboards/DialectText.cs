using System;
using UnityEngine;
using UnityEngine.Localization;

namespace Dialect.Blackboards
{
    public enum DialectTextSource { Inline, Localized }

    [Serializable]
    public struct DialectText
    {
        [SerializeField] DialectTextSource source;
        [SerializeField] string inlineText;
        [SerializeField] LocalizedString localizedText;

        public DialectTextSource Source => source;
        public string InlineValue => inlineText;
        public LocalizedString LocalizedValue => localizedText;
        public bool IsEmpty => IsLocalized ? localizedText == null || localizedText.IsEmpty : string.IsNullOrEmpty(inlineText);
        internal bool HasSupportedSource => source is DialectTextSource.Inline or DialectTextSource.Localized;
        bool IsLocalized => source == DialectTextSource.Localized;

        public static DialectText Inline(string value) => new() { source = DialectTextSource.Inline, inlineText = value };
        public static DialectText Localized(LocalizedString value) => new() { source = DialectTextSource.Localized, localizedText = value };

        public string Resolve() => IsLocalized ? ResolveLocalized(localizedText) : inlineText ?? string.Empty;

        internal DialectValue ToValue() => IsLocalized
            ? new DialectLocalizedStringValue(localizedText)
            : new DialectStringValue(inlineText ?? string.Empty);

        internal static string ResolveLocalized(LocalizedString value) =>
            value != null && !value.IsEmpty ? value.GetLocalizedString() : string.Empty;
    }
}
