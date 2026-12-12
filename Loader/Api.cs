using System;
using System.Collections.Generic;
using System.IO.Compression;
using MelonLoader;

namespace GrannyModding
{
    /// <summary>Base class of every .grnm mod. Override what you need.</summary>
    public abstract partial class GrannyMod
    {
        public ModContext Ctx { get; internal set; }
        public bool Enabled { get; internal set; }

        /// <summary>Mod switched on (at startup or from the Mods menu).</summary>
        public virtual void OnEnable() { }
        /// <summary>Mod switched off: undo everything it changed.</summary>
        public virtual void OnDisable() { }
        public virtual void OnUpdate() { }
        public virtual void OnLateUpdate() { }
        public virtual void OnFixedUpdate() { }
        public virtual void OnGUI() { }
        public virtual void OnSceneLoaded(string sceneName) { }
        /// <summary>The game is closing.</summary>
        public virtual void OnQuit() { }

        // ───── game events ─────
        /// <summary>You got out of bed for the first time in this run.</summary>
        public virtual void OnGameStarted() { }
        /// <summary>You got out of bed: every new day, including the first.</summary>
        public virtual void OnDayStarted(int day) { }
        public virtual void OnPlayerCaught() { }
        /// <summary>You got out of the house.</summary>
        public virtual void OnEscaped() { }
        public virtual void OnItemPickedUp(string item) { }
        public virtual void OnItemDropped(string item) { }
        public virtual void OnPlayerHid() { }
        public virtual void OnPlayerLeftHiding() { }
        /// <summary>Granny saw you.</summary>
        public virtual void OnChaseStarted() { }
        /// <summary>She has not seen you for a few seconds.</summary>
        public virtual void OnChaseEnded() { }
    }

    /// <summary>What the loader gives a mod: identity, logger, Harmony, settings and files from its .grnm.</summary>
    public class ModContext
    {
        public ModInfo Info { get; internal set; }
        public MelonLogger.Instance Log { get; internal set; }
        public HarmonyLib.Harmony Harmony { get; internal set; }
        public MelonPreferences_Category Prefs { get; internal set; }
        internal string PackagePath;

        /// <summary>Read a file packed in the mod, e.g. "assets/picture.jpg".</summary>
        public byte[] GetResource(string path)
        {
            using var zip = ZipFile.OpenRead(PackagePath);
            var e = zip.GetEntry(path.Replace('\\', '/'));
            if (e == null) return null;
            using var s = e.Open();
            using var ms = new System.IO.MemoryStream();
            s.CopyTo(ms);
            return ms.ToArray();
        }
    }

    /// <summary>mod.json</summary>
    public class ModInfo
    {
        public string id;
        public string name;
        public string version = "1.0";
        public string author = "";
        public string description = "";
        public string dll = "mod.dll";
    }

    /// <summary>Shared game state and helpers for mods.</summary>
    public static partial class Granny
    {
        /// <summary>Current scene: SplashScreen, Menu, ForestScene, Scene (the house), EndScene.</summary>
        public static string Scene { get; internal set; } = "";
        public static float SceneTime { get; internal set; }
        public static bool InHouse => Scene == "Scene";
        /// <summary>Multiply IMGUI sizes by this: 1 at 1080p, 2 when rendering at 4K.</summary>
        public static float UiScale => UnityEngine.Mathf.Max(1f, UnityEngine.Screen.height / 1080f);

        /// <summary>Unity tags of every item the player can pick up.</summary>
        public static readonly string[] ItemTags =
        {
            "exitkey", "safekey", "weaponkey", "hanglockkey", "specialkey", "playhousekey", "carkey",
            "rustypadlockkey", "spiderkey", "dpadlockCode",
            "hammer", "avbitare", "wrench", "screwdriver", "chaincutter", "crowbur", "woodenstick",
            "shotgun", "shotgunp1", "shotgunp2", "shotgunp3", "ammo", "armborst", "arrow",
            "teddy", "book", "meat", "melon", "vas", "vas2", "planka", "gascan", "battery", "carbattery",
            "sparkplug", "brunnsvevpickup", "wheelcrank", "topplock", "kugg1", "kugg2", "stortkugg",
            "tb1", "tb2", "tb3", "tb4", "tavelbitar", "pepperspray", "pepper", "remotecontrol",
            "flashlight", "birdseed", "freezetrap"
        };

        // simple flags mods can share ("godmode", "menu_open", ...)
        static readonly Dictionary<string, bool> _flags = new Dictionary<string, bool>();
        public static void SetFlag(string name, bool value) => _flags[name] = value;
        public static bool GetFlag(string name) => _flags.TryGetValue(name, out var v) && v;

        public static UnityEngine.GameObject[] FindWithTag(string tag)
        {
            try
            {
                var arr = UnityEngine.GameObject.FindGameObjectsWithTag(tag);
                if (arr == null) return Array.Empty<UnityEngine.GameObject>();
                var res = new UnityEngine.GameObject[arr.Length];
                for (int i = 0; i < arr.Length; i++) res[i] = arr[i];
                return res;
            }
            catch { return Array.Empty<UnityEngine.GameObject>(); }
        }
    }

    /// <summary>Extra entries in Options → Difficulty.</summary>
    public static class Difficulty
    {
        internal class Entry { public string Name; public string BaseOption; public GrannyMod Owner; }
        internal static readonly List<Entry> Entries = new List<Entry>();
        internal static MelonPreferences_Entry<string> ActivePref;

        /// <param name="name">Shown in the dropdown, e.g. "GRANNY DRZ".</param>
        /// <param name="baseOption">Vanilla difficulty the game runs underneath: EASY, NORMAL, HARD, EXTREME.</param>
        public static void Register(GrannyMod owner, string name, string baseOption)
        {
            if (Entries.Exists(e => e.Name == name)) return;
            Entries.Add(new Entry { Name = name, BaseOption = baseOption.ToUpperInvariant(), Owner = owner });
        }

        internal static void ReleaseOwner(GrannyMod owner) => Entries.RemoveAll(e => e.Owner == owner);

        public static void Unregister(string name)
        {
            Entries.RemoveAll(e => e.Name == name);
            if (ActivePref != null && ActivePref.Value == name) { ActivePref.Value = ""; MelonPreferences.Save(); }
        }

        /// <summary>True while this custom difficulty is the selected one.</summary>
        public static bool IsActive(string name) => ActivePref != null && ActivePref.Value == name;
    }
}
