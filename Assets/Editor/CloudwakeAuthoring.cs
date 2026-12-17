using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Experimental.Rendering;

public static class CloudwakeAuthoring
{
    const string Folder = "Assets/Cloudwake/";
    const string ScenePath = Folder + "Cloudwake.unity";

    public static void Create()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var sky = new Color(0.66f, 0.78f, 0.83f);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.72f, 0.75f, 0.80f);

        var camera = new GameObject("Main Camera", typeof(Camera), typeof(UniversalAdditionalCameraData)).GetComponent<Camera>();
        camera.tag = "MainCamera";
        camera.orthographic = true;
        camera.orthographicSize = 5.8f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = sky;
        camera.farClipPlane = 100f;
        camera.transform.rotation = Quaternion.Euler(76f, 0, 0);
        camera.transform.position = -camera.transform.forward * 24f;

        var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.LookRotation(new Vector3(0.59f, -0.68f, -0.44f));
        sun.color = new Color(1f, 0.91f, 0.78f);
        sun.intensity = 1.15f;

        var cloudMaterial = MaterialAsset("Cloud Sea", "Cloudwake/Volumetric Cloud Sea");
        cloudMaterial.SetTexture("_NoiseVolume", CreateNoise());
        var cloudSea = GameObject.CreatePrimitive(PrimitiveType.Plane);
        cloudSea.name = "Volumetric Cloud Sea";
        Object.DestroyImmediate(cloudSea.GetComponent<Collider>());
        cloudSea.transform.localScale = 5f * Vector3.one;
        var seaRenderer = cloudSea.GetComponent<Renderer>();
        seaRenderer.sharedMaterial = cloudMaterial;
        seaRenderer.shadowCastingMode = ShadowCastingMode.Off;
        seaRenderer.receiveShadows = false;

        var boat = new GameObject("Rowboat").transform;
        boat.rotation = Quaternion.Euler(0, 63f, 0);
        MakeBoat(boat, out Transform port, out Transform starboard);

        var controller = new GameObject("Cloudwake Controller").AddComponent<CloudwakeController>();
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("view").objectReferenceValue = camera;
        serialized.FindProperty("cloudSea").objectReferenceValue = seaRenderer;
        serialized.FindProperty("boat").objectReferenceValue = boat;
        serialized.FindProperty("portOar").objectReferenceValue = port;
        serialized.FindProperty("starboardOar").objectReferenceValue = starboard;
        serialized.FindProperty("fieldShader").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ComputeShader>(Folder + "CloudWakeField.compute");
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.productName = "Cloudwake";
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        AssetDatabase.DeleteAsset("Assets/Scenes");
        AssetDatabase.DeleteAsset("Assets/TutorialInfo");
        AssetDatabase.DeleteAsset("Assets/Readme.asset");
        AssetDatabase.SaveAssets();
    }

    static Material MaterialAsset(string name, string shader, Color? color = null)
    {
        var material = new Material(Shader.Find(shader)) { name = name };
        if (color.HasValue)
        {
            material.SetColor("_BaseColor", color.Value);
            material.SetFloat("_Smoothness", 0.22f);
        }
        AssetDatabase.CreateAsset(material, Folder + name + ".mat");
        return material;
    }

    static void MakeBoat(Transform boat, out Transform port, out Transform starboard)
    {
        var hull = MaterialAsset("Painted Hull", "Universal Render Pipeline/Lit", new Color(0.12f, 0.27f, 0.29f));
        var edge = MaterialAsset("Gunwale", "Universal Render Pipeline/Lit", new Color(0.70f, 0.45f, 0.28f));
        var wood = MaterialAsset("Interior", "Universal Render Pipeline/Lit", new Color(0.39f, 0.25f, 0.19f));
        var blade = MaterialAsset("Oar Blades", "Universal Render Pipeline/Lit", new Color(0.74f, 0.55f, 0.31f));
        var outline = new[]
        {
            new Vector2(-0.39f,-1.06f), new Vector2(-0.57f,-0.55f),
            new Vector2(-0.60f,0.13f), new Vector2(-0.44f,0.75f),
            new Vector2(-0.20f,1.23f), new Vector2(0,1.44f),
            new Vector2(0.20f,1.23f), new Vector2(0.44f,0.75f),
            new Vector2(0.60f,0.13f), new Vector2(0.57f,-0.55f), new Vector2(0.39f,-1.06f)
        };
        var vertices = new List<Vector3>();
        var outside = new List<int>();
        var rails = new List<int>();
        var inside = new List<int>();
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 p = outline[i];
            Vector2 q = outline[(i + 1) % outline.Length];
            Vector3 lowP = Ring(p, 0.78f, 0.09f);
            Vector3 lowQ = Ring(q, 0.78f, 0.09f);
            Vector3 highP = Ring(p, 1f, 0.52f + 0.055f * p.y);
            Vector3 highQ = Ring(q, 1f, 0.52f + 0.055f * q.y);
            Vector3 innerP = Ring(p, 0.87f, highP.y - 0.013f);
            Vector3 innerQ = Ring(q, 0.87f, highQ.y - 0.013f);
            Vector3 floorP = Ring(p, 0.70f, 0.19f);
            Vector3 floorQ = Ring(q, 0.70f, 0.19f);
            Quad(vertices, outside, lowP, lowQ, highQ, highP);
            Quad(vertices, rails, highP, highQ, innerQ, innerP);
            Quad(vertices, inside, innerP, innerQ, floorQ, floorP);
            Triangle(vertices, inside, floorP, floorQ, new Vector3(0, 0.19f, 0));
        }

        var mesh = new Mesh { name = "Rowboat Hull" };
        mesh.SetVertices(vertices);
        mesh.subMeshCount = 3;
        mesh.SetTriangles(outside, 0);
        mesh.SetTriangles(rails, 1);
        mesh.SetTriangles(inside, 2);
        mesh.RecalculateNormals();
        AssetDatabase.CreateAsset(mesh, Folder + "Rowboat Hull.asset");
        boat.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        boat.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { hull, edge, wood };
        Box("Forward seat", boat, new Vector3(0, 0.35f, 0.40f), new Vector3(0.87f, 0.085f, 0.25f), edge);
        Box("Rowing seat", boat, new Vector3(0, 0.36f, -0.31f), new Vector3(0.94f, 0.085f, 0.27f), edge);
        for (int i = -2; i <= 2; i++)
            Box("Floor board", boat, new Vector3(i * 0.127f, 0.192f, 0.055f), new Vector3(0.119f, 0.032f, 1.38f - 0.12f * Mathf.Abs(i)), edge);
        port = BuildOar(boat, -1, edge, blade);
        starboard = BuildOar(boat, 1, edge, blade);
    }

    static Transform BuildOar(Transform boat, int side, Material shaft, Material blade)
    {
        var pivot = new GameObject(side < 0 ? "Port Oar Pivot" : "Starboard Oar Pivot").transform;
        pivot.SetParent(boat, false);
        pivot.localPosition = new Vector3(side * 0.56f, 0.55f, -0.23f);
        Box("Oar shaft", pivot, new Vector3(side * 0.43f, 0, 0), new Vector3(1.66f, 0.038f, 0.045f), shaft);
        Box("Oar paddle", pivot, new Vector3(side * 1.38f, 0, 0), new Vector3(0.41f, 0.061f, 0.17f), blade);
        return pivot;
    }

    static void Box(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        Object.DestroyImmediate(box.GetComponent<Collider>());
        box.transform.SetParent(parent, false);
        box.transform.localPosition = position;
        box.transform.localScale = scale;
        box.GetComponent<Renderer>().sharedMaterial = material;
    }

    static Vector3 Ring(Vector2 p, float scale, float height) => new Vector3(p.x * scale, height, p.y * scale);

    static void Triangle(List<Vector3> vertices, List<int> indices, Vector3 a, Vector3 b, Vector3 c)
    {
        int start = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        indices.Add(start);
        indices.Add(start + 1);
        indices.Add(start + 2);
    }

    static void Quad(List<Vector3> vertices, List<int> indices, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Triangle(vertices, indices, a, b, c);
        Triangle(vertices, indices, a, c, d);
    }

    static Texture3D CreateNoise()
    {
        const int size = 64;
        var coarse = new PeriodicNoise(6, 138);
        var medium = new PeriodicNoise(13, 247);
        var detail = new PeriodicNoise(26, 524);
        var grain = new PeriodicNoise(49, 851);
        var colors = new Color32[size * size * size];
        int index = 0;
        for (int z = 0; z < size; z++)
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector3 uv = new Vector3(x, y, z) / size;
            float body = Mathf.Lerp(coarse.Sample(uv), coarse.Billow(uv), 0.46f);
            float shape = medium.Sample(uv);
            float erosion = detail.Sample(uv);
            float pores = grain.Sample(uv);
            colors[index++] = new Color32(Quantize(body), Quantize(shape), Quantize(erosion), Quantize(pores));
        }
        var texture = new Texture3D(size, size, size, GraphicsFormat.R8G8B8A8_UNorm, TextureCreationFlags.None)
        {
            name = "Cloud Density Noise",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear
        };
        texture.SetPixels32(colors);
        texture.Apply(false, true);
        AssetDatabase.CreateAsset(texture, Folder + "Cloud Density Noise.asset");
        return texture;
    }

    public static void TuneCloudMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Cloud Sea.mat");
        material.SetTexture("_NoiseVolume", CreateNoise());
        material.SetFloat("_Coverage", 0.33f);
        material.SetFloat("_Opacity", 8.3f);
        material.SetFloat("_Height", 2.1f);
        material.SetFloat("_CloudScale", 6.0f);
        material.SetColor("_CloudShadow", new Color(0.59f, 0.67f, 0.82f));
        material.SetColor("_CloudLight", new Color(1f, 0.970f, 0.955f));
        material.SetColor("_WaterDeep", new Color(0.44f, 0.65f, 0.73f));
        material.SetColor("_WaterShallow", new Color(0.72f, 0.88f, 0.85f));
        EditorUtility.SetDirty(material);
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var controller = Object.FindAnyObjectByType<CloudwakeController>();
        var configuration = new SerializedObject(controller);
        configuration.FindProperty("fieldShader").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ComputeShader>(Folder + "CloudWakeField.compute");
        configuration.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    static byte Quantize(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255);

    sealed class PeriodicNoise
    {
        readonly int size;
        readonly float[] lattice;
        readonly Vector3[] centers;

        public PeriodicNoise(int size, int seed)
        {
            this.size = size;
            lattice = new float[size * size * size];
            var random = new System.Random(seed);
            for (int i = 0; i < lattice.Length; i++) lattice[i] = (float)random.NextDouble();
            centers = new Vector3[lattice.Length];
            for (int i = 0; i < centers.Length; i++)
                centers[i] = new Vector3(Offset(random), Offset(random), Offset(random));
        }

        static float Offset(System.Random random) => 0.16f + (float)random.NextDouble() * 0.68f;

        public float Billow(Vector3 uv)
        {
            Vector3 p = uv * size;
            int baseX = Mathf.FloorToInt(p.x);
            int baseY = Mathf.FloorToInt(p.y);
            int baseZ = Mathf.FloorToInt(p.z);
            float nearest = 3f;
            for (int z = baseZ - 1; z <= baseZ + 1; z++)
            for (int y = baseY - 1; y <= baseY + 1; y++)
            for (int x = baseX - 1; x <= baseX + 1; x++)
            {
                int index = ((x + size) % size) + size * (((y + size) % size) + size * ((z + size) % size));
                Vector3 delta = p - (new Vector3(x, y, z) + centers[index]);
                nearest = Mathf.Min(nearest, delta.sqrMagnitude);
            }
            return Mathf.Clamp01(1f - Mathf.Sqrt(nearest) * 0.92f);
        }

        public float Sample(Vector3 uv)
        {
            Vector3 p = uv * size;
            int x = Mathf.FloorToInt(p.x);
            int y = Mathf.FloorToInt(p.y);
            int z = Mathf.FloorToInt(p.z);
            float tx = Smooth(p.x - x);
            float ty = Smooth(p.y - y);
            float tz = Smooth(p.z - z);
            float a = Mathf.Lerp(At(x, y, z), At(x + 1, y, z), tx);
            float b = Mathf.Lerp(At(x, y + 1, z), At(x + 1, y + 1, z), tx);
            float c = Mathf.Lerp(At(x, y, z + 1), At(x + 1, y, z + 1), tx);
            float d = Mathf.Lerp(At(x, y + 1, z + 1), At(x + 1, y + 1, z + 1), tx);
            return Mathf.Lerp(Mathf.Lerp(a, b, ty), Mathf.Lerp(c, d, ty), tz);
        }

        float At(int x, int y, int z) => lattice[x % size + size * (y % size + size * (z % size))];
        static float Smooth(float t) => t * t * (3 - 2 * t);
    }
}
