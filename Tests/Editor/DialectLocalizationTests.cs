using System.Collections.Generic;
using Dialect.Blackboards;
using Dialect.Core;
using Dialect.Nodes;
using Dialect.Values;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Dialect.Tests.Editor
{
    public sealed class DialectLocalizationTests
    {
        const string TableName = "Dialect Test Strings";
        const string EntryKey = "line";
        const string LocalizedLine = "Localized line";

        sealed class MemoryLocalesProvider : ILocalesProvider
        {
            public List<Locale> Locales { get; } = new();
            public Locale GetLocale(LocaleIdentifier id) => Locales.Find(locale => locale.Identifier == id);
            public void AddLocale(Locale locale) => Locales.Add(locale);
            public bool RemoveLocale(Locale locale) => Locales.Remove(locale);
        }

        sealed class MemoryTableProvider : ITableProvider
        {
            readonly StringTable table;
            public MemoryTableProvider(StringTable table) => this.table = table;

            public AsyncOperationHandle<TTable> ProvideTableAsync<TTable>(string tableCollectionName, Locale locale)
                where TTable : LocalizationTable =>
                table is TTable typed && tableCollectionName == table.TableCollectionName
                    ? Addressables.ResourceManager.CreateCompletedOperation(typed, null)
                    : default;
        }

        readonly List<Object> created = new();
        LocalizationSettings projectSettings;
        Locale locale;
        DialectDirector director;

        [SetUp]
        public void SetUp()
        {
            projectSettings = LocalizationSettings.Instance;
            locale = Track(Locale.CreateLocale("en"));
            var shared = Track(ScriptableObject.CreateInstance<SharedTableData>());
            shared.TableCollectionName = TableName;
            var table = Track(ScriptableObject.CreateInstance<StringTable>());
            table.SharedData = shared;
            table.LocaleIdentifier = locale.Identifier;
            table.AddEntry(EntryKey, LocalizedLine);

            LocalizationSettings.Instance = Track(ScriptableObject.CreateInstance<LocalizationSettings>());
            LocalizationSettings.AvailableLocales = new MemoryLocalesProvider();
            LocalizationSettings.AvailableLocales.AddLocale(locale);
            LocalizationSettings.StringDatabase.TableProvider = new MemoryTableProvider(table);
            LocalizationSettings.SelectedLocale = locale;
            director = Track(new GameObject("Dialect Localization Test")).AddComponent<DialectDirector>();
        }

        [TearDown]
        public void TearDown()
        {
            LocalizationSettings.Instance = projectSettings;
            foreach (var item in created) Object.DestroyImmediate(item);
            created.Clear();
        }

        [Test]
        public void LocalizedLineResolvesFromItsTable()
        {
            Assert.That(PlayLine(new DialectTextExpression(DialectText.Localized(Reference(TableName)))),
                Is.EqualTo(LocalizedLine));
        }

        [Test]
        public void LocalizedSharedVariableResolvesFromItsTable()
        {
            var board = Track(ScriptableObject.CreateInstance<DialectBlackboard>());
            var definition = board.AddVariable("Line", new DialectLocalizedStringValue(Reference(TableName)));
            var text = new DialectTextExpression(
                new DialectVariableValueResolver(definition.Id, DialectValueType.LocalizedString), "line-port");
            Assert.That(PlayLine(text, board), Is.EqualTo(LocalizedLine));
        }

        [Test]
        public void MissingLocalizationReferencesDoNotAdvanceOrFaultSession()
        {
            Assert.DoesNotThrow(() =>
                PlayLine(new DialectTextExpression(DialectText.Localized(Reference("Dialect Missing Table")))));
            Assert.That(director.Session.State, Is.EqualTo(DialectPlaybackState.WaitingForAdvance));
            Assert.That(director.Session.CurrentNodeIndex, Is.EqualTo(0));
        }

        string PlayLine(DialectTextExpression text, params DialectBlackboard[] boards)
        {
            var graph = Track(ScriptableObject.CreateInstance<DialectRuntimeGraph>());
            graph.Configure("localized", 0,
                new List<RuntimeNode> { new DialogueRuntimeNode(default, text, 1), new EndRuntimeNode() },
                new List<DialectBlackboard>(boards), new List<string>());
            DialectLine line = default;
            director.LinePresented += value => line = value;
            director.Play(graph);
            return line.Text;
        }

        LocalizedString Reference(string table) => new(table, EntryKey) { LocaleOverride = locale };

        T Track<T>(T item) where T : Object
        {
            created.Add(item);
            return item;
        }
    }
}
