using System.Collections.Generic;
using System.Linq;
using Dialect.Blackboards;
using Dialect.Editor.Inspectors;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Dialect.Editor
{
    sealed class DialectGraphBlackboardsWindow : EditorWindow
    {
        const string Title = "Blackboards";
        const string HiddenClass = "dialect-hidden";
        const float MinWidth = 340f;
        const float MinHeight = 220f;

        [SerializeField] string graphGuid;
        readonly List<DialectBlackboard> blackboards = new();
        Label graphName;
        ListView list;
        VisualElement content;
        HelpBox closedNotice;

        public static void Open(DialectGraph graph)
        {
            var window = GetWindow<DialectGraphBlackboardsWindow>(true, Title);
            window.minSize = new Vector2(MinWidth, MinHeight);
            window.graphGuid = graph.AssetGuid.ToString();
            window.Refresh();
        }

        void OnEnable() => Undo.undoRedoPerformed += RefreshNextFrame;
        void OnDisable() => Undo.undoRedoPerformed -= RefreshNextFrame;
        void OnFocus() => Refresh();
        void OnProjectChange() => Refresh();
        void RefreshNextFrame() => rootVisualElement.schedule.Execute(Refresh);

        void CreateGUI()
        {
            var root = DrawerUI.Root("dialect-blackboards");
            rootVisualElement.Add(root);

            closedNotice = new HelpBox("Open the dialogue graph and choose Blackboards in its toolbar.", HelpBoxMessageType.Info);
            root.Add(closedNotice);

            content = new VisualElement();
            content.AddToClassList("dialect-blackboards__content");
            root.Add(content);

            graphName = new Label();
            graphName.AddToClassList("dialect-blackboards__title");
            content.Add(graphName);

            var hint = new Label("Variables in these blackboards can be read and changed by this graph.");
            hint.AddToClassList("dialect-blackboards__hint");
            content.Add(hint);

            list = new ListView
            {
                itemsSource = blackboards,
                makeItem = () => new BlackboardRow(Remove),
                bindItem = (element, index) => ((BlackboardRow)element).Bind(blackboards[index]),
                makeNoneElement = () => DrawerUI.EmptyLabel("No blackboards linked yet."),
                selectionType = SelectionType.None,
                reorderable = true,
                reorderMode = ListViewReorderMode.Animated
            };
            list.AddToClassList("dialect-blackboards__list");
            list.itemIndexChanged += (_, _) => Apply();
            content.Add(list);

            var actions = new VisualElement();
            actions.AddToClassList("dialect-blackboards__actions");
            var link = new Button { text = "Link Existing", tooltip = "Link a blackboard that already exists in this project." };
            link.clicked += () => ShowLinkMenu(link.worldBound);
            actions.Add(link);
            actions.Add(new Button(CreateBlackboard) { text = "Create New", tooltip = "Create a blackboard asset and link it to this graph." });
            content.Add(actions);

            Refresh();
        }

        void Refresh()
        {
            if (content == null) return;
            var isOpen = DialectGraph.TryFindOpen(graphGuid, out var graph);
            closedNotice.EnableInClassList(HiddenClass, isOpen);
            content.EnableInClassList(HiddenClass, !isOpen);
            if (!isOpen) return;
            graphName.text = graph.Name;
            blackboards.Clear();
            blackboards.AddRange(graph.Blackboards);
            list.RefreshItems();
        }

        void ShowLinkMenu(Rect anchor)
        {
            var menu = new GenericMenu();
            foreach (var guid in AssetDatabase.FindAssets($"t:{nameof(DialectBlackboard)}"))
            {
                var board = AssetDatabase.LoadAssetByGUID<DialectBlackboard>(new GUID(guid));
                var label = new GUIContent(board.name);
                if (blackboards.Contains(board)) menu.AddDisabledItem(label, true);
                else menu.AddItem(label, false, () => Link(board));
            }
            if (menu.GetItemCount() == 0) menu.AddDisabledItem(new GUIContent("No blackboards in this project"));
            menu.DropDown(anchor);
        }

        void CreateBlackboard()
        {
            var path = EditorUtility.SaveFilePanelInProject("Create Blackboard", "DialectBlackboard", "asset",
                "Choose where to save the new blackboard.");
            if (string.IsNullOrEmpty(path)) return;
            var board = CreateInstance<DialectBlackboard>();
            AssetDatabase.CreateAsset(board, path);
            Link(board);
            Selection.activeObject = board;
        }

        internal void Link(DialectBlackboard board)
        {
            blackboards.Add(board);
            Apply();
        }

        internal void Remove(DialectBlackboard board)
        {
            blackboards.RemoveAll(linked => linked == board);
            Apply();
        }

        void Apply()
        {
            if (DialectGraph.TryFindOpen(graphGuid, out var graph) && !graph.Blackboards.SequenceEqual(blackboards))
            {
                graph.UndoBeginRecordGraph("Edit blackboards");
                graph.SetBlackboards(blackboards);
                graph.UndoEndRecordGraph();
                GraphDatabase.SaveGraph(graph);
            }
            Refresh();
        }

        sealed class BlackboardRow : VisualElement
        {
            readonly Label label = new();
            readonly Label count = new();
            readonly Button select;
            DialectBlackboard board;

            public BlackboardRow(System.Action<DialectBlackboard> remove)
            {
                AddToClassList("dialect-blackboards__row");
                label.AddToClassList("dialect-blackboards__name");
                count.AddToClassList("dialect-blackboards__count");
                select = new Button(() => Selection.activeObject = board) { text = "Edit", tooltip = "Show this blackboard in the Inspector." };
                Add(label);
                Add(count);
                Add(select);
                Add(new Button(() => remove(board)) { text = "Unlink", tooltip = "Unlink from this graph. The asset is not deleted." });
            }

            public void Bind(DialectBlackboard value)
            {
                board = value;
                var exists = board != null;
                label.text = exists ? board.name : "Missing blackboard";
                label.tooltip = AssetDatabase.GetAssetPath(board);
                count.text = !exists ? string.Empty : board.Variables.Count == 1 ? "1 variable" : $"{board.Variables.Count} variables";
                select.SetEnabled(exists);
            }
        }
    }
}
