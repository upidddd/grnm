using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GrannyModding
{
    public enum Anchor { TopLeft, TopCenter, TopRight, Center, BottomLeft, BottomCenter, BottomRight }

    /// <summary>On-screen text in the game's italic serif style. Sizes and margins are in 1080p units.</summary>
    public static class Hud
    {
        /// <summary>Show or update a line that stays on screen (until Remove, a scene change or the mod is switched off).</summary>
        public static void Label(GrannyMod owner, string id, string text, Anchor anchor = Anchor.TopLeft, float size = 30f, Color? color = null)
            => ModLoader.Inst.HudSet(owner, id, text, anchor, size, color ?? Color.white);

        public static void Remove(GrannyMod owner, string id) => ModLoader.Inst.HudRemove(owner, id);

        /// <summary>Big text in the upper middle of the screen for a few seconds.</summary>
        public static void Message(string text, float seconds = 3f, Color? color = null)
            => ModLoader.Inst.HudMessage(text, seconds, color ?? Color.white);
    }

    public partial class ModLoader
    {
        class HudLine
        {
            public GrannyMod Owner; public string Id, Text; public Anchor Anchor; public float Size; public Color Color;
            public bool Dirty = true; public RectTransform Root; public readonly List<RawImage> Glyphs = new List<RawImage>();
        }

        readonly List<HudLine> _hud = new List<HudLine>();
        GameObject _hudCanvas;
        float _messageUntil;

        internal void HudSet(GrannyMod owner, string id, string text, Anchor anchor, float size, Color color)
        {
            var line = _hud.Find(l => l.Owner == owner && l.Id == id);
            if (line == null) { line = new HudLine { Owner = owner, Id = id }; _hud.Add(line); }
            else if (line.Text == text && line.Anchor == anchor && line.Size == size && line.Color == color) return;
            line.Text = text ?? ""; line.Anchor = anchor; line.Size = size; line.Color = color; line.Dirty = true;
        }

        internal void HudRemove(GrannyMod owner, string id)
        {
            foreach (var l in _hud) if (l.Owner == owner && l.Id == id && l.Root != null) Object.Destroy(l.Root.gameObject);
            _hud.RemoveAll(l => l.Owner == owner && l.Id == id);
        }

        internal void HudMessage(string text, float seconds, Color color)
        {
            _messageUntil = Time.unscaledTime + seconds;
            HudSet(null, "message", text, Anchor.Center, 58f, color);
        }

        void HudRelease(GrannyMod owner)
        {
            foreach (var l in _hud) if (l.Owner == owner && l.Root != null) Object.Destroy(l.Root.gameObject);
            _hud.RemoveAll(l => l.Owner == owner);
        }

        void HudClear()
        {
            foreach (var l in _hud) if (l.Root != null) Object.Destroy(l.Root.gameObject);
            _hud.Clear();
        }

        void HudUpdate()
        {
            if (_messageUntil > 0 && Time.unscaledTime > _messageUntil) { _messageUntil = 0; HudRemove(null, "message"); }
            if (_hud.Count == 0) return;
            LoadFont();
            if (_hudCanvas == null)
            {
                _hudCanvas = new GameObject("GrannyHud");
                var canvas = _hudCanvas.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 500;
                var scaler = _hudCanvas.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 1f;
                foreach (var l in _hud) { l.Root = null; l.Glyphs.Clear(); l.Dirty = true; }
            }
            foreach (var l in _hud) if (l.Dirty) Draw(l);
        }

        // glyph pictures are reused, so a timer that changes every frame costs almost nothing
        void Draw(HudLine l)
        {
            l.Dirty = false;
            if (l.Root == null) { l.Root = NewRect("hud_" + l.Id, _hudCanvas.transform); l.Glyphs.Clear(); }

            Vector2 anchor; float align; Vector2 pos;
            switch (l.Anchor)
            {
                case Anchor.TopCenter: anchor = new Vector2(0.5f, 1f); align = 0.5f; pos = new Vector2(0, -50); break;
                case Anchor.TopRight: anchor = new Vector2(1f, 1f); align = 1f; pos = new Vector2(-40, -50); break;
                case Anchor.Center: anchor = new Vector2(0.5f, 0.5f); align = 0.5f; pos = new Vector2(0, 170); break;
                case Anchor.BottomLeft: anchor = new Vector2(0f, 0f); align = 0f; pos = new Vector2(40, 60); break;
                case Anchor.BottomCenter: anchor = new Vector2(0.5f, 0f); align = 0.5f; pos = new Vector2(0, 60); break;
                case Anchor.BottomRight: anchor = new Vector2(1f, 0f); align = 1f; pos = new Vector2(-40, 60); break;
                default: anchor = new Vector2(0f, 1f); align = 0f; pos = new Vector2(40, -50); break;
            }
            var lines = l.Text.Split('\n');
            float step = l.Size * 1.25f;
            // bottom anchors grow upwards
            if (anchor.y == 0f) pos.y += step * (lines.Length - 1);
            Place(l.Root, anchor, new Vector2(0.5f, 0.5f), pos, Vector2.zero);

            float k = l.Size / FontPx, tw = _fontTex.width, th = _fontTex.height;
            int used = 0;
            for (int row = 0; row < lines.Length; row++)
            {
                float width = 0;
                foreach (var ch in lines[row]) width += (_glyphs.TryGetValue(ch, out var g0) ? g0.Value : _glyphs['?'].Value) * k;
                float pen = -width * align;
                foreach (var ch in lines[row])
                {
                    if (!_glyphs.TryGetValue(ch, out var g)) g = _glyphs['?'];
                    if (ch != ' ')
                    {
                        if (used == l.Glyphs.Count)
                        {
                            var rt = NewRect("g", l.Root);
                            var made = rt.gameObject.AddComponent<RawImage>();
                            made.texture = _fontTex; made.raycastTarget = false;
                            l.Glyphs.Add(made);
                        }
                        var raw = l.Glyphs[used++];
                        raw.gameObject.SetActive(true);
                        raw.color = l.Color;
                        int col = g.Key % Columns, line = g.Key / Columns;
                        raw.uvRect = new Rect(col * Cell / tw, 1f - (line + 1) * Cell / th, Cell / tw, Cell / th);
                        Place(raw.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f),
                            new Vector2(pen - 12f * k, 34f * k - row * step), new Vector2(Cell * k, Cell * k));
                    }
                    pen += g.Value * k;
                }
            }
            for (int i = used; i < l.Glyphs.Count; i++) l.Glyphs[i].gameObject.SetActive(false);
        }
    }
}
