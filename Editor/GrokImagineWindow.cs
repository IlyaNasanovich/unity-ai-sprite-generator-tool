using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GrokImagine
{
    public sealed class GrokImagineWindow : EditorWindow
    {
        [SerializeField] int _tab;

        AssetTypesPage _typesPage;
        GeneratePage _generatePage;
        Button _typesTab;
        Button _generateTab;
        HelpBox _keyWarning;

        [MenuItem("Tools/Grok Imagine")]
        public static void Open()
        {
            var window = GetWindow<GrokImagineWindow>();
            window.titleContent = new GUIContent("Grok Imagine");
            window.minSize = new Vector2(960, 680);
            window.Show();
        }

        void OnEnable()
        {
            titleContent = new GUIContent("Grok Imagine");
            GrokImagineKeys.EnsureFile();
        }

        void OnDisable()
        {
            if (_typesPage != null)
            {
                _typesPage.SaveCurrent(false);
            }

            if (_generatePage != null)
            {
                _generatePage.Dispose();
            }
        }

        void OnFocus()
        {
            RefreshKeyWarning();
        }

        void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.right = 0;
            root.style.top = 0;
            root.style.bottom = 0;
            root.style.flexDirection = FlexDirection.Column;

            var toolbar = new VisualElement();
            toolbar.style.flexDirection = FlexDirection.Row;
            toolbar.style.flexShrink = 0;
            toolbar.style.alignItems = Align.Center;
            toolbar.style.paddingLeft = 8;
            toolbar.style.paddingRight = 8;
            toolbar.style.paddingTop = 8;
            toolbar.style.paddingBottom = 4;
            root.Add(toolbar);

            _typesTab = new Button(() => ShowTab(0)) { text = "Asset Types" };
            _generateTab = new Button(() => ShowTab(1)) { text = "Generate" };
            _typesTab.style.marginRight = 4;
            toolbar.Add(_typesTab);
            toolbar.Add(_generateTab);

            var spacer = new VisualElement();
            spacer.style.flexGrow = 1;
            toolbar.Add(spacer);

            toolbar.Add(new Button(RevealKeys) { text = "API Key File" });

            _keyWarning = new HelpBox("", HelpBoxMessageType.Warning);
            _keyWarning.style.marginLeft = 8;
            _keyWarning.style.marginRight = 8;
            _keyWarning.style.flexShrink = 0;
            _keyWarning.style.display = DisplayStyle.None;
            root.Add(_keyWarning);

            _typesPage = new AssetTypesPage();
            _generatePage = new GeneratePage(() => _typesPage.Types, () => _typesPage.SelectedId);
            _typesPage.Changed += _generatePage.Refresh;
            root.Add(_typesPage);
            root.Add(_generatePage);

            RefreshKeyWarning();
            ShowTab(_tab);
        }

        void ShowTab(int tab)
        {
            _tab = tab == 1 ? 1 : 0;
            var generate = _tab == 1;
            _typesPage.style.display = generate ? DisplayStyle.None : DisplayStyle.Flex;
            _generatePage.style.display = generate ? DisplayStyle.Flex : DisplayStyle.None;
            _typesTab.style.unityFontStyleAndWeight = generate ? FontStyle.Normal : FontStyle.Bold;
            _generateTab.style.unityFontStyleAndWeight = generate ? FontStyle.Bold : FontStyle.Normal;
            if (generate)
            {
                _generatePage.Refresh();
            }
        }

        void RefreshKeyWarning()
        {
            if (_keyWarning == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(GrokImagineKeys.ReadToken()))
            {
                _keyWarning.style.display = DisplayStyle.None;
                return;
            }

            _keyWarning.text = "grok_token is empty in "
                + GrokImagineKeys.AbsolutePath
                + ". This file sits next to Assets, so player builds do not include it.";
            _keyWarning.style.display = DisplayStyle.Flex;
        }

        static void RevealKeys()
        {
            GrokImagineKeys.EnsureFile();
            EditorUtility.RevealInFinder(GrokImagineKeys.AbsolutePath);
        }
    }
}
