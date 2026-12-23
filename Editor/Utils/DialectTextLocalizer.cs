using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Dialect.Blackboards;
using Dialect.Editor.Nodes;
using Dialect.Editor.Views;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace Dialect.Editor
{
    static class DialectTextLocalizer
    {
        const string UndoName = "Localize dialogue text";
        const string SpeakerKeyPrefix = "speaker";
        const string WordlessKey = "text";
        const int MaxKeyWords = 5;

        public static bool CanLocalize(IPort port)
        {
            if (port == null || port.IsConnected) return false;
            port.TryGetValue(out DialectText text);
            return text.Source == DialectTextSource.Inline && !text.IsEmpty;
        }

        public static string Read(LocalizedString localized)
        {
            if (localized == null || localized.IsEmpty || !TryFindEntry(localized, out var collection, out var entry)) return string.Empty;
            var translation = SourceTable(collection)?.GetEntry(entry.Id)?.LocalizedValue;
            return string.IsNullOrEmpty(translation) ? entry.Key : translation;
        }

        public static bool TryFindEntry(LocalizedString localized, out StringTableCollection collection, out SharedTableData.SharedTableEntry entry)
        {
            collection = LocalizationEditorSettings.GetStringTableCollection(localized.TableReference);
            entry = collection == null ? null : collection.SharedData.GetEntryFromReference(localized.TableEntryReference);
            return entry != null;
        }

        public static void ShowMenu(Rect anchor, Node node, IEnumerable<IPort> ports)
        {
            var menu = new GenericMenu();
            foreach (var collection in LocalizationEditorSettings.GetStringTableCollections())
            {
                var table = SourceTable(collection);
                if (table != null)
                    menu.AddItem(new GUIContent(collection.TableCollectionName), false, () => Localize(node, ports, collection.SharedData, table));
            }
            if (menu.GetItemCount() == 0) menu.AddDisabledItem(new GUIContent("Create a String Table Collection first"));
            menu.DropDown(anchor);
        }

        internal static void Localize(Node node, IEnumerable<IPort> ports, SharedTableData shared, StringTable table)
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            var group = Undo.GetCurrentGroup();
            Undo.RegisterCompleteObjectUndo(new Object[] { shared, table }, UndoName);
            node.Graph.UndoBeginRecordGraph(UndoName, node);
            foreach (var port in ports.Where(CanLocalize).ToList())
            {
                port.TryGetValue(out DialectText text);
                var entry = port.Name == DialogueNode.SpeakerPort
                    ? FindOrAddSpeaker(shared, table, text.InlineValue)
                    : AddEntry(shared, table, $"{ToKey(node.Graph.Name)}.{ToKey(text.InlineValue)}", text.InlineValue);
                port.TrySetValue(DialectText.Localized(new LocalizedString(shared.TableCollectionNameGuid, entry.Id)));
            }
            node.Graph.UndoEndRecordGraph();
            Undo.CollapseUndoOperations(group);
            Save(shared);
            Save(table);
        }

        static SharedTableData.SharedTableEntry FindOrAddSpeaker(SharedTableData shared, StringTable table, string name)
        {
            var key = $"{SpeakerKeyPrefix}.{ToKey(name)}";
            var entry = shared.GetEntry(key);
            return entry != null && table.GetEntry(entry.Id)?.LocalizedValue == name ? entry : AddEntry(shared, table, key, name);
        }

        static SharedTableData.SharedTableEntry AddEntry(SharedTableData shared, StringTable table, string key, string text)
        {
            var unique = key;
            for (var suffix = 2; shared.Contains(unique); suffix++) unique = $"{key}_{suffix}";
            var entry = shared.AddKey(unique);
            table.AddEntry(entry.Id, text);
            return entry;
        }

        static string ToKey(string text)
        {
            var words = Regex.Matches(DialectTextPreview.StripTags(text).ToLowerInvariant(), @"[\p{L}\p{N}]+")
                .Take(MaxKeyWords).Select(word => word.Value).ToList();
            return words.Count == 0 ? WordlessKey : string.Join("_", words);
        }

        static StringTable SourceTable(StringTableCollection collection)
        {
            var locale = LocalizationSettings.HasSettings ? LocalizationSettings.ProjectLocale : null;
            var table = locale == null ? null : collection.GetTable(locale.Identifier) as StringTable;
            return table != null ? table : collection.StringTables.FirstOrDefault();
        }

        static void Save(Object asset)
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }
    }
}
