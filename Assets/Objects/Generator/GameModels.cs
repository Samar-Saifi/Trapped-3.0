using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CCGD.Editor
{
    /// <summary>
    /// The studio's 3D models, ready to place. process_model and library_use leave each model in
    /// ArtSource/models/&lt;name&gt;/ (FBX LODs, texture maps named by role, textures.json, meta.json); Import brings it
    /// into Assets/Game/Models/&lt;name&gt;/ as &lt;name&gt;.prefab with URP Lit materials made from those maps: a LODGroup
    /// over the LODs for a prop, or for a character the rigged model with an Animator whose states are its clips
    /// (idle, walk, run ...). The scene builder places them with Place, which returns null when a model isn't there,
    /// so the procedural version stays as the fallback. This folder belongs to the studio: it is kept current at the
    /// start of every build, so changes made here are replaced.
    /// </summary>
    public static class GameModels
    {
        public const string Root = "Assets/Game/Models";
        // Unity skips dot files; its presence marks a folder as the studio's (GameModelImport only touches those)
        public const string Stamp = ".ccgd-import";
        // a new number re-imports every model
        const int Version = 1;
        static bool imported;

        static string Project => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        static string Source => Path.Combine(Project, "ArtSource", "models");

        [Serializable] class Report { public bool armature; public float[] size_m; }
        [Serializable] class Meta { public string source; public Report report; }
        [Serializable] public class MaterialMaps
        {
            public string material, basecolor, normal, metallicgloss, emissionmap, alpha;
            public float[] color, emission;
            public float metallic, smoothness;
        }
        [Serializable] class Maps { public MaterialMaps[] materials; }

        /// <summary>The models in the game, by name.</summary>
        public static string[] Names()
        {
            EnsureImported();
            return Directory.Exists(Root) ? Directory.GetDirectories(Root).Select(Path.GetFileName).Where(n => Prefab(n, false) != null).OrderBy(n => n).ToArray() : new string[0];
        }

        /// <summary>The model's prefab, or null when the game has no model of that name.</summary>
        public static GameObject Prefab(string name) => Prefab(name, true);

        static GameObject Prefab(string name, bool ensure)
        {
            if (ensure) EnsureImported();
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/{name}/{name}.prefab");
        }

        /// <summary>
        /// Puts the model under <paramref name="parent"/> at a local position, turned <paramref name="yaw"/> degrees,
        /// scaled to <paramref name="height"/> metres when given (models come at the height they were processed at,
        /// standing on their pivot). <paramref name="collider"/> adds a BoxCollider around it. Null when the game has
        /// no such model: build the procedural version then.
        /// </summary>
        public static GameObject Place(string name, Transform parent, Vector3 position, float yaw = 0, float height = 0, bool collider = false)
        {
            var prefab = Prefab(name);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var b = Bounds(go);
            if (collider)
            {
                var c = go.AddComponent<BoxCollider>();
                c.center = b.center;
                c.size = b.size;
            }
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            if (height > 0 && b.size.y > 0) go.transform.localScale = Vector3.one * (height / b.size.y);
            return go;
        }

        /// <summary>The model's size in metres as it comes (before Place scales it).</summary>
        public static Vector3 Size(string name)
        {
            var prefab = Prefab(name);
            return prefab == null ? Vector3.zero : Bounds(prefab).size;
        }

        /// <summary>A character's animation states (its clips' names), for Animator.CrossFade. Empty for a prop.</summary>
        public static string[] Clips(string name)
        {
            EnsureImported();
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{Root}/{name}/{name}.controller");
            return controller == null ? new string[0] : controller.layers[0].stateMachine.states.Select(s => s.state.name).ToArray();
        }

        /// <summary>Bounds of a model's meshes in its root's space (works on prefab assets and on instances).</summary>
        public static Bounds Bounds(GameObject go)
        {
            var toRoot = go.transform.worldToLocalMatrix;
            bool any = false;
            var total = new Bounds();
            void Add(Bounds local, Transform space)
            {
                var m = toRoot * space.localToWorldMatrix;
                foreach (var x in new[] { -1, 1 })
                foreach (var y in new[] { -1, 1 })
                foreach (var z in new[] { -1, 1 })
                {
                    var p = m.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, new Vector3(x, y, z)));
                    if (!any) { total = new Bounds(p, Vector3.zero); any = true; }
                    else total.Encapsulate(p);
                }
            }
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh != null) Add(f.sharedMesh.bounds, f.transform);
            foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.sharedMesh != null) Add(s.localBounds, s.rootBone != null ? s.rootBone : s.transform);
            return total;
        }

        static void EnsureImported()
        {
            if (!imported) Import();
        }

        /// <summary>
        /// Brings every model in ArtSource/models/ into Assets/Game/Models/ (copying only what changed) and makes its
        /// materials, prefab and animator. Called by the scene step before the scene is built; safe to call again.
        /// </summary>
        [MenuItem("Game/Import Studio Models", priority = 20)]
        public static void Import()
        {
            imported = true;
            var names = Directory.Exists(Source) ? Directory.GetDirectories(Source).Select(Path.GetFileName).Where(n => File.Exists(Path.Combine(Source, n, $"{n}_LOD0.fbx"))).ToList() : new List<string>();
            // a model the game no longer has (a rollback, a removal) goes with its folder; folders the studio didn't make stay
            if (Directory.Exists(Root))
                foreach (var dir in Directory.GetDirectories(Root))
                    if (File.Exists(Path.Combine(dir, Stamp)) && !names.Contains(Path.GetFileName(dir)))
                        AssetDatabase.DeleteAsset(dir.Replace('\\', '/'));
            var changed = new List<(string name, string hash)>();
            foreach (var n in names)
            {
                var files = SourceFiles(n);
                string hash = Hash(files);
                string dir = $"{Root}/{n}";
                if (Read(Path.Combine(dir, Stamp)) == hash && File.Exists($"{dir}/{n}.prefab")) continue;
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, Stamp), "importing");
                foreach (var (from, to) in files)
                {
                    string dest = Path.Combine(dir, to);
                    if (!File.Exists(dest) || !Same(from, dest)) File.Copy(from, dest, true);
                }
                // what the model no longer has (a map it lost, an earlier name) goes; what Build makes stays
                var keep = new HashSet<string>(files.Select(f => f.to)) { Stamp, $"{n}.prefab", $"{n}.controller" };
                foreach (var f in Directory.GetFiles(dir).Select(Path.GetFileName))
                {
                    string asset = f.EndsWith(".meta") ? f.Substring(0, f.Length - 5) : f;
                    if (keep.Contains(asset) || asset.EndsWith(".mat")) continue;
                    File.Delete(Path.Combine(dir, f));
                }
                changed.Add((n, hash));
            }
            if (changed.Count == 0) return;
            AssetDatabase.Refresh();
            foreach (var (n, hash) in changed)
            {
                try
                {
                    Build(n);
                    File.WriteAllText(Path.Combine($"{Root}/{n}", Stamp), hash);
                    Debug.Log($"[ccgd] model {n}: imported ({string.Join(", ", Clips(n).DefaultIfEmpty("no clips"))})");
                }
                catch (Exception e)
                {
                    Debug.LogError($"[ccgd] model {n}: import failed: {e.Message}");
                }
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>What a model's folder gets: (source path, file name in the folder).</summary>
        static List<(string from, string to)> SourceFiles(string name)
        {
            string src = Path.Combine(Source, name);
            // in Assets the LODs are <name>_mesh<i>.fbx: Unity reads a file named *_LOD<i> as one level of its own LOD
            // naming scheme and warns that the others are missing (the LODGroup is made here instead)
            var files = Directory.GetFiles(src, $"{name}_LOD*.fbx").OrderBy(f => f).Select(f => (f, Path.GetFileName(f).Replace($"{name}_LOD", $"{name}_mesh"))).ToList();
            var maps = ReadMaps(src);
            if (maps != null)
            {
                files.Add((Path.Combine(src, "textures.json"), "textures.json"));
                foreach (var m in maps.materials)
                    foreach (var f in new[] { m.basecolor, m.normal, m.metallicgloss, m.emissionmap })
                        if (!string.IsNullOrEmpty(f) && File.Exists(Path.Combine(src, f))) files.Add((Path.Combine(src, f), f));
            }
            string animated = AnimatedSource(name);
            if (animated != null) files.Add((animated, $"{name}_animated.fbx"));
            return files;
        }

        /// <summary>The model's rigged and animated FBX: beside it (from the library) or where Tripo left it.</summary>
        static string AnimatedSource(string name)
        {
            string beside = Path.Combine(Source, name, $"{name}_animated.fbx");
            if (File.Exists(beside)) return beside;
            var meta = ReadMeta(name);
            if (string.IsNullOrEmpty(meta?.source)) return null;
            string fromTripo = Path.Combine(Project, Path.GetDirectoryName(meta.source) ?? "", "animated", "animated.fbx");
            return File.Exists(fromTripo) ? fromTripo : null;
        }

        static Meta ReadMeta(string name)
        {
            string p = Path.Combine(Source, name, "meta.json");
            try { return File.Exists(p) ? JsonUtility.FromJson<Meta>(File.ReadAllText(p)) : null; }
            catch (Exception) { return null; }
        }

        static Maps ReadMaps(string dir)
        {
            string p = Path.Combine(dir, "textures.json");
            try { var m = File.Exists(p) ? JsonUtility.FromJson<Maps>(File.ReadAllText(p)) : null; return m?.materials == null ? null : m; }
            catch (Exception) { return null; }
        }

        static void Build(string name)
        {
            string dir = $"{Root}/{name}";
            var maps = ReadMaps(dir);
            var mats = (maps?.materials ?? new MaterialMaps[0]).Select((m, i) => (m.material, mat: Material(dir, maps.materials.Length == 1 ? name : $"{name}_{i}", m))).ToList();
            var lods = Directory.GetFiles(dir, $"{name}_mesh*.fbx").Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToList();
            string animated = File.Exists($"{dir}/{name}_animated.fbx") ? $"{dir}/{name}_animated.fbx" : null;
            foreach (var fbx in lods.Concat(animated != null ? new[] { animated } : new string[0])) Remap(fbx, mats);

            var root = new GameObject(name);
            try
            {
                var lod0 = AssetDatabase.LoadAssetAtPath<GameObject>(lods[0]);
                bool rigged = lod0.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
                if (animated != null || rigged) Character(root, name, dir, animated ?? lods[0], lod0, ReadMeta(name)?.report?.size_m);
                else Prop(root, lods);
                PrefabUtility.SaveAsPrefabAsset(root, $"{dir}/{name}.prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>A prop: each LOD file under one LODGroup.</summary>
        static void Prop(GameObject root, List<string> lods)
        {
            // screen heights where each level gives way to the next; below the last the prop isn't drawn
            float[][] cut = { new[] { 0.01f }, new[] { 0.15f, 0.01f }, new[] { 0.2f, 0.07f, 0.01f } };
            var levels = new List<LOD>();
            for (int i = 0; i < lods.Count && i < 3; i++)
            {
                var child = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(lods[i]));
                child.name = $"LOD{i}";
                child.transform.SetParent(root.transform, false);
                levels.Add(new LOD(cut[Math.Min(lods.Count, 3) - 1][i], child.GetComponentsInChildren<Renderer>()));
            }
            var group = root.AddComponent<LODGroup>();
            group.SetLODs(levels.ToArray());
            group.RecalculateBounds();
        }

        /// <summary>A character: the rigged model, standing on the origin at the processed height, with an Animator of its clips.</summary>
        static void Character(GameObject root, string name, string dir, string fbx, GameObject lod0, float[] processed)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            // Tripo's animated FBX comes at its own size: match the height the model was processed at (Blender's Z, from
            // meta.json; else the LOD's), and stand it on the pivot (bounds are in the model's own space, so its scale
            // applies on top)
            var b = Bounds(model);
            float want = processed != null && processed.Length == 3 && processed[2] > 0 ? processed[2] : Bounds(lod0).size.y;
            float s = b.size.y > 0 && want > 0 ? want / b.size.y : 1;
            model.transform.localScale = Vector3.one * s;
            model.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z) * s;
            var clips = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToList();
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            // animate off screen too: tests check poses and things held in a hand follow it (a few characters cost little)
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = clips.Count > 0 ? Controller($"{dir}/{name}.controller", clips) : null;
        }

        /// <summary>One state per clip, named after it, idle first when there is one.</summary>
        static AnimatorController Controller(string path, List<AnimationClip> clips)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = controller.layers[0].stateMachine;
            foreach (var s in sm.states.ToArray()) sm.RemoveState(s.state);
            foreach (var clip in clips.OrderBy(c => c.name == "idle" ? 0 : 1).ThenBy(c => c.name))
                sm.AddState(clip.name).motion = clip;
            sm.defaultState = sm.states[0].state;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        /// <summary>A URP Lit material from one entry of textures.json, updated in place so references survive.</summary>
        static Material Material(string dir, string file, MaterialMaps m)
        {
            string path = $"{dir}/{file}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = shader;
            Texture2D T(string f) => string.IsNullOrEmpty(f) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{f}");
            var c = m.color != null && m.color.Length >= 3 ? new Color(m.color[0], m.color[1], m.color[2], m.color.Length > 3 ? m.color[3] : 1) : Color.white;
            mat.SetColor("_BaseColor", c);
            mat.SetTexture("_BaseMap", T(m.basecolor));
            var normal = T(m.normal);
            mat.SetTexture("_BumpMap", normal);
            Keyword(mat, "_NORMALMAP", normal != null);
            var gloss = T(m.metallicgloss);
            mat.SetTexture("_MetallicGlossMap", gloss);
            Keyword(mat, "_METALLICSPECGLOSSMAP", gloss != null);
            mat.SetFloat("_Metallic", m.metallic);
            mat.SetFloat("_Smoothness", m.smoothness);
            var e = m.emission != null && m.emission.Length >= 3 ? new Color(m.emission[0], m.emission[1], m.emission[2]) : Color.black;
            var emap = T(m.emissionmap);
            bool glows = e.maxColorComponent > 0;
            mat.SetTexture("_EmissionMap", emap);
            mat.SetColor("_EmissionColor", glows ? e : Color.black);
            Keyword(mat, "_EMISSION", glows);
            mat.globalIlluminationFlags = glows ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            bool cutout = m.alpha == "cutout", blend = m.alpha == "blend";
            mat.SetFloat("_AlphaClip", cutout ? 1 : 0);
            mat.SetFloat("_Cutoff", 0.5f);
            Keyword(mat, "_ALPHATEST_ON", cutout);
            // cut-out leaves are seen from both sides
            mat.SetFloat("_Cull", cutout || blend ? 0 : 2);
            mat.SetFloat("_Surface", blend ? 1 : 0);
            mat.SetFloat("_Blend", 0);
            mat.SetFloat("_SrcBlend", blend ? (float)UnityEngine.Rendering.BlendMode.SrcAlpha : (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlend", blend ? (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : (float)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetFloat("_ZWrite", blend ? 0 : 1);
            Keyword(mat, "_SURFACE_TYPE_TRANSPARENT", blend);
            mat.renderQueue = blend ? (int)UnityEngine.Rendering.RenderQueue.Transparent : cutout ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : -1;
            mat.SetOverrideTag("RenderType", blend ? "Transparent" : cutout ? "TransparentCutout" : "Opaque");
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void Keyword(Material m, string k, bool on)
        {
            if (on) m.EnableKeyword(k); else m.DisableKeyword(k);
        }

        /// <summary>
        /// Points the FBX's own materials at ours by name. The animated FBX's material has another name; when both have
        /// one material it takes the model's (same UVs: it was rigged from that model).
        /// </summary>
        static void Remap(string fbx, List<(string source, Material mat)> mats)
        {
            if (mats.Count == 0) return;
            var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
            var current = mi.GetExternalObjectMap();
            var names = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>().Select(x => x.name)
                .Concat(current.Keys.Where(k => k.type == typeof(Material)).Select(k => k.name)).Distinct().ToList();
            bool changed = false;
            foreach (var n in names)
            {
                var hit = mats.FirstOrDefault(x => x.source == n).mat;
                if (hit == null && names.Count == 1 && mats.Count == 1) hit = mats[0].mat;
                if (hit == null) continue;
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), n);
                if (current.TryGetValue(id, out var was) && was == hit) continue;
                mi.AddRemap(id, hit);
                changed = true;
            }
            if (changed) mi.SaveAndReimport();
        }

        static string Hash(List<(string from, string to)> files)
        {
            using var md5 = MD5.Create();
            var parts = new List<string> { $"v{Version}" };
            foreach (var (from, to) in files.OrderBy(f => f.to))
                using (var s = File.OpenRead(from)) parts.Add($"{to}:{BitConverter.ToString(md5.ComputeHash(s))}");
            return string.Join("\n", parts);
        }

        static bool Same(string a, string b)
        {
            if (new FileInfo(a).Length != new FileInfo(b).Length) return false;
            using var md5 = MD5.Create();
            using var sa = File.OpenRead(a);
            using var sb = File.OpenRead(b);
            return md5.ComputeHash(sa).SequenceEqual(md5.ComputeHash(sb));
        }

        static string Read(string path) => File.Exists(path) ? File.ReadAllText(path) : null;
    }
}
