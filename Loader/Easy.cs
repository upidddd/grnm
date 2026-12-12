using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace GrannyModding
{
    // One-line helpers, usable from class mods and from single-file scripts.
    public abstract partial class GrannyMod
    {
        // ───── screen and log ─────
        public void Message(string text, float seconds = 3f) => Hud.Message(text, seconds);
        /// <summary>A line that stays on screen; call again with the same id to update it.</summary>
        public void Show(string id, object text, Anchor anchor = Anchor.TopLeft, float size = 30f) => Hud.Label(this, id, text?.ToString(), anchor, size);
        public void Hide(string id) => Hud.Remove(this, id);
        public void Log(object text) => Ctx.Log.Msg(text?.ToString());

        /// <summary>A saved setting: Setting("speed", 5f).Value</summary>
        public MelonPreferences_Entry<T> Setting<T>(string name, T defaultValue) => Ctx.Prefs.GetEntry<T>(name) ?? Ctx.Prefs.CreateEntry(name, defaultValue);

        // ───── figures ─────
        readonly List<Character> _characters = new List<Character>();
        /// <summary>An animated human figure that disappears when the mod is switched off.</summary>
        public Character Spawn(string name = "Character", Color? shirt = null)
        {
            var c = Character.Spawn(name, shirt);
            _characters.RemoveAll(x => !x.Alive);
            _characters.Add(c);
            return c;
        }

        // ───── keys and timers ─────
        class Timer { public float At, Interval; public Action Action; public bool Repeat; }
        readonly List<Timer> _timers = new List<Timer>();
        readonly List<KeyValuePair<KeyCode, Action>> _keys = new List<KeyValuePair<KeyCode, Action>>();
        Action _frame;

        public void OnKey(KeyCode key, Action action) => _keys.Add(new KeyValuePair<KeyCode, Action>(key, action));
        public void EachFrame(Action action) => _frame += action;
        public void Every(float seconds, Action action) => _timers.Add(new Timer { At = Time.time + seconds, Interval = seconds, Action = action, Repeat = true });
        public void After(float seconds, Action action) => _timers.Add(new Timer { At = Time.time + seconds, Action = action });

        // ───── game events ─────
        Action _gameStarts, _caughtEvent, _escapedEvent, _hid, _leftHiding, _chaseStarts, _chaseEnds;
        Action<int> _dayStarts;
        Action<string> _picked, _dropped;

        public void WhenGameStarts(Action action) => _gameStarts += action;
        public void WhenDayStarts(Action<int> action) => _dayStarts += action;
        public void WhenCaught(Action action) => _caughtEvent += action;
        public void WhenEscaped(Action action) => _escapedEvent += action;
        public void WhenPickedUp(Action<string> action) => _picked += action;
        public void WhenDropped(Action<string> action) => _dropped += action;
        public void WhenHid(Action action) => _hid += action;
        public void WhenLeftHiding(Action action) => _leftHiding += action;
        public void WhenChaseStarts(Action action) => _chaseStarts += action;
        public void WhenChaseEnds(Action action) => _chaseEnds += action;

        internal void RaiseGameStarted() { OnGameStarted(); _gameStarts?.Invoke(); }
        internal void RaiseDayStarted(int day) { OnDayStarted(day); _dayStarts?.Invoke(day); }
        internal void RaiseCaught() { OnPlayerCaught(); _caughtEvent?.Invoke(); }
        internal void RaiseEscaped() { OnEscaped(); _escapedEvent?.Invoke(); }
        internal void RaisePickedUp(string item) { OnItemPickedUp(item); _picked?.Invoke(item); }
        internal void RaiseDropped(string item) { OnItemDropped(item); _dropped?.Invoke(item); }
        internal void RaiseHidden(bool hidden) { if (hidden) { OnPlayerHid(); _hid?.Invoke(); } else { OnPlayerLeftHiding(); _leftHiding?.Invoke(); } }
        internal void RaiseChase(bool chasing) { if (chasing) { OnChaseStarted(); _chaseStarts?.Invoke(); } else { OnChaseEnded(); _chaseEnds?.Invoke(); } }

        internal void Tick()
        {
            if (!Granny.GetFlag("menu_open"))
                for (int i = 0; i < _keys.Count; i++) if (Input.GetKeyDown(_keys[i].Key)) _keys[i].Value();
            for (int i = _timers.Count - 1; i >= 0; i--)
            {
                if (i >= _timers.Count) continue;
                var t = _timers[i];
                if (Time.time < t.At) continue;
                if (t.Repeat) t.At = Time.time + t.Interval; else _timers.RemoveAt(i);
                t.Action();
            }
            _frame?.Invoke();
        }

        /// <summary>One-shot timers belong to the scene they were started in.</summary>
        internal void ForgetDelayed() => _timers.RemoveAll(t => !t.Repeat);

        internal void ForgetHandlers()
        {
            _timers.Clear(); _keys.Clear(); _frame = null;
            _gameStarts = _caughtEvent = _escapedEvent = _hid = _leftHiding = _chaseStarts = _chaseEnds = null;
            _dayStarts = null; _picked = _dropped = null;
            foreach (var c in _characters) c.Destroy();
            _characters.Clear();
        }
    }
}
