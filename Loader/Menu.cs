using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using MelonLoader;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GrannyModding
{
    // "Mods" button in the main menu and the Mods screen in the style of the Options screen.
    // The Mods canvas is laid out in 1080p units (scales with screen height).
    public partial class ModLoader
    {
        bool _menuBuilt;
        GameObject _buttonsHolder, _optionBackground, _modsCanvas;
        bool _bgWasActive;
        RectTransform _modsBtnRt, _playRt, _exitRt;
        float _modsAspect = 3.3f;
        readonly List<KeyValuePair<Toggle, LoadedMod>> _rows = new List<KeyValuePair<Toggle, LoadedMod>>();
        readonly List<RectTransform> _hoverButtons = new List<RectTransform>();

        void MenuSceneLoaded()
        {
            _menuBuilt = false;
            _modsCanvas = null; _buttonsHolder = null; _optionBackground = null;
            _modsBtnRt = null; _playRt = null; _exitRt = null;
            _rows.Clear();
            _rowRoots.Clear(); _scroll = 0; _scrollThumb = null; _scrollTrack = null; _dragScroll = false;
            _hoverButtons.Clear();
            _diffDrop = null;
        }

        void MenuUpdate()
        {
            if (Granny.Scene != "Menu") return;
            if (!_menuBuilt && Granny.SceneTime > 0.3f)
            {
                _menuBuilt = true;
                try { BuildMenu(); } catch (Exception ex) { LoggerInstance.Error("mods menu: " + ex); }
            }

            LayoutModsButton();
            HoverUpdate();
            if (_modsCanvas != null && _modsCanvas.activeSelf)
            {
                foreach (var kv in _rows)
                    if (kv.Key != null && kv.Value.Instance != null && kv.Key.isOn != kv.Value.Instance.Enabled)
                        SetEnabled(kv.Value, kv.Key.isOn);
                ScrollUpdate();
                if (Input.GetKeyDown(KeyCode.Escape)) CloseMods();
            }
        }

        static GameObject Root(string name)
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (go.name == name) return go;
            return null;
        }

        static byte[] Embedded(string name)
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (s == null) return null;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return ms.ToArray();
        }

        static Texture2D LoadEmbedded(string name)
        {
            var bytes = Embedded(name);
            if (bytes == null) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            ImageConversion.LoadImage(tex, bytes, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.HideAndDontSave;
            return tex;
        }

        // Sprite.Create is stripped from this build: a RawImage shows our texture instead of an Image
        static RawImage Picture(GameObject go, Texture2D tex, bool clickable)
        {
            var img = go.GetComponent<Image>();
            if (img != null) Object.DestroyImmediate(img);
            var raw = go.AddComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = clickable;
            var btn = go.GetComponent<Button>();
            if (btn != null) btn.targetGraphic = raw;
            return raw;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name);
            var rt = go.AddComponent<RectTransform>();
            go.transform.SetParent(parent, false);
            return rt;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
        }

        // the game's hover script would force the original button's size onto a copy
        static void RemoveGameScript(GameObject go, string type)
        {
            foreach (var mb in go.GetComponents<MonoBehaviour>())
                if (mb != null && mb.GetIl2CppType().Name == type) Object.DestroyImmediate(mb);
        }

        static void SetClick(GameObject go, Action action)
        {
            var b = go.GetComponent<Button>();
            if (b == null) b = go.AddComponent<Button>();
            b.onClick = new Button.ButtonClickedEvent();
            b.onClick.AddListener(action);
        }

        static Vector3 Center(RectTransform rt) => rt.TransformPoint(new Vector3(rt.rect.center.x, rt.rect.center.y, 0f));

        // every frame: centred between Play and Quit whatever the resolution is
        void LayoutModsButton()
        {
            if (_modsBtnRt == null || _playRt == null || _exitRt == null || !_modsBtnRt.gameObject.activeInHierarchy) return;
            var parent = _modsBtnRt.parent;
            float scale = parent != null ? parent.lossyScale.y : 1f;
            if (scale < 0.01f) return;
            float h = Screen.height * 0.047f / scale;   // same letter height as Play / Quit
            _modsBtnRt.sizeDelta = new Vector2(h * _modsAspect, h);
            _modsBtnRt.position = (Center(_playRt) + Center(_exitRt)) * 0.5f;
        }

        void HoverUpdate()
        {
            Vector2 mouse = Input.mousePosition;
            foreach (var rt in _hoverButtons)
            {
                if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                bool over = RectTransformUtility.RectangleContainsScreenPoint(rt, mouse, null);
                float next = Mathf.MoveTowards(rt.localScale.x, over ? 1.12f : 1f, Time.unscaledDeltaTime * 2f);
                rt.localScale = new Vector3(next, next, 1f);
            }
        }

        void BuildMenu()
        {
            _buttonsHolder = Root("MenuButtonsHolder");
            _optionBackground = Root("optionMenuBackground");
            var optParent = Root("OptionMenuParent");
            if (_buttonsHolder == null || optParent == null) { LoggerInstance.Warning("menu layout not found"); return; }

            var optCanvas = optParent.transform.Find("OptionsMenu/DifficultyDropdown");
            var exitBtn = _buttonsHolder.transform.Find("ExitGameButton");
            var playBtn = _buttonsHolder.transform.Find("PlayButton");
            if (optCanvas == null || exitBtn == null || playBtn == null) { LoggerInstance.Warning("menu pieces not found"); return; }
            _exitRt = exitBtn.GetComponent<RectTransform>();
            _playRt = playBtn.GetComponent<RectTransform>();

            // ── Mods button: a copy of Quit with our picture ──
            var btnTex = LoadEmbedded("mods_button.png");
            var modsBtn = Object.Instantiate(exitBtn.gameObject, _buttonsHolder.transform);
            modsBtn.name = "ModsButton";
            RemoveGameScript(modsBtn, "OnMouseOver");
            RemoveGameScript(modsBtn, "clickQuitButton");
            Picture(modsBtn, btnTex, true);
            _modsAspect = (float)btnTex.width / btnTex.height;
            _modsBtnRt = modsBtn.GetComponent<RectTransform>();
            Place(_modsBtnRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 45));
            SetClick(modsBtn, OpenMods);
            _hoverButtons.Add(_modsBtnRt);

            // ── Mods screen ──
            _modsCanvas = new GameObject("GrannyModsMenu");
            var canvas = _modsCanvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var srcCanvas = optCanvas.GetComponent<Canvas>();
            canvas.sortingOrder = (srcCanvas != null ? srcCanvas.sortingOrder : 0) + 5;
            var scaler = _modsCanvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            _modsCanvas.AddComponent<GraphicRaycaster>();
            var root = _modsCanvas.transform;

            // title where "Options" is
            var title = NewRect("ModsTitle", root);
            Picture(title.gameObject, LoadEmbedded("mods_title.png"), false);
            Place(title, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, -63), new Vector2(163, 49));

            // the game's own Continue button, same place as in Options
            var cont = optCanvas.Find("ContinueButton");
            if (cont != null)
            {
                var back = Object.Instantiate(cont.gameObject, root, false);
                back.name = "ModsContinue";
                RemoveGameScript(back, "OnMouseOver");
                RemoveGameScript(back, "ClickContinueButton");
                var brt = back.GetComponent<RectTransform>();
                Place(brt, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-247, 130), new Vector2(189, 94.5f));
                SetClick(back, CloseMods);
                _hoverButtons.Add(brt);
            }

            // "Open Folder", mirrored to the left
            var folderTex = LoadEmbedded("open_folder.png");
            var open = NewRect("ModsOpenFolder", root);
            Picture(open.gameObject, folderTex, true);
            Place(open, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(247, 130),
                new Vector2(31f * folderTex.width / folderTex.height, 31));
            SetClick(open.gameObject, OpenFolder);
            _hoverButtons.Add(open);

            // one row per mod: the game's own checkbox + name + description
            LoadFont();
            var toggleTpl = optCanvas.Find("NightmareText/ToggleNightmareMode");
            var grey = new Color(0.75f, 0.75f, 0.75f);
            for (int i = 0; i < Mods.Count; i++)
            {
                var m = Mods[i];
                var row = NewRect("Row_" + m.Info.id, root);
                Place(row, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0, -RowTop), Vector2.zero);
                _rowRoots.Add(row);
                if (toggleTpl != null)
                {
                    var tgo = Object.Instantiate(toggleTpl.gameObject, row, false);
                    tgo.name = "ModToggle_" + m.Info.id;
                    RemoveGameScript(tgo, "nightmareOnOff");
                    var tg = tgo.GetComponent<Toggle>();
                    tg.onValueChanged = new Toggle.ToggleEvent();
                    tg.isOn = m.Instance != null && m.Instance.Enabled;
                    tg.interactable = m.Instance != null;
                    var tr = tgo.GetComponent<RectTransform>();
                    Place(tr, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(300, 0), tr.sizeDelta);
                    float k = 28f / Mathf.Max(1f, tr.sizeDelta.x);
                    tr.localScale = new Vector3(k, k, 1f);
                    _rows.Add(new KeyValuePair<Toggle, LoadedMod>(tg, m));
                }

                string head = m.Info.name + "   v" + m.Info.version + (string.IsNullOrEmpty(m.Info.author) ? "" : "  by " + m.Info.author);
                DrawText(row, head, 34, Color.white, new Vector2(345, -4));
                if (m.Instance == null) DrawText(row, "Failed to load: " + m.Error, 23, new Color(0.9f, 0.4f, 0.4f), new Vector2(345, 38));
                else DrawText(row, m.Info.description, 23, grey, new Vector2(345, 38));
            }
            if (Mods.Count == 0) DrawText(root, "No mods installed.", 34, Color.white, new Vector2(345, RowTop));
            BuildScrollbar(root);
            ApplyScroll();

            _modsCanvas.SetActive(false);
            LoggerInstance.Msg("mods menu ready");
        }

        // ───────── italic serif text from a glyph atlas (Unity's font loading is stripped here) ─────────
        const float Cell = 72f, FontPx = 48f;
        const int Columns = 16;
        Texture2D _fontTex;
        readonly Dictionary<int, KeyValuePair<int, float>> _glyphs = new Dictionary<int, KeyValuePair<int, float>>(); // code -> (cell index, advance)

        void LoadFont()
        {
            if (_fontTex != null) return;
            _fontTex = LoadEmbedded("font.png");
            var lines = System.Text.Encoding.ASCII.GetString(Embedded("font.txt")).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                var p = lines[i].Trim().Split(' ');
                if (p.Length < 2) continue;
                _glyphs[int.Parse(p[0])] = new KeyValuePair<int, float>(i, float.Parse(p[1], CultureInfo.InvariantCulture));
            }
        }

        /// <param name="pos">left edge and vertical centre of the line, from the top-left corner</param>
        void DrawText(Transform parent, string text, float size, Color color, Vector2 pos, float maxWidth = 1420f)
        {
            if (string.IsNullOrEmpty(text) || _fontTex == null) return;
            float k = size / FontPx;
            float Width(string s)
            {
                float w = 0;
                foreach (var ch in s) w += (_glyphs.TryGetValue(ch, out var g) ? g.Value : _glyphs['?'].Value) * k;
                return w;
            }
            if (Width(text) > maxWidth)
            {
                while (text.Length > 1 && Width(text + "...") > maxWidth) text = text.Substring(0, text.Length - 1);
                text += "...";
            }

            var line = NewRect("Text", parent);
            Place(line, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(pos.x, -pos.y), Vector2.zero);
            float tw = _fontTex.width, th = _fontTex.height, pen = 0;
            foreach (var ch in text)
            {
                if (!_glyphs.TryGetValue(ch, out var g)) g = _glyphs['?'];
                if (ch != ' ')
                {
                    var r = NewRect("g", line);
                    var raw = r.gameObject.AddComponent<RawImage>();
                    raw.texture = _fontTex;
                    raw.color = color;
                    raw.raycastTarget = false;
                    int col = g.Key % Columns, row = g.Key / Columns;
                    raw.uvRect = new Rect(col * Cell / tw, 1f - (row + 1) * Cell / th, Cell / tw, Cell / th);
                    Place(r, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(pen - 12f * k, 34f * k), new Vector2(Cell * k, Cell * k));
                }
                pen += g.Value * k;
            }
        }

        // ───────── scrolling (wheel, arrow keys, dragging the bar) ─────────
        const float RowTop = 250f, RowStep = 120f, TrackTop = 225f, TrackHeight = 545f;
        readonly List<RectTransform> _rowRoots = new List<RectTransform>();
        int _scroll;
        bool _dragScroll;
        RectTransform _scrollTrack, _scrollThumb;
        Texture2D _white;

        const int VisibleRows = 5;
        int MaxScroll => Mathf.Max(0, _rowRoots.Count - VisibleRows);

        void BuildScrollbar(Transform root)
        {
            if (MaxScroll == 0) return;
            if (_white == null)
            {
                _white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _white.SetPixel(0, 0, Color.white); _white.Apply();
                _white.hideFlags = HideFlags.HideAndDontSave;
            }
            _scrollTrack = Bar(root, "ScrollTrack", 4f, new Color(1f, 1f, 1f, 0.22f));
            _scrollThumb = Bar(root, "ScrollThumb", 12f, Color.white);
            Place(_scrollTrack, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(830, -TrackTop), new Vector2(4, TrackHeight));
        }

        RectTransform Bar(Transform root, string name, float width, Color color)
        {
            var rt = NewRect(name, root);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = _white; raw.color = color; raw.raycastTarget = false;
            rt.sizeDelta = new Vector2(width, 10);
            return rt;
        }

        void ApplyScroll()
        {
            _scroll = Mathf.Clamp(_scroll, 0, MaxScroll);
            for (int i = 0; i < _rowRoots.Count; i++)
            {
                var r = _rowRoots[i];
                if (r == null) continue;
                bool visible = i >= _scroll && i < _scroll + VisibleRows;
                r.gameObject.SetActive(visible);
                r.anchoredPosition = new Vector2(0, -(RowTop + (i - _scroll) * RowStep));
            }
            if (_scrollThumb != null)
            {
                float h = TrackHeight * VisibleRows / _rowRoots.Count;
                float top = TrackTop + (TrackHeight - h) * _scroll / Mathf.Max(1, MaxScroll);
                Place(_scrollThumb, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(830, -top), new Vector2(12, h));
            }
        }

        void ScrollUpdate()
        {
            if (MaxScroll == 0) return;
            int before = _scroll;
            float wheel = 0f;
            try { wheel = Input.GetAxis("Mouse ScrollWheel"); } catch { }
            if (wheel > 0.01f) _scroll--;
            if (wheel < -0.01f) _scroll++;
            if (Input.GetKeyDown(KeyCode.UpArrow)) _scroll--;
            if (Input.GetKeyDown(KeyCode.DownArrow)) _scroll++;

            // drag the bar: mouse position in 1080p units, from the screen centre / top
            float k = 1080f / Screen.height;
            float mx = (Input.mousePosition.x - Screen.width / 2f) * k;
            float my = (Screen.height - Input.mousePosition.y) * k;
            if (Input.GetMouseButtonDown(0) && Mathf.Abs(mx - 830) < 30 && my > TrackTop - 20 && my < TrackTop + TrackHeight + 20) _dragScroll = true;
            if (!Input.GetMouseButton(0)) _dragScroll = false;
            if (_dragScroll) _scroll = Mathf.RoundToInt(Mathf.Clamp01((my - TrackTop) / TrackHeight) * MaxScroll);

            _scroll = Mathf.Clamp(_scroll, 0, MaxScroll);
            if (_scroll != before) ApplyScroll();
        }

        // the mod list changed while the game is running: build the screen again
        internal void RebuildMenu()
        {
            if (Granny.Scene != "Menu" || !_menuBuilt) return;
            bool open = _modsCanvas != null && _modsCanvas.activeSelf;
            if (open) CloseMods();
            if (_modsCanvas != null) Object.Destroy(_modsCanvas);
            if (_modsBtnRt != null) Object.Destroy(_modsBtnRt.gameObject);
            _modsCanvas = null; _modsBtnRt = null; _scrollThumb = null; _scrollTrack = null;
            _rows.Clear(); _rowRoots.Clear(); _hoverButtons.Clear();
            BuildMenu();
            if (open) OpenMods();
        }

        void OpenFolder()
        {
            try
            {
                string dir = System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "GrannyMods");
                System.IO.Directory.CreateDirectory(dir);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch (Exception ex) { LoggerInstance.Error("open folder: " + ex.Message); }
        }

        void OpenMods()
        {
            if (_modsCanvas == null || _modsCanvas.activeSelf) return;   // opening twice would leave the background stuck
            if (_optionBackground != null) { _bgWasActive = _optionBackground.activeSelf; _optionBackground.SetActive(true); }
            if (_buttonsHolder != null) _buttonsHolder.SetActive(false);
            foreach (var kv in _rows) if (kv.Key != null && kv.Value.Instance != null) kv.Key.isOn = kv.Value.Instance.Enabled;
            _modsCanvas.SetActive(true);
        }

        void CloseMods()
        {
            if (_modsCanvas == null) return;
            _modsCanvas.SetActive(false);
            if (_optionBackground != null) _optionBackground.SetActive(_bgWasActive);
            if (_buttonsHolder != null) _buttonsHolder.SetActive(true);
        }

        // ───────────── custom difficulties in Options → Difficulty ─────────────
        Dropdown _diffDrop;
        float _nextDropFind;

        void DifficultyUpdate()
        {
            if (Granny.Scene != "Menu") return;
            if (_diffDrop == null)
            {
                if (Time.unscaledTime < _nextDropFind) return;
                _nextDropFind = Time.unscaledTime + 0.5f;
                foreach (var d in Object.FindObjectsOfType<Dropdown>())
                {
                    if (d == null) continue;
                    bool isDiff = false;
                    var o = d.options;
                    for (int i = 0; i < o.Count; i++) if ((o[i].text ?? "").ToUpperInvariant().Contains("EXTREME")) isDiff = true;
                    if (isDiff) { _diffDrop = d; break; }
                }
                if (_diffDrop == null) return;
            }
            if (!_diffDrop.gameObject.activeInHierarchy) return;

            var opts = _diffDrop.options;
            // keep the list in sync with registered difficulties (custom ones go after the vanilla ones)
            for (int i = opts.Count - 1; i >= 0; i--)
            {
                string t = opts[i].text ?? "";
                if (IsVanilla(t)) continue;
                if (!Difficulty.Entries.Exists(e => e.Name == t)) opts.RemoveAt(i);
            }
            foreach (var e in Difficulty.Entries)
            {
                bool has = false;
                for (int i = 0; i < opts.Count; i++) if (opts[i].text == e.Name) has = true;
                if (!has) opts.Add(new Dropdown.OptionData(e.Name));
            }

            int v = _diffDrop.value;
            string sel = v >= 0 && v < opts.Count ? opts[v].text : "";
            var picked = Difficulty.Entries.Find(e => e.Name == sel);
            if (picked != null)
            {
                Difficulty.ActivePref.Value = picked.Name;
                MelonPreferences.Save();
                int baseIdx = IndexOf(opts, picked.BaseOption);
                if (baseIdx >= 0) _diffDrop.value = baseIdx;   // the game runs on its own difficulty underneath
            }
            else if (Difficulty.ActivePref.Value != "")
            {
                var act = Difficulty.Entries.Find(e => e.Name == Difficulty.ActivePref.Value);
                if (act == null || IndexOf(opts, act.BaseOption) != v)
                {
                    Difficulty.ActivePref.Value = "";
                    MelonPreferences.Save();
                }
            }

            if (Difficulty.ActivePref.Value != "" && _diffDrop.captionText != null)
            {
                _diffDrop.captionText.text = Difficulty.ActivePref.Value;
                _diffDrop.captionText.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
        }

        static bool IsVanilla(string t)
        {
            t = t.ToUpperInvariant();
            return t == "EASY" || t == "NORMAL" || t == "HARD" || t == "EXTREME" || t == "PRACTICE" || t == "PRACTISE";
        }

        static int IndexOf(Il2CppSystem.Collections.Generic.List<Dropdown.OptionData> opts, string text)
        {
            for (int i = 0; i < opts.Count; i++) if ((opts[i].text ?? "").ToUpperInvariant() == text) return i;
            return -1;
        }
    }
}
