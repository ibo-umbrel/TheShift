using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheShift.EditorTools
{
    /// <summary>
    /// Inspects the Blender-made models: logs their hierarchy and renders each from several angles to PNG.
    /// Batch: -executeMethod TheShift.EditorTools.ModelPreview.Run -previewOut folder
    /// </summary>
    public static class ModelPreview
    {
        private static readonly string[] Models = { "Whale", "Tuft", "Pickaxe", "WhaleGreat", "WhaleBlight", "Parasite", "Tentacle", "Lodger", "BroodSac", "Rider" };

        private static (string child, string parent)[] ChainFor(string name)
        {
            switch (name)
            {
                case "Whale":
                case "WhaleGreat":
                    return ModelRig.Whale;
                case "Parasite":
                    return ModelRig.Parasite;
                case "Tentacle":
                    return ModelRig.Tentacle;
                case "Lodger":
                    return ModelRig.Lodger;
                case "Rider":
                    return ModelRig.Rider;
                default:
                    return ModelRig.Tuft;
            }
        }

        [MenuItem("The Shift/Preview models")]
        public static void Run()
        {
            string outDir = "Logs/model-preview";
            string[] args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-previewOut");
            if (i >= 0 && i + 1 < args.Length)
            {
                outDir = args[i + 1];
            }
            Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetLightingGlobals();

            var lightGo = new GameObject("Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.85f, 0.7f);
            light.intensity = 1.2f;
            lightGo.transform.rotation = Quaternion.Euler(40f, -35f, 0f);

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.62f, 0.75f);
            cam.fieldOfView = 35f;
            var rt = new RenderTexture(1024, 640, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;

            var material = new Material(Shader.Find("TheShift/VertexLit"));
            material.SetFloat("_NoFog", 1f);
            var log = new StringBuilder();

            foreach (string name in Models)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/TheShift/Resources/Models/{name}.fbx");
                if (prefab == null)
                {
                    log.AppendLine($"{name}: missing");
                    continue;
                }
                var go = Object.Instantiate(prefab);
                ModelRig.Rebuild(go.transform, ChainFor(name));
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = material;
                }
                Dump(go.transform, 0, log);
                var bounds = new Bounds(go.transform.position, Vector3.zero);
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    bounds.Encapsulate(r.bounds);
                }
                log.AppendLine($"  world bounds center {bounds.center} size {bounds.size}");
                float radius = bounds.extents.magnitude;
                Vector3[] views = { new Vector3(1, 0.25f, 0), new Vector3(0, 0.25f, 1), new Vector3(0, 1, 0.001f), new Vector3(0.7f, -0.5f, 0.7f) };
                string[] viewNames = { "side", "front", "top", "below" };
                for (int v = 0; v < views.Length; v++)
                {
                    cam.transform.position = bounds.center + views[v].normalized * radius * 3.2f;
                    cam.transform.LookAt(bounds.center);
                    cam.nearClipPlane = 0.01f;
                    cam.farClipPlane = radius * 10f;
                    cam.Render();
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(outDir, $"{name}-{viewNames[v]}.png"), tex.EncodeToPNG());
                }
                Object.DestroyImmediate(go);
            }
            File.WriteAllText(Path.Combine(outDir, "models.txt"), log.ToString());
            Debug.Log("[TheShift] Model preview written to " + outDir + "\n" + log);
        }

        private static void Dump(Transform t, int depth, StringBuilder log)
        {
            var mf = t.GetComponent<MeshFilter>();
            string mesh = "";
            if (mf != null && mf.sharedMesh != null)
            {
                var m = mf.sharedMesh;
                mesh = $" mesh verts {m.vertexCount} colors {m.colors32.Length > 0} bounds c{m.bounds.center} s{m.bounds.size}";
            }
            log.AppendLine($"{new string(' ', depth * 2)}{t.name} pos {t.localPosition} rot {t.localEulerAngles} scale {t.localScale}{mesh}");
            foreach (Transform c in t)
            {
                Dump(c, depth + 1, log);
            }
        }

        private static void SetLightingGlobals()
        {
            Shader.SetGlobalColor("_ShiftAmbientSky", new Color(0.6f, 0.62f, 0.75f));
            Shader.SetGlobalColor("_ShiftAmbientGround", new Color(0.45f, 0.38f, 0.35f));
            Shader.SetGlobalVector("_ShiftFallTint", Vector4.zero);
        }
    }
}
