using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(GrannyModding.ModLoader), "GrannyModLoader", "1.0.10", "local")]
[assembly: MelonGame("DVloper", "Granny")]

namespace GrannyModding
{
    /// <summary>Loads .grnm packages and .cs scripts from the GrannyMods folder and runs them.</summary>
    public partial class ModLoader : MelonMod
    {
        internal class LoadedMod
        {
            public ModInfo Info;
            public string Path;
            public GrannyMod Instance;     // null if it failed to load
            public string Error;
            public MelonPreferences_Entry<bool> EnabledPref;
            public DateTime Stamp;         // to notice that the file changed
            public bool IsScript;
        }

        internal static ModLoader Inst;
        internal readonly List<LoadedMod> Mods = new List<LoadedMod>();
        MelonPreferences_Category _cat;

        public override void OnInitializeMelon()
        {
            Inst = this;
            _cat = MelonPreferences.CreateCategory("GrannyModLoader");
            Difficulty.ActivePref = _cat.CreateEntry("ActiveDifficulty", "");

            _modsDir = Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "GrannyMods");
            Directory.CreateDirectory(_modsDir);
            foreach (var file in ModFiles()) Mods.Add(LoadFile(file));

            LoggerInstance.Msg($"{Mods.Count} mod(s) found");
            foreach (var m in Mods)
                if (m.Instance != null && m.EnabledPref.Value) SetEnabled(m, true);
        }

        MelonPreferences_Entry<bool> EnabledPref(string id) => _cat.GetEntry<bool>("enabled_" + id) ?? _cat.CreateEntry("enabled_" + id, true);

        LoadedMod LoadPackage(string file)
        {
            var lm = new LoadedMod { Path = file, Stamp = File.GetLastWriteTimeUtc(file) };
            try
            {
                byte[] dll;
                using (var zip = ZipFile.OpenRead(file))
                {
                    var je = zip.GetEntry("mod.json") ?? throw new Exception("mod.json missing");
                    using (var r = new StreamReader(je.Open()))
                    {
                        // the plain message names a line and a position, but not the file
                        try { lm.Info = JsonSerializer.Deserialize<ModInfo>(r.ReadToEnd(), new JsonSerializerOptions { IncludeFields = true, PropertyNameCaseInsensitive = true }); }
                        catch (JsonException ex) { throw new Exception("mod.json: " + ex.Message); }
                    }
                    if (lm.Info == null) throw new Exception("mod.json is empty");
                    if (string.IsNullOrEmpty(lm.Info.id)) lm.Info.id = Path.GetFileNameWithoutExtension(file);
                    if (string.IsNullOrEmpty(lm.Info.name)) lm.Info.name = lm.Info.id;
                    if (string.IsNullOrEmpty(lm.Info.dll)) lm.Info.dll = "mod.dll";

                    var de = zip.GetEntry(lm.Info.dll) ?? throw new Exception(lm.Info.dll + " missing");
                    using var s = de.Open(); using var ms = new MemoryStream(); s.CopyTo(ms); dll = ms.ToArray();
                }
                lm.EnabledPref = EnabledPref(lm.Info.id);
                CreateInstance(lm, AssemblyLoadContext.Default.LoadFromStream(new MemoryStream(dll)));
            }
            catch (Exception ex)
            {
                lm.Error = ex.Message;
                if (lm.Info == null) lm.Info = new ModInfo { id = Path.GetFileNameWithoutExtension(file), name = Path.GetFileNameWithoutExtension(file) };
                if (lm.EnabledPref == null) lm.EnabledPref = EnabledPref(lm.Info.id);
                LoggerInstance.Error($"{Path.GetFileName(file)}: {ex}");
            }
            return lm;
        }

        void CreateInstance(LoadedMod lm, Assembly asm)
        {
            Type modType = null;
            Type[] types;
            // the plain message ("one or more types") hides which reference is missing
            try { types = asm.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { throw new Exception(ex.LoaderExceptions[0]?.Message ?? ex.Message); }
            foreach (var t in types)
                if (!t.IsAbstract && typeof(GrannyMod).IsAssignableFrom(t)) { modType = t; break; }
            if (modType == null) throw new Exception("no class based on GrannyMod");

            var inst = (GrannyMod)Activator.CreateInstance(modType);
            inst.Ctx = new ModContext
            {
                Info = lm.Info,
                PackagePath = lm.Path,
                Log = new MelonLogger.Instance(lm.Info.name),
                Harmony = new HarmonyLib.Harmony("grnm." + lm.Info.id),
                Prefs = MelonPreferences.CreateCategory("grnm_" + lm.Info.id, lm.Info.name),
            };
            lm.Instance = inst;
            LoggerInstance.Msg($"loaded {lm.Info.name} {lm.Info.version}" + (string.IsNullOrEmpty(lm.Info.author) ? "" : " by " + lm.Info.author));
        }

        internal void SetEnabled(LoadedMod m, bool on)
        {
            if (m.Instance == null) return;
            if (m.Instance.Enabled == on) { m.EnabledPref.Value = on; return; }
            m.EnabledPref.Value = on;
            try
            {
                if (on) { m.Instance.Enabled = true; m.Instance.OnEnable(); if (Granny.Scene != "") m.Instance.OnSceneLoaded(Granny.Scene); }
                else { m.Instance.OnDisable(); m.Instance.Enabled = false; ReleaseMod(m.Instance); }
            }
            catch (Exception ex) { LoggerInstance.Error(m.Info.name + (on ? " OnEnable: " : " OnDisable: ") + ex); }
            MelonPreferences.Save();
        }

        void Each(Action<GrannyMod> a, string what)
        {
            foreach (var m in Mods.ToArray())
            {
                var g = m.Instance;
                if (g == null || !g.Enabled) continue;
                try { a(g); }
                catch (Exception ex)
                {
                    // report once per second at most so a broken mod can't flood the log
                    if (Time.unscaledTime - _lastErr > 1f)
                    {
                        _lastErr = Time.unscaledTime;
                        g.Ctx.Log.Error(what + ": " + ex);
                        if (m.IsScript) ShowError(m.Info.name + ": " + ex.Message);
                    }
                }
            }
        }
        float _lastErr;

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            Granny.Scene = sceneName ?? "";
            Granny.SceneTime = 0;
            MenuSceneLoaded();
            ApiSceneLoaded(Granny.Scene);   // first, so labels set by mods in OnSceneLoaded stay
            Each(g => { g.ForgetDelayed(); g.OnSceneLoaded(Granny.Scene); }, "OnSceneLoaded");
        }

        public override void OnUpdate()
        {
            Granny.SceneTime += Time.unscaledDeltaTime;
            MenuUpdate();
            DifficultyUpdate();
            ApiUpdate();
            Each(g => { g.Tick(); g.OnUpdate(); }, "OnUpdate");
            try { WatchFiles(); } catch (Exception ex) { ReportOnce("reload", ex); }
            if (_errorUntil > 0 && Time.unscaledTime > _errorUntil) { _errorUntil = 0; HudRemove(null, "error"); }
            try { HudUpdate(); } catch (Exception ex) { ReportOnce("hud", ex); }
        }

        public override void OnApplicationQuit() => Each(g => g.OnQuit(), "OnQuit");

        public override void OnLateUpdate() => Each(g => g.OnLateUpdate(), "OnLateUpdate");
        public override void OnFixedUpdate() => Each(g => g.OnFixedUpdate(), "OnFixedUpdate");
        public override void OnGUI() => Each(g => g.OnGUI(), "OnGUI");
    }
}
