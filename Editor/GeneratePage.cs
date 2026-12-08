using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GrokImagine
{
    sealed class GeneratePage : VisualElement
    {
        readonly Func<IReadOnlyList<AssetTypeDefinition>> _types;
        readonly Func<string> _preferredId;
        readonly PopupField<string> _typeField;
        readonly TextField _assetName;
        readonly WrapLabel _details;
        readonly TextField _template;
        readonly VisualElement _valueFields;
        readonly TextField _resolved;
        readonly Toggle _removeBackground;
        readonly ObjectField _modelField;
        readonly VisualElement _backgroundOptions;
        readonly Button _generate;
        readonly HelpBox _status;
        readonly VisualElement _gallery;
        readonly WrapLabel _saveHint;
        readonly Dictionary<string, string> _drafts = new Dictionary<string, string>();
        readonly List<PromptField> _values = new List<PromptField>();
        readonly List<Texture2D> _textures = new List<Texture2D>();
        const string RemoveBackgroundKey = "GrokImagine.RemoveBackground";
        const string BackgroundModelKey = "GrokImagine.BackgroundModel";

        string _choiceSignature = "";

        AssetTypeDefinition _selected;
        string _selectedId = "";
        bool _userPicked;
        bool _suppress;
        bool _disposed;
        int _serial;
        CancellationTokenSource _request;

        public GeneratePage(Func<IReadOnlyList<AssetTypeDefinition>> types, Func<string> preferredId)
        {
            _types = types;
            _preferredId = preferredId;
            GrokImagineUi.Fill(this);
            style.overflow = Overflow.Hidden;
            style.display = DisplayStyle.None;

            var scroll = GrokImagineUi.VerticalScroll();
            Add(scroll);

            var body = new VisualElement();
            body.style.paddingLeft = 12;
            body.style.paddingRight = 12;
            body.style.paddingTop = 8;
            body.style.paddingBottom = 24;
            scroll.Add(body);

            _typeField = new PopupField<string>(new List<string> { "No asset types yet" }, 0);
            _typeField.RegisterValueChangedCallback(evt =>
            {
                if (_suppress)
                {
                    return;
                }

                _userPicked = true;
                ApplyDropdown(evt.newValue);
            });
            body.Add(GrokImagineUi.Row("System prompt", _typeField));

            _details = GrokImagineUi.Wrapping("");
            body.Add(_details);

            body.Add(GrokImagineUi.Header("Template"));
            _template = GrokImagineUi.PromptBox(true);
            body.Add(_template);

            _assetName = new TextField();
            _assetName.RegisterValueChangedCallback(evt => UpdateResolved());
            body.Add(GrokImagineUi.Row("Asset name", _assetName));

            body.Add(GrokImagineUi.Header("Template fields"));
            _valueFields = new VisualElement();
            body.Add(_valueFields);

            body.Add(GrokImagineUi.Header("Prompt sent to Grok"));
            _resolved = GrokImagineUi.PromptBox(true);
            body.Add(_resolved);

            _removeBackground = new Toggle
            {
                value = EditorPrefs.GetBool(RemoveBackgroundKey, false),
            };
            _removeBackground.RegisterValueChangedCallback(evt =>
            {
                EditorPrefs.SetBool(RemoveBackgroundKey, evt.newValue);
                UpdateBackgroundOptions();
                UpdateSaveHint();
            });
            body.Add(GrokImagineUi.Row("Remove background", _removeBackground));

            _backgroundOptions = new VisualElement();
            _modelField = new ObjectField
            {
                objectType = typeof(ModelAsset),
                allowSceneObjects = false,
                value = LoadPreferredModel(),
            };
            _modelField.tooltip = "BiRefNet ONNX model. The project copy is Assets/GrokImagine/Models/model_fp16.onnx.";
            _modelField.RegisterValueChangedCallback(evt =>
            {
                var asset = evt.newValue as ModelAsset;
                var path = asset == null ? "" : AssetDatabase.GetAssetPath(asset);
                var guid = string.IsNullOrEmpty(path) ? "" : AssetDatabase.AssetPathToGUID(path);
                EditorPrefs.SetString(BackgroundModelKey, guid ?? "");
            });
            _backgroundOptions.Add(GrokImagineUi.Row("Model", _modelField));
            body.Add(_backgroundOptions);
            UpdateBackgroundOptions();

            var actions = new VisualElement();
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.alignItems = Align.Center;
            actions.style.marginBottom = 8;
            _generate = new Button(() =>
            {
                var _ = GenerateAsync();
            })
            {
                text = "Generate",
            };
            var model = new Label("Model " + GrokImageRequest.Model);
            model.style.marginLeft = 8;
            model.style.opacity = 0.7f;
            actions.Add(_generate);
            actions.Add(model);
            body.Add(actions);

            _status = new HelpBox("", HelpBoxMessageType.Info);
            _status.style.display = DisplayStyle.None;
            body.Add(_status);

            _saveHint = GrokImagineUi.Wrapping("");
            body.Add(_saveHint);
            UpdateSaveHint();

            _gallery = new VisualElement();
            _gallery.style.flexDirection = FlexDirection.Row;
            _gallery.style.flexWrap = Wrap.Wrap;
            body.Add(_gallery);

            Refresh();
        }

        public void Dispose()
        {
            _disposed = true;
            CancelRequest();
            ClearGallery();
            BackgroundRemover.Release();
        }

        public void Refresh()
        {
            if (_disposed)
            {
                return;
            }

            var types = CurrentTypes();
            var id = _userPicked ? _selectedId : _preferredId();
            AssetTypeDefinition selected = null;
            foreach (var type in types)
            {
                if (type.id == id)
                {
                    selected = type;
                    break;
                }
            }

            if (selected == null && types.Count > 0)
            {
                selected = types[0];
                _userPicked = false;
            }

            _suppress = true;
            if (types.Count == 0)
            {
                const string emptyLabel = "No asset types yet";
                if (_choiceSignature != emptyLabel)
                {
                    _choiceSignature = emptyLabel;
                    _typeField.choices = new List<string> { emptyLabel };
                    _typeField.index = 0;
                }

                _typeField.SetEnabled(false);
                selected = null;
            }
            else
            {
                var labels = new List<string>(types.Count);
                foreach (var type in types)
                {
                    labels.Add(DisplayName(type, types));
                }

                var signature = string.Join("\n", labels);
                var index = 0;
                for (var i = 0; i < types.Count; i++)
                {
                    if (types[i] == selected)
                    {
                        index = i;
                        break;
                    }
                }

                if (_choiceSignature != signature)
                {
                    _choiceSignature = signature;
                    _typeField.choices = labels;
                }

                if (_typeField.index != index)
                {
                    _typeField.index = index;
                }

                _typeField.SetEnabled(true);
                selected = types[index];
            }

            _suppress = false;
            BindSelection(selected, false);
            UpdateBackgroundOptions();
        }

        void ApplyDropdown(string label)
        {
            var types = CurrentTypes();
            AssetTypeDefinition selected = null;
            foreach (var type in types)
            {
                if (DisplayName(type, types) == label)
                {
                    selected = type;
                    break;
                }
            }

            BindSelection(selected, true);
        }

        void BindSelection(AssetTypeDefinition selected, bool force)
        {
            var previousId = _selected == null ? "" : _selected.id;
            _selected = selected;
            _selectedId = selected == null ? "" : selected.id;
            if (selected == null)
            {
                _values.Clear();
                RebuildValueFields();
                UpdateDetails();
                UpdateResolved();
                return;
            }

            var next = new List<PromptField>();
            foreach (var field in selected.fields)
            {
                var draftKey = DraftKey(selected.id, field.key);
                if (!_drafts.TryGetValue(draftKey, out var value))
                {
                    value = field.value ?? "";
                }

                next.Add(new PromptField
                {
                    key = field.key,
                    value = value ?? "",
                });
            }

            if (!force && previousId == selected.id && PromptTemplate.SameKeys(_values, next))
            {
                var sameValues = true;
                for (var i = 0; i < _values.Count; i++)
                {
                    if (_values[i].value != next[i].value)
                    {
                        sameValues = false;
                        break;
                    }
                }

                if (sameValues)
                {
                    UpdateDetails();
                    UpdateResolved();
                    return;
                }
            }

            _values.Clear();
            _values.AddRange(next);
            RebuildValueFields();
            UpdateDetails();
            UpdateResolved();
        }

        void RebuildValueFields()
        {
            _valueFields.Clear();
            if (_selected == null)
            {
                _valueFields.Add(GrokImagineUi.Wrapping("Create an asset type on the Asset Types tab."));
                return;
            }

            if (_values.Count == 0)
            {
                _valueFields.Add(GrokImagineUi.Wrapping("This system prompt has no template fields."));
                return;
            }

            foreach (var field in _values)
            {
                var captured = field;
                var input = new TextField { value = captured.value ?? "" };
                input.RegisterValueChangedCallback(evt =>
                {
                    captured.value = evt.newValue;
                    _drafts[DraftKey(_selectedId, captured.key)] = evt.newValue ?? "";
                    UpdateResolved();
                });
                _valueFields.Add(GrokImagineUi.Row(captured.key, input));
            }
        }

        void UpdateDetails()
        {
            if (_selected == null)
            {
                _details.SetText("");
                _template.SetValueWithoutNotify("");
                return;
            }

            _details.SetText(_selected.imageCount
                + " images · "
                + _selected.aspectRatio
                + " · "
                + _selected.outputFolder);
            _template.SetValueWithoutNotify(string.IsNullOrEmpty(_selected.systemPrompt)
                ? "This asset type has an empty system prompt."
                : _selected.systemPrompt);
        }

        void UpdateResolved()
        {
            if (_selected == null)
            {
                _resolved.SetValueWithoutNotify("");
                return;
            }

            var rendered = PromptTemplate.Render(_selected.systemPrompt, _values);
            _resolved.SetValueWithoutNotify(string.IsNullOrWhiteSpace(rendered)
                ? "The prompt is empty."
                : rendered);
        }

        async Task GenerateAsync()
        {
            if (_disposed)
            {
                return;
            }

            var validation = Validate();
            if (validation != null)
            {
                SetStatus(validation, HelpBoxMessageType.Warning);
                return;
            }

            var serial = ++_serial;
            CancelRequest();
            _request = new CancellationTokenSource();
            var token = _request.Token;
            var prompt = PromptTemplate.Render(_selected.systemPrompt, _values).Trim();
            var count = _selected.imageCount;
            var ratio = _selected.aspectRatio;
            var apiToken = GrokImagineKeys.ReadToken();
            var removeBackground = _removeBackground.value;
            var model = _modelField.value as ModelAsset;

            _generate.SetEnabled(false);
            _generate.text = "Generating...";
            SetStatus("Generating " + count + " images...", HelpBoxMessageType.Info);
            ClearGallery();

            try
            {
                var images = await GrokImageClient.GenerateAsync(apiToken, prompt, count, ratio, token);
                if (_disposed || panel == null || serial != _serial)
                {
                    return;
                }

                if (removeBackground)
                {
                    _generate.text = "Removing background...";
                    SetStatus("Removing backgrounds...", HelpBoxMessageType.Info);
                }

                ShowImages(images, removeBackground, model, token);
                SetStatus(
                    removeBackground
                        ? "Received " + images.Count + " images with the background removed. Save the ones you want."
                        : "Received " + images.Count + " images. Save the ones you want.",
                    HelpBoxMessageType.Info);
            }
            catch (OperationCanceledException)
            {
                if (!_disposed && panel != null && serial == _serial)
                {
                    SetStatus("Generation canceled.", HelpBoxMessageType.Warning);
                }
            }
            catch (Exception exception)
            {
                if (!_disposed && panel != null && serial == _serial)
                {
                    SetStatus(exception.Message, HelpBoxMessageType.Error);
                    Debug.LogError("Grok Imagine: " + exception.Message);
                }
            }
            finally
            {
                if (!_disposed && panel != null && serial == _serial)
                {
                    _generate.SetEnabled(true);
                    _generate.text = "Generate";
                }
            }
        }

        string Validate()
        {
            if (_selected == null)
            {
                return "Create an asset type before generating.";
            }

            if (string.IsNullOrEmpty(GrokImagineKeys.ReadToken()))
            {
                return "Add grok_token to internal_keys.json in the Unity project root. Use API Key File to reveal it.";
            }

            if (string.IsNullOrEmpty(ImageSaveNames.Sanitize(_assetName.value)))
            {
                return "Enter an asset name. It is used for the saved file names.";
            }

            if (!GrokImaginePaths.IsProjectFolder(_selected.outputFolder))
            {
                return "The asset type save folder must be inside Assets.";
            }

            var prompt = PromptTemplate.Render(_selected.systemPrompt, _values);
            if (string.IsNullOrWhiteSpace(prompt))
            {
                return "The system prompt is empty.";
            }

            if (_removeBackground.value)
            {
                if (!(_modelField.value is ModelAsset))
                {
                    return "Assign the BiRefNet model. Import Assets/GrokImagine/Models/model_fp16.onnx and drag that ModelAsset into the Model field.";
                }
            }

            return null;
        }

        void ShowImages(
            IReadOnlyList<byte[]> images,
            bool removeBackground,
            ModelAsset model,
            CancellationToken token)
        {
            ClearGallery();
            var preview = 1;
            try
            {
                foreach (var bytes in images)
                {
                    if (_disposed || token.IsCancellationRequested)
                    {
                        throw new OperationCanceledException(token);
                    }

                    var card = new VisualElement();
                    card.style.width = 220;
                    card.style.marginRight = 12;
                    card.style.marginBottom = 12;

                    var caption = new Label("Preview " + preview);
                    caption.style.unityFontStyleAndWeight = FontStyle.Bold;
                    caption.style.marginBottom = 4;
                    card.Add(caption);

                    Texture2D texture = null;
                    var payload = bytes;
                    var transparent = false;
                    try
                    {
                        texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        texture.hideFlags = HideFlags.HideAndDontSave;
                        if (!texture.LoadImage(bytes))
                        {
                            UnityEngine.Object.DestroyImmediate(texture);
                            texture = null;
                            card.Add(GrokImagineUi.Wrapping("This image could not be decoded."));
                        }
                    }
                    catch (Exception exception)
                    {
                        if (texture != null)
                        {
                            UnityEngine.Object.DestroyImmediate(texture);
                            texture = null;
                        }

                        card.Add(GrokImagineUi.Wrapping(exception.Message));
                    }

                    if (texture != null)
                    {
                        _textures.Add(texture);
                        if (removeBackground)
                        {
                            EditorUtility.DisplayProgressBar(
                                "Grok Imagine",
                                "Removing background " + preview + " of " + images.Count,
                                preview / (float)images.Count);
                            var cutout = BackgroundRemover.Remove(texture, model);
                            _textures.Remove(texture);
                            UnityEngine.Object.DestroyImmediate(texture);
                            texture = cutout;
                            _textures.Add(texture);
                            payload = texture.EncodeToPNG();
                            transparent = true;
                            caption.text = "Preview " + preview + " · transparent";
                        }

                        var image = new Image
                        {
                            image = texture,
                            scaleMode = ScaleMode.ScaleToFit,
                        };
                        image.style.height = 200;
                        image.style.marginBottom = 6;
                        image.style.backgroundColor = transparent
                            ? new Color(0.82f, 0.82f, 0.84f, 1f)
                            : new Color(0f, 0f, 0f, 0.12f);
                        card.Add(image);

                        var savedPayload = payload;
                        var savedTransparent = transparent;
                        var save = new Button { text = "Save" };
                        save.clicked += () => SaveImage(save, savedPayload, savedTransparent);
                        card.Add(save);
                    }

                    _gallery.Add(card);
                    preview++;
                }
            }
            catch
            {
                ClearGallery();
                throw;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                // The worker holds the model weights and activations. On Apple Silicon those
                // GPU buffers are system memory, so drop them once the masks are in textures.
                BackgroundRemover.Release();
            }
        }

        void SaveImage(Button save, byte[] bytes, bool transparent)
        {
            if (_selected == null)
            {
                SetStatus("The asset type is no longer available.", HelpBoxMessageType.Error);
                return;
            }

            save.SetEnabled(false);
            try
            {
                var path = GeneratedImageSaver.Save(_selected.outputFolder, _assetName.value, bytes, transparent);
                save.text = Path.GetFileName(path);
                SetStatus("Saved " + path + " with the AI-generated label.", HelpBoxMessageType.Info);
            }
            catch (Exception exception)
            {
                save.SetEnabled(true);
                SetStatus(exception.Message, HelpBoxMessageType.Error);
            }
        }

        void ClearGallery()
        {
            _gallery.Clear();
            foreach (var texture in _textures)
            {
                if (texture != null)
                {
                    UnityEngine.Object.DestroyImmediate(texture);
                }
            }

            _textures.Clear();
        }

        void CancelRequest()
        {
            if (_request == null)
            {
                return;
            }

            _request.Cancel();
            _request.Dispose();
            _request = null;
        }

        void SetStatus(string message, HelpBoxMessageType type)
        {
            _status.text = message ?? "";
            _status.messageType = type;
            _status.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        List<AssetTypeDefinition> CurrentTypes()
        {
            var source = _types();
            var types = new List<AssetTypeDefinition>();
            if (source == null)
            {
                return types;
            }

            foreach (var type in source)
            {
                if (type != null)
                {
                    types.Add(type);
                }
            }

            return types;
        }

        void UpdateBackgroundOptions()
        {
            var visible = _removeBackground.value;
            _backgroundOptions.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible && _modelField.value == null)
            {
                var found = LoadPreferredModel();
                if (found != null)
                {
                    _modelField.SetValueWithoutNotify(found);
                }
            }
        }

        void UpdateSaveHint()
        {
            _saveHint.SetText(_removeBackground.value
                ? "Save writes AssetName_1.png, AssetName_2.png, and so on, keeping the transparent background. The preview number is not the file number. Saved images are labeled AI-generated."
                : "Save writes AssetName_1.jpeg, AssetName_2.jpeg, and so on, using the lowest free number in the save folder. The preview number is not the file number. Saved images are labeled AI-generated.");
        }

        ModelAsset LoadPreferredModel()
        {
            var guid = EditorPrefs.GetString(BackgroundModelKey, "");
            if (!string.IsNullOrEmpty(guid))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var saved = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<ModelAsset>(path);
                if (saved != null)
                {
                    return saved;
                }
            }

            return BackgroundRemover.FindProjectModel();
        }

        static string DraftKey(string typeId, string fieldKey)
        {
            return typeId + "\n" + fieldKey;
        }

        static string DisplayName(AssetTypeDefinition type, IReadOnlyList<AssetTypeDefinition> types)
        {
            var name = string.IsNullOrWhiteSpace(type.name) ? "Untitled" : type.name.Trim();
            var count = 0;
            foreach (var other in types)
            {
                var otherName = string.IsNullOrWhiteSpace(other.name) ? "Untitled" : other.name.Trim();
                if (otherName == name)
                {
                    count++;
                }
            }

            if (count < 2)
            {
                return name;
            }

            var suffix = type.id ?? "";
            if (suffix.Length > 6)
            {
                suffix = suffix.Substring(0, 6);
            }

            return name + " (" + suffix + ")";
        }
    }
}
