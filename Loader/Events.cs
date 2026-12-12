using System;
using UnityEngine;

namespace GrannyModding
{
    // watches the game every frame and calls the mods' event methods; applies speed / freeze overrides
    public partial class ModLoader
    {
        bool _wasInBed, _started, _caught, _hidden, _chasing, _escaped;
        string _held, _previousScene = "";
        float _lastSeen;

        void ApiSceneLoaded(string scene)
        {
            Refs.Clear();
            _wasInBed = _caught = _hidden = _chasing = false;
            _held = null;
            _grannySaved = false; _playerSaved = -1f;
            HudClear();
            if (scene == "Scene") { _started = false; _escaped = false; }
            // the car / door endings load EndScene
            bool escapedByScene = scene == "EndScene" && _previousScene == "Scene" && !_escaped;
            _previousScene = scene;
            if (escapedByScene) { _escaped = true; Each(m => m.RaiseEscaped(), "OnEscaped"); }
        }

        void ApiUpdate()
        {
            if (!Granny.InHouse) return;
            Refs.Refresh();
            try { ApplyOverrides(); } catch (Exception ex) { ReportOnce("overrides", ex); }
            try { Watch(); } catch (Exception ex) { ReportOnce("events", ex); }
        }

        void Watch()
        {
            // a new day = you were in bed and now you are up (pausing the game must not count)
            var bed = Refs.NewDay != null ? Refs.NewDay.playerInBed : null;
            if (bed != null && bed.activeInHierarchy) _wasInBed = true;
            bool awake = Player.IsAwake;
            if (awake && (!_started || _wasInBed))
            {
                _wasInBed = false;
                if (!_started) { _started = true; Each(m => m.RaiseGameStarted(), "OnGameStarted"); }
                int day = Game.Day;
                Each(m => m.RaiseDayStarted(day), "OnDayStarted");
            }

            bool caught = Player.IsCaught;
            if (caught && !_caught) Each(m => m.RaiseCaught(), "OnPlayerCaught");
            _caught = caught;

            if (!_escaped && Refs.Ai != null && Refs.Ai.PlayerEscaped) { _escaped = true; Each(m => m.RaiseEscaped(), "OnEscaped"); }

            if (!awake) return;   // the bed animation toggles things we would mistake for events

            string held = Items.Held;
            if (held != _held)
            {
                string old = _held;
                _held = held;
                if (old != null) Each(m => m.RaiseDropped(old), "OnItemDropped");
                if (held != null) Each(m => m.RaisePickedUp(held), "OnItemPickedUp");
            }

            bool hidden = Player.IsHidden;
            if (hidden != _hidden)
            {
                _hidden = hidden;
                Each(m => m.RaiseHidden(hidden), "OnPlayerHid");
            }

            if (Granny.CanSeePlayer) _lastSeen = Time.time;
            bool chasing = Granny.CanSeePlayer || (_chasing && Time.time - _lastSeen < 3f);
            if (chasing != _chasing)
            {
                _chasing = chasing;
                Each(m => m.RaiseChase(chasing), "OnChase");
            }
        }

        bool _grannySaved;
        float _walk, _follow, _vary, _navSpeed, _navAccel, _playerSaved = -1f;
        bool _froze;

        void ApplyOverrides()
        {
            var g = Refs.Ai;
            if (g != null)
            {
                var nav = g.navComponent;
                if (Granny.SpeedOverride.Active)
                {
                    if (!_grannySaved)
                    {
                        _grannySaved = true;
                        _walk = g.walkSpeed; _follow = g.grannysFollowSpeed; _vary = g.grannysVarSpeed;
                        if (nav != null) { _navSpeed = nav.speed; _navAccel = nav.acceleration; }
                    }
                    float s = Granny.SpeedOverride.Value;
                    g.walkSpeed = s; g.grannysFollowSpeed = s; g.grannysVarSpeed = s;
                    if (nav != null) { nav.speed = s; nav.acceleration = Mathf.Max(_navAccel, s * 6f); }
                }
                else if (_grannySaved)
                {
                    _grannySaved = false;
                    g.walkSpeed = _walk; g.grannysFollowSpeed = _follow; g.grannysVarSpeed = _vary;
                    if (nav != null) { nav.speed = _navSpeed; nav.acceleration = _navAccel; }
                }

                bool freeze = Granny.FreezeOverride.Active;
                if (freeze) { g.enabled = false; if (nav != null && nav.enabled && nav.isOnNavMesh) nav.isStopped = true; _froze = true; }
                else if (_froze) { _froze = false; g.enabled = true; if (nav != null && nav.enabled && nav.isOnNavMesh) nav.isStopped = false; }
            }

            var p = Refs.Fpc;
            if (p == null) return;
            if (Player.SpeedOverride.Active)
            {
                if (_playerSaved < 0) _playerSaved = p.m_WalkSpeed;
                p.m_WalkSpeed = Player.SpeedOverride.Value;
            }
            else if (_playerSaved >= 0) { p.m_WalkSpeed = _playerSaved; _playerSaved = -1f; }
        }

        void ReleaseMod(GrannyMod mod)
        {
            Granny.SpeedOverride.Release(mod);
            Granny.FreezeOverride.Release(mod);
            Player.SpeedOverride.Release(mod);
            HudRelease(mod);
            Difficulty.ReleaseOwner(mod);
            mod.ForgetHandlers();
        }

        void ReportOnce(string what, Exception ex)
        {
            if (Time.unscaledTime - _lastErr < 5f) return;
            _lastErr = Time.unscaledTime;
            LoggerInstance.Warning(what + ": " + ex.Message);
        }
    }
}
