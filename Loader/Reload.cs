using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Loader;
using UnityEngine;

namespace GrannyModding
{
    // Script mods (.cs) and live reloading: save a file and the running game picks it up.
    public partial class ModLoader
    {
        string _modsDir;
        float _nextWatch;

        IEnumerable<string> ModFiles() => Directory.GetFiles(_modsDir)
            .Where(f => f.EndsWith(".grnm", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));

        LoadedMod LoadFile(string file)
            => file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ? LoadScript(file) : LoadPackage(file);

        LoadedMod LoadScript(string file)
        {
            string id = Path.GetFileNameWithoutExtension(file);
            var lm = new LoadedMod { Path = file, Stamp = File.GetLastWriteTimeUtc(file), IsScript = true, Info = new ModInfo { id = id, name = id } };
            try
            {
                string source = File.ReadAllText(file);
                var head = ScriptCompiler.Header(source);
                if (head.TryGetValue("name", out var v)) lm.Info.name = v;
                if (head.TryGetValue("author", out v)) lm.Info.author = v;
                if (head.TryGetValue("version", out v)) lm.Info.version = v;
                lm.Info.description = head.TryGetValue("description", out v) ? v : Path.GetFileName(file);
                lm.EnabledPref = EnabledPref(lm.Info.id);

                var dll = ScriptCompiler.Compile(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, Path.GetFileName(file), source, out var error);
                if (dll == null) throw new Exception(error);
                CreateInstance(lm, AssemblyLoadContext.Default.LoadFromStream(new MemoryStream(dll)));
            }
            catch (Exception ex)
            {
                lm.Error = ex.Message;
                if (lm.EnabledPref == null) lm.EnabledPref = EnabledPref(lm.Info.id);
                LoggerInstance.Error($"{Path.GetFileName(file)}: {ex.Message}");
            }
            return lm;
        }

        void Unload(LoadedMod m)
        {
            var g = m.Instance;
            if (g == null) return;
            if (g.Enabled)
            {
                try { g.OnDisable(); } catch (Exception ex) { LoggerInstance.Error(m.Info.name + " OnDisable: " + ex); }
                g.Enabled = false;
                ReleaseMod(g);
            }
            try { g.Ctx.Harmony.UnpatchSelf(); } catch (Exception ex) { LoggerInstance.Warning("unpatch " + m.Info.name + ": " + ex.Message); }
            m.Instance = null;
        }

        void WatchFiles()
        {
            if (_modsDir == null || Time.unscaledTime < _nextWatch) return;
            _nextWatch = Time.unscaledTime + 1f;
            bool changed = false;

            foreach (var m in Mods.ToList())
                if (!File.Exists(m.Path)) { Unload(m); Mods.Remove(m); changed = true; }

            foreach (var file in ModFiles().ToList())
            {
                var stamp = File.GetLastWriteTimeUtc(file);
                if ((DateTime.UtcNow - stamp).TotalSeconds < 0.5) continue;   // still being written
                var old = Mods.Find(x => x.Path == file);
                if (old != null && old.Stamp == stamp) continue;

                int at = old != null ? Mods.IndexOf(old) : Mods.Count;
                if (old != null) { Unload(old); Mods.RemoveAt(at); }
                var fresh = LoadFile(file);
                Mods.Insert(at, fresh);
                if (fresh.Instance != null && fresh.EnabledPref.Value) SetEnabled(fresh, true);
                changed = true;

                if (fresh.Error == null) HudMessage(fresh.Info.name + (old == null ? " - new mod" : " - reloaded"), 2.5f, Color.white);
                else ShowError(fresh.Info.name + ": " + fresh.Error);
            }
            if (changed) RebuildMenu();
        }

        float _errorUntil;

        void ShowError(string text)
        {
            if (text.Length > 110) text = text.Substring(0, 110) + "...";
            _errorUntil = Time.unscaledTime + 8f;
            HudSet(null, "error", text, Anchor.BottomCenter, 28f, new Color(1f, 0.45f, 0.4f));
        }
    }
}
