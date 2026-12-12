using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrannyModding
{
    /// <summary>
    /// An animated human figure for mods ("Man" by Quaternius, CC0, poly.pizza).
    /// Create it with Spawn, move Root, call Play("Walk") and Update every frame.
    /// Animations: Idle, Walk, Run, Jump, Death.
    /// </summary>
    public sealed class Character
    {
        class Clip { public float Fps; public bool Loop; public short[][][] Pos; public sbyte[][][] Normal; public int Frames; }
        class PartData { public string Name; public Color Color; public int Vertices; public int[] Triangles; }
        static PartData[] _parts;
        static Dictionary<string, Clip> _clips;
        static float _scale;

        /// <summary>Height in game units. The house is built big: your eyes are about 3.7 above the floor.</summary>
        public const float Height = 4f;

        class Part { public Mesh Mesh; public Material Material; public Color Color; public Il2CppStructArray<Vector3> V, N; }
        readonly Part[] _meshes;
        Clip _clip;
        string _name = "Idle";
        float _time, _nextMesh;

        public GameObject Root { get; }
        public bool Alive => Root != null;
        public string Playing => _name;
        public bool Visible { get => Alive && Root.activeSelf; set { if (Alive) Root.SetActive(value); } }

        /// <param name="shirt">Another shirt colour, to tell people apart.</param>
        public static Character Spawn(string name = "Character", Color? shirt = null)
        {
            Load();
            return new Character(name, shirt);
        }

        Character(string name, Color? shirt)
        {
            Root = new GameObject(name);
            _meshes = new Part[_parts.Length];
            _clip = _clips["Idle"];
            var shader = Shader.Find("Standard");
            for (int i = 0; i < _parts.Length; i++)
            {
                var d = _parts[i];
                var go = new GameObject(d.Name);
                go.transform.SetParent(Root.transform, false);
                var part = new Part
                {
                    Mesh = new Mesh(),
                    Material = new Material(shader),
                    // plain colours without a texture come out far too bright under the house lights: tone them down
                    Color = Shade(d.Name == "Shirt" && shirt.HasValue ? shirt.Value : d.Color),
                    V = new Il2CppStructArray<Vector3>(d.Vertices),
                    N = new Il2CppStructArray<Vector3>(d.Vertices),
                };
                part.Material.color = part.Color;
                part.Material.SetFloat("_Glossiness", 0f);
                _meshes[i] = part;
                Pose(part, i, 0, 0, 0f);
                var triangles = new Il2CppStructArray<int>(d.Triangles.Length);
                for (int t = 0; t < d.Triangles.Length; t++) triangles[t] = d.Triangles[t];
                part.Mesh.triangles = triangles;
                part.Mesh.bounds = new Bounds(new Vector3(0, 2f, 0), new Vector3(9f, 7f, 9f));
                go.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = part.Material;
            }
        }

        static Color Shade(Color c) => new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, 1f);

        public void Play(string animation)
        {
            if (animation == _name || !_clips.TryGetValue(animation, out var c)) return;
            _name = animation; _clip = c; _time = 0f; _nextMesh = 0f;
        }

        /// <summary>Advance the animation. speed: 1 is normal.</summary>
        public void Update(float speed = 1f)
        {
            if (!Visible) return;
            _time += Time.deltaTime * speed;
            if (Time.unscaledTime < _nextMesh) return;      // 30 times a second is plenty
            _nextMesh = Time.unscaledTime + 0.033f;

            float f = _time * _clip.Fps;
            int a = (int)f, b = a + 1;
            float mix = f - a;
            if (_clip.Loop) { a %= _clip.Frames; b %= _clip.Frames; }
            else { a = Mathf.Min(a, _clip.Frames - 1); b = Mathf.Min(b, _clip.Frames - 1); }
            for (int i = 0; i < _meshes.Length; i++) Pose(_meshes[i], i, a, b, mix);
        }

        /// <summary>Blend the whole figure towards a colour (0 = normal), e.g. a red pulse.</summary>
        public void Tint(Color color, float amount)
        {
            foreach (var p in _meshes) if (p.Material != null) p.Material.color = Color.Lerp(p.Color, color, amount);
        }

        public void Destroy()
        {
            if (Root != null) Object.Destroy(Root);
            foreach (var p in _meshes) { if (p.Mesh != null) Object.Destroy(p.Mesh); if (p.Material != null) Object.Destroy(p.Material); }
        }

        void Pose(Part part, int index, int a, int b, float mix)
        {
            short[] pa = _clip.Pos[a][index], pb = _clip.Pos[b][index];
            sbyte[] na = _clip.Normal[a][index], nb = _clip.Normal[b][index];
            float s0 = _scale * (1f - mix), s1 = _scale * mix, n0 = (1f - mix) / 127f, n1 = mix / 127f;
            for (int v = 0, k = 0; v < _parts[index].Vertices; v++, k += 3)
            {
                part.V[v] = new Vector3(pa[k] * s0 + pb[k] * s1, pa[k + 1] * s0 + pb[k + 1] * s1, pa[k + 2] * s0 + pb[k + 2] * s1);
                part.N[v] = new Vector3(na[k] * n0 + nb[k] * n1, na[k + 1] * n0 + nb[k + 1] * n1, na[k + 2] * n0 + nb[k + 2] * n1);
            }
            part.Mesh.vertices = part.V;
            part.Mesh.normals = part.N;
        }

        static void Load()
        {
            if (_parts != null) return;
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("human.bin");
            using var gz = new GZipStream(s, CompressionMode.Decompress);
            using var r = new BinaryReader(new BufferedStream(gz));
            if (new string(r.ReadChars(4)) != "GHM1") throw new InvalidDataException("human.bin");
            string Text() { int n = r.ReadByte(); return new string(r.ReadChars(n)); }

            var parts = new PartData[r.ReadInt32()];
            for (int i = 0; i < parts.Length; i++)
            {
                var p = new PartData { Name = Text(), Color = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), Vertices = r.ReadInt32() };
                p.Triangles = new int[r.ReadInt32()];
                for (int t = 0; t < p.Triangles.Length; t++) p.Triangles[t] = r.ReadUInt16();
                parts[i] = p;
            }
            _scale = r.ReadSingle() * (Height / 1.76f);      // the file is in metres
            var clips = new Dictionary<string, Clip>();
            int count = r.ReadInt32();
            for (int c = 0; c < count; c++)
            {
                string name = Text();
                var clip = new Clip { Fps = r.ReadSingle(), Frames = r.ReadInt32(), Loop = r.ReadByte() == 1 };
                clip.Pos = new short[clip.Frames][][];
                clip.Normal = new sbyte[clip.Frames][][];
                for (int f = 0; f < clip.Frames; f++)
                {
                    clip.Pos[f] = new short[parts.Length][];
                    clip.Normal[f] = new sbyte[parts.Length][];
                    for (int i = 0; i < parts.Length; i++)
                    {
                        var raw = r.ReadBytes(parts[i].Vertices * 6);
                        var pos = new short[parts[i].Vertices * 3];
                        Buffer.BlockCopy(raw, 0, pos, 0, raw.Length);
                        raw = r.ReadBytes(parts[i].Vertices * 3);
                        var nrm = new sbyte[raw.Length];
                        Buffer.BlockCopy(raw, 0, nrm, 0, raw.Length);
                        clip.Pos[f][i] = pos; clip.Normal[f][i] = nrm;
                    }
                }
                clips[name] = clip;
            }
            _clips = clips;
            _parts = parts;
        }
    }
}
