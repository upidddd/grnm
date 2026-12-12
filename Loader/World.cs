using System;
using System.Collections.Generic;
using System.Reflection;
using Il2Cpp;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityStandardAssets.Characters.FirstPerson;
using Object = UnityEngine.Object;

namespace GrannyModding
{
    /// <summary>The game objects behind the API, looked up once per scene.</summary>
    internal static class Refs
    {
        public static EnemyAIGranny Ai;
        public static FirstPersonController_Egen Fpc;
        public static InventoryController Inventory;
        public static startNewDay NewDay;
        static float _next;

        public static void Clear() { Ai = null; Fpc = null; Inventory = null; NewDay = null; _next = 0; }

        public static void Refresh()
        {
            if (!Granny.InHouse || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            if (Ai == null) Ai = Object.FindObjectOfType<EnemyAIGranny>();
            if (Fpc == null) Fpc = Object.FindObjectOfType<FirstPersonController_Egen>();
            if (Inventory == null) Inventory = Object.FindObjectOfType<InventoryController>();
            if (NewDay == null) NewDay = Object.FindObjectOfType<startNewDay>();
        }
    }

    /// <summary>A value several mods may change: the last one wins, and it is released when its mod is switched off.</summary>
    internal class Override
    {
        readonly List<KeyValuePair<GrannyMod, float>> _items = new List<KeyValuePair<GrannyMod, float>>();
        public bool Active => _items.Count > 0;
        public float Value => _items[_items.Count - 1].Value;
        public void Set(GrannyMod owner, float value) { Release(owner); _items.Add(new KeyValuePair<GrannyMod, float>(owner, value)); }
        public void Release(GrannyMod owner) => _items.RemoveAll(i => i.Key == owner);
    }

    /// <summary>Her: position, speed, what she is doing. (Scene helpers are in the same class.)</summary>
    public static partial class Granny
    {
        internal static readonly Override SpeedOverride = new Override();
        internal static readonly Override FreezeOverride = new Override();

        /// <summary>The game's own script, for anything the API doesn't cover. Null outside the house.</summary>
        public static EnemyAIGranny Raw => Refs.Ai;
        public static bool Exists => Refs.Ai != null && Refs.Ai.gameObject.activeInHierarchy;
        public static Transform Transform => Exists ? Refs.Ai.transform : null;
        public static Vector3 Position => Exists ? Refs.Ai.transform.position : Vector3.zero;
        public static bool CanSeePlayer => Exists && Refs.Ai.seePlayer;
        public static bool IsFrozen => FreezeOverride.Active || (Exists && Refs.Ai.freeze);
        public static float Speed => Exists && Refs.Ai.navComponent != null ? Refs.Ai.navComponent.speed : 0f;
        public static float DistanceToPlayer => Exists && Player.Exists ? Vector3.Distance(Position, Player.Position) : float.MaxValue;

        /// <summary>Make her walk and run at this speed until ResetSpeed.</summary>
        public static void SetSpeed(GrannyMod owner, float speed) => SpeedOverride.Set(owner, speed);
        public static void ResetSpeed(GrannyMod owner) => SpeedOverride.Release(owner);
        public static void Freeze(GrannyMod owner) => FreezeOverride.Set(owner, 1f);
        public static void Unfreeze(GrannyMod owner) => FreezeOverride.Release(owner);

        /// <summary>Move her to the nearest walkable spot.</summary>
        public static void Teleport(Vector3 position)
        {
            if (!Exists) return;
            var nav = Refs.Ai.navComponent;
            if (nav != null && nav.enabled && NavMesh.SamplePosition(position, out var hit, 4f, NavMesh.AllAreas)) nav.Warp(hit.position);
            else Refs.Ai.transform.position = position;
        }

        /// <summary>Send her to look at a place, as if she heard something there.</summary>
        public static void GoTo(Vector3 position)
        {
            if (!Exists) return;
            var nav = Refs.Ai.navComponent;
            if (nav != null && nav.enabled && nav.isOnNavMesh) { nav.isStopped = false; nav.SetDestination(position); }
        }

        internal static bool PlayerHidden
        {
            get
            {
                var g = Refs.Ai;
                return g != null && (g.playerHiding || g.playerHidingUnderBed || g.playerHidingInCoffin || g.playerHidingInCoffinBackyard
                    || g.playerHidingInCar || g.hidingUnderBed1 || g.hidingUnderBed2 || g.hidingUnderBed3
                    || g.hidingInCoffin4 || g.hidingInCoffinBY || g.hidingInCar || g.playerInHole);
            }
        }
    }

    /// <summary>The player.</summary>
    public static class Player
    {
        internal static readonly Override SpeedOverride = new Override();

        public static FirstPersonController_Egen Raw => Refs.Fpc;
        public static bool Exists => Refs.Fpc != null;
        public static Transform Transform => Exists ? Refs.Fpc.transform : null;
        public static Vector3 Position => Exists ? Refs.Fpc.transform.position : Vector3.zero;
        public static Camera Camera => Camera.main;

        /// <summary>The point on the floor you stand on (Position is the middle of your body).</summary>
        public static Vector3 Feet
        {
            get
            {
                if (!Exists) return Vector3.zero;
                var cc = Refs.Fpc.GetComponent<CharacterController>();
                if (cc == null) return Position;
                var t = Refs.Fpc.transform;
                var p = t.TransformPoint(cc.center);        // the capsule is not centred on the object
                p.y -= cc.height * t.lossyScale.y * 0.5f;
                return p;
            }
        }
        public static bool IsCrouching => Exists && Refs.Fpc.playerCrouch;
        public static bool IsHidden => Granny.PlayerHidden;
        public static bool IsCaught => Refs.Ai != null && Refs.Ai.playerGetCaught;
        /// <summary>Out of bed and in control.</summary>
        public static bool IsAwake => Granny.InHouse && Granny.SceneTime > 3f && Exists && Refs.Fpc.enabled
            && !(Refs.NewDay != null && Refs.NewDay.playerInBed != null && Refs.NewDay.playerInBed.activeInHierarchy);

        public static void Teleport(Vector3 position)
        {
            if (!Exists) return;
            var cc = Refs.Fpc.GetComponent<CharacterController>();
            bool on = cc != null && cc.enabled;
            if (on) cc.enabled = false;           // a CharacterController ignores position changes while enabled
            Refs.Fpc.transform.position = position;
            if (on) cc.enabled = true;
        }

        public static void SetSpeed(GrannyMod owner, float walkSpeed) => SpeedOverride.Set(owner, walkSpeed);
        public static void ResetSpeed(GrannyMod owner) => SpeedOverride.Release(owner);

        /// <summary>Is the point within this angle of the centre of the screen?</summary>
        public static bool IsLookingAt(Vector3 point, float maxAngle = 20f)
        {
            var c = Camera;
            return c != null && Vector3.Angle(c.transform.forward, point - c.transform.position) <= maxAngle;
        }
    }

    public class Item
    {
        /// <summary>The game's tag: "exitkey", "hammer", "teddy"...</summary>
        public string Name;
        public GameObject Object;
        public Vector3 Position => Object != null ? Object.transform.position : Vector3.zero;
    }

    /// <summary>Things lying in the house and the thing in your hand.</summary>
    public static class Items
    {
        static PropertyInfo[] _have;
        static Dictionary<string, PropertyInfo> _handObjects;
        // names the inventory script uses that differ from the item tags
        static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        { { "Hammare", "hammer" }, { "brunnsvev", "brunnsvevpickup" } };

        public static List<Item> All()
        {
            var list = new List<Item>();
            foreach (var tag in Granny.ItemTags)
                foreach (var go in Granny.FindWithTag(tag))
                    if (go != null && go.activeInHierarchy) list.Add(new Item { Name = tag, Object = go });
            return list;
        }

        public static List<Item> Find(string name)
        {
            var list = new List<Item>();
            foreach (var go in Granny.FindWithTag(name))
                if (go != null && go.activeInHierarchy) list.Add(new Item { Name = name, Object = go });
            return list;
        }

        public static void Move(Item item, Vector3 position)
        {
            if (item?.Object == null) return;
            var body = item.Object.GetComponent<Rigidbody>();
            if (body != null) { body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            item.Object.transform.position = position;
        }

        /// <summary>What the player is holding, or null.</summary>
        public static string Held
        {
            get
            {
                var p = HeldProperty();
                if (p == null) return null;
                string raw = p.Name.Substring(4);
                return Aliases.TryGetValue(raw, out var nice) ? nice : raw;
            }
        }

        /// <summary>The held item disappears. Returns its name, or null if the hand was empty.</summary>
        public static string TakeAway()
        {
            var p = HeldProperty();
            if (p == null) return null;
            string name = Held;
            p.SetValue(Refs.Inventory, false);
            if (_handObjects.TryGetValue(p.Name.Substring(4), out var op) && op.GetValue(Refs.Inventory) is GameObject go && go != null) go.SetActive(false);
            return name;
        }

        static PropertyInfo HeldProperty()
        {
            if (Refs.Inventory == null) return null;
            if (_have == null)
            {
                var have = new List<PropertyInfo>();
                _handObjects = new Dictionary<string, PropertyInfo>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in typeof(InventoryController).GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (p.PropertyType == typeof(bool) && p.Name.StartsWith("have") && !p.Name.Contains("Seen") && p.CanWrite) have.Add(p);
                    else if (p.PropertyType == typeof(GameObject)) _handObjects[p.Name] = p;
                }
                _have = have.ToArray();
            }
            foreach (var p in _have) if ((bool)p.GetValue(Refs.Inventory)) return p;
            return null;
        }
    }

    /// <summary>Days, restart, game over.</summary>
    public static class Game
    {
        public static string Scene => Granny.Scene;
        public static bool InHouse => Granny.InHouse;
        /// <summary>Custom difficulty picked in Options, or "".</summary>
        public static string Difficulty => GrannyModding.Difficulty.ActivePref?.Value ?? "";

        /// <summary>Current day, 1..5. 0 outside the house.</summary>
        public static int Day
        {
            get => Refs.NewDay != null ? Mathf.RoundToInt(Refs.NewDay.daysCounter) : 0;
            set { if (Refs.NewDay != null) Refs.NewDay.daysCounter = value; }
        }

        public static void Restart() => SceneManager.LoadScene("Scene");
        public static void MainMenu() => SceneManager.LoadScene("Menu");

        /// <summary>Granny appears in front of you and hits. Does nothing while a godmode mod is on.</summary>
        public static void KillPlayer()
        {
            var g = Refs.Ai;
            if (g == null || !Player.Exists || Granny.GetFlag("godmode") || g.playerGetCaught || g.PlayerDead) return;
            var p = Player.Transform;
            Granny.Teleport(p.position + p.forward * 0.9f);
            g.transform.LookAt(new Vector3(p.position.x, g.transform.position.y, p.position.z));
            g.seePlayer = true; g.huntPlayer = true; g.attackingPlayer = true;
            g.StartCoroutine(g.Playercaught());
        }
    }
}
