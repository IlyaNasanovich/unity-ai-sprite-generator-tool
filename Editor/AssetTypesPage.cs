using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GrokImagine
{
    sealed class AssetTypesPage : VisualElement
    {
        readonly List<AssetTypeDefinition> _types = new List<AssetTypeDefinition>();
        readonly ListView _list;
        readonly VisualElement _form;
        readonly Label _empty;
        readonly TextField _name;
        readonly IntegerField _count;
        readonly PopupField<string> _aspect;
        readonly TextField _folder;
        readonly TextField _prompt;
        readonly VisualElement _fields;
        readonly HelpBox _folderWarning;
        readonly Label _status;
        readonly Button _delete;

        AssetTypeDefinition _current;
        bool _suppress;
        bool _dirty;

        public AssetTypesPage()
        {
            GrokImagineUi.Fill(this);
            style.flexDirection = FlexDirection.Row;
            style.overflow = Overflow.Hidden;
            style.display = DisplayStyle.None;

            var sidebar = new VisualElement();
            sidebar.style.width = 240;
            sidebar.style.flexShrink = 0;
            sidebar.style.paddingLeft = 8;
            sidebar.style.paddingRight = 8;
            sidebar.style.paddingTop = 8;
            sidebar.style.paddingBottom = 8;
            sidebar.style.borderRightWidth = 1;
            sidebar.style.borderRightColor = new Color(0f, 0f, 0f, 0.25f);
            sidebar.style.flexDirection = FlexDirection.Column;
            sidebar.style.minHeight = 0;
            Add(sidebar);

            var create = new Button(CreateNew) { text = "New asset type" };
            create.style.marginBottom = 8;
            sidebar.Add(create);

            _list = new ListView
            {
                fixedItemHeight = 22,
                selectionType = SelectionType.Single,
                makeItem = () => new Label(),
                bindItem = (element, index) =>
                {
                    var label = (Label)element;
                    if (index < 0 || index >= _types.Count)
                    {
                        label.text = "";
                        return;
                    }

                    label.text = DisplayName(_types[index]);
                },
            };
            _list.itemsSource = _types;
            _list.selectionChanged += OnListSelection;
            GrokImagineUi.Fill(_list);
            sidebar.Add(_list);

            _delete = new Button(DeleteCurrent) { text = "Delete" };
            _delete.style.marginTop = 8;
            sidebar.Add(_delete);

            var scroll = GrokImagineUi.VerticalScroll();
            Add(scroll);

            var body = new VisualElement();
            body.style.paddingLeft = 12;
            body.style.paddingRight = 12;
            body.style.paddingTop = 8;
            body.style.paddingBottom = 24;
            scroll.Add(body);

            _empty = GrokImagineUi.Wrapping("Create an asset type to define a system prompt.");
            body.Add(_empty);

            _form = new VisualElement();
            body.Add(_form);

            _name = new TextField();
            _name.RegisterValueChangedCallback(evt =>
            {
                if (_suppress || _current == null)
                {
                    return;
                }

                _current.name = evt.newValue;
                MarkDirty();
                _list.RefreshItems();
            });
            _form.Add(GrokImagineUi.Row("Name", _name));

            _count = new IntegerField();
            _count.RegisterValueChangedCallback(evt =>
            {
                if (_suppress || _current == null)
                {
                    return;
                }

                var clamped = Mathf.Clamp(evt.newValue, GrokImageRequest.MinCount, GrokImageRequest.MaxCount);
                if (clamped != evt.newValue)
                {
                    _count.SetValueWithoutNotify(clamped);
                }

                _current.imageCount = clamped;
                MarkDirty();
            });
            _form.Add(GrokImagineUi.Row("Image count", _count));

            _aspect = new PopupField<string>(new List<string>(GrokImageAspectRatios.All), GrokImageAspectRatios.Auto);
            _aspect.RegisterValueChangedCallback(evt =>
            {
                if (_suppress || _current == null)
                {
                    return;
                }

                _current.aspectRatio = evt.newValue;
                MarkDirty();
            });
            _form.Add(GrokImagineUi.Row("Aspect ratio", _aspect));

            var folderRow = new VisualElement();
            folderRow.style.flexDirection = FlexDirection.Row;
            _folder = new TextField();
            _folder.style.flexGrow = 1;
            _folder.RegisterValueChangedCallback(evt =>
            {
                if (_suppress || _current == null)
                {
                    return;
                }

                _current.outputFolder = evt.newValue;
                MarkDirty();
                UpdateFolderWarning();
            });
            var browse = new Button(BrowseFolder) { text = "Browse" };
            browse.style.marginLeft = 6;
            folderRow.Add(_folder);
            folderRow.Add(browse);
            _form.Add(GrokImagineUi.Row("Save folder", folderRow));

            _folderWarning = new HelpBox("", HelpBoxMessageType.Warning);
            _folderWarning.style.display = DisplayStyle.None;
            _form.Add(_folderWarning);

            _form.Add(GrokImagineUi.Header("System prompt"));
            _form.Add(GrokImagineUi.Wrapping(
                "Placeholders use {variable_name}: letters, numbers, and underscores. Example: A {style} icon of a {subject}."));
            _prompt = GrokImagineUi.PromptBox(false);
            _prompt.RegisterValueChangedCallback(evt =>
            {
                if (_suppress || _current == null)
                {
                    return;
                }

                _current.systemPrompt = evt.newValue;
                var synced = PromptTemplate.Sync(evt.newValue, _current.fields);
                if (!PromptTemplate.SameKeys(_current.fields, synced))
                {
                    _current.fields = synced;
                    RebuildFields();
                }

                MarkDirty();
            });
            _form.Add(_prompt);

            _form.Add(GrokImagineUi.Header("Template fields"));
            _form.Add(GrokImagineUi.Wrapping("Keys come from the system prompt. Values here are the defaults used when generating."));
            _fields = new VisualElement();
            _form.Add(_fields);

            var saveRow = new VisualElement();
            saveRow.style.flexDirection = FlexDirection.Row;
            saveRow.style.alignItems = Align.Center;
            saveRow.style.marginTop = 12;
            var save = new Button(() => SaveCurrent(true)) { text = "Save asset type" };
            _status = new Label("");
            _status.style.marginLeft = 8;
            saveRow.Add(save);
            saveRow.Add(_status);
            _form.Add(saveRow);

            Reload();
        }

        public IReadOnlyList<AssetTypeDefinition> Types
        {
            get { return _types; }
        }

        public string SelectedId
        {
            get { return _current == null ? "" : _current.id; }
        }

        public event Action Changed;

        public void Reload()
        {
            var selected = SelectedId;
            _dirty = false;
            _current = null;
            _types.Clear();
            _types.AddRange(AssetTypeStore.LoadAll());
            _list.Rebuild();
            Select(selected, false);
            Changed?.Invoke();
        }

        public void SaveCurrent(bool rebind)
        {
            if (_current == null || !_dirty)
            {
                return;
            }

            try
            {
                AssetTypeStore.Save(_current);
                _dirty = false;
                if (rebind)
                {
                    Show(_current);
                }

                _status.text = "Saved.";
            }
            catch (Exception exception)
            {
                _status.text = exception.Message;
                Debug.LogException(exception);
            }
        }

        void CreateNew()
        {
            SaveCurrent(false);
            var created = AssetTypeDefinition.CreateNew();
            try
            {
                AssetTypeStore.Save(created);
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog("Grok Imagine", exception.Message, "OK");
                return;
            }

            _types.Add(created);
            _list.Rebuild();
            Select(created.id, false);
            Changed?.Invoke();
            _name.Focus();
        }

        void DeleteCurrent()
        {
            if (_current == null)
            {
                return;
            }

            var label = DisplayName(_current);
            if (!EditorUtility.DisplayDialog(
                    "Delete asset type",
                    "Delete \"" + label + "\"? Generated images stay where they are.",
                    "Delete",
                    "Cancel"))
            {
                return;
            }

            var doomed = _current;
            _current = null;
            _dirty = false;
            AssetTypeStore.Delete(doomed);
            _types.Remove(doomed);
            _list.Rebuild();
            Select(_types.Count > 0 ? _types[0].id : "", false);
            Changed?.Invoke();
        }

        void OnListSelection(IEnumerable<object> _)
        {
            if (_suppress)
            {
                return;
            }

            var index = _list.selectedIndex;
            var next = index >= 0 && index < _types.Count ? _types[index] : null;
            if (next == _current)
            {
                return;
            }

            SaveCurrent(false);
            _current = next;
            if (_current == null)
            {
                ShowEmpty();
            }
            else
            {
                Show(_current);
            }

            Changed?.Invoke();
        }

        void Select(string id, bool savePrevious)
        {
            if (savePrevious)
            {
                SaveCurrent(false);
            }

            var index = -1;
            for (var i = 0; i < _types.Count; i++)
            {
                if (_types[i].id == id)
                {
                    index = i;
                    break;
                }
            }

            _suppress = true;
            if (index >= 0)
            {
                _list.SetSelectionWithoutNotify(new[] { index });
            }
            else
            {
                _list.ClearSelection();
            }

            _suppress = false;
            _current = index >= 0 ? _types[index] : null;
            if (_current == null)
            {
                ShowEmpty();
            }
            else
            {
                Show(_current);
            }
        }

        void ShowEmpty()
        {
            _empty.style.display = DisplayStyle.Flex;
            _form.style.display = DisplayStyle.None;
            _delete.SetEnabled(false);
            _status.text = "";
        }

        void Show(AssetTypeDefinition definition)
        {
            _suppress = true;
            _empty.style.display = DisplayStyle.None;
            _form.style.display = DisplayStyle.Flex;
            _delete.SetEnabled(true);
            _name.SetValueWithoutNotify(definition.name ?? "");
            _count.SetValueWithoutNotify(definition.imageCount);
            SetAspect(definition.aspectRatio);
            _folder.SetValueWithoutNotify(definition.outputFolder ?? "");
            _prompt.SetValueWithoutNotify(definition.systemPrompt ?? "");
            RebuildFields();
            UpdateFolderWarning();
            _suppress = false;
            _dirty = false;
            _status.text = "";
        }

        void SetAspect(string ratio)
        {
            var value = string.IsNullOrEmpty(ratio) ? GrokImageAspectRatios.Auto : ratio;
            var choices = new List<string>(GrokImageAspectRatios.All);
            if (!choices.Contains(value))
            {
                choices.Add(value);
            }

            _aspect.choices = choices;
            _aspect.SetValueWithoutNotify(value);
        }

        void RebuildFields()
        {
            _fields.Clear();
            if (_current == null || _current.fields == null || _current.fields.Count == 0)
            {
                _fields.Add(GrokImagineUi.Wrapping("This prompt has no {fields} yet."));
                return;
            }

            foreach (var field in _current.fields)
            {
                var captured = field;
                var input = new TextField { value = captured.value ?? "" };
                input.tooltip = captured.key;
                input.RegisterValueChangedCallback(evt =>
                {
                    if (_suppress || _current == null)
                    {
                        return;
                    }

                    captured.value = evt.newValue;
                    MarkDirty();
                });
                _fields.Add(GrokImagineUi.Row(captured.key, input));
            }
        }

        void BrowseFolder()
        {
            if (_current == null)
            {
                return;
            }

            var start = Application.dataPath;
            if (GrokImaginePaths.IsProjectFolder(_current.outputFolder))
            {
                var absolute = GrokImagineProject.Absolute(_current.outputFolder);
                if (Directory.Exists(absolute))
                {
                    start = absolute;
                }
            }

            var picked = EditorUtility.OpenFolderPanel("Save generated images", start, "");
            if (string.IsNullOrEmpty(picked))
            {
                return;
            }

            if (!GrokImaginePaths.TryFromAbsolute(Application.dataPath, picked, out var assetPath))
            {
                EditorUtility.DisplayDialog(
                    "Grok Imagine",
                    "Choose a folder inside this project's Assets folder.",
                    "OK");
                return;
            }

            _folder.SetValueWithoutNotify(assetPath);
            _current.outputFolder = assetPath;
            MarkDirty();
            UpdateFolderWarning();
        }

        void UpdateFolderWarning()
        {
            var folder = _current == null ? "" : _current.outputFolder;
            if (!GrokImaginePaths.IsProjectFolder(folder))
            {
                _folderWarning.text = "The save folder must be inside Assets, for example Assets/GrokImagine/Generated.";
                _folderWarning.style.display = DisplayStyle.Flex;
                return;
            }

            if (GrokImaginePaths.IsEditorOnlyFolder(folder))
            {
                _folderWarning.text = "This folder is under Editor, so the images will not be included in a player build.";
                _folderWarning.style.display = DisplayStyle.Flex;
                return;
            }

            _folderWarning.style.display = DisplayStyle.None;
        }

        void MarkDirty()
        {
            _dirty = true;
            _status.text = "";
        }

        static string DisplayName(AssetTypeDefinition type)
        {
            if (type == null || string.IsNullOrWhiteSpace(type.name))
            {
                return "Untitled";
            }

            return type.name.Trim();
        }
    }
}
