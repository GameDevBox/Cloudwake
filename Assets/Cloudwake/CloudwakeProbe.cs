using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;

sealed class CloudwakeProbe : MonoBehaviour
{
    static string folder;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartIfRequested()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int index = System.Array.IndexOf(args, "-cloudwakeProbe");
        if (index < 0) return;
        folder = args[index + 1];
        new GameObject("Probe").AddComponent<CloudwakeProbe>();
    }

    IEnumerator Start()
    {
        var controller = FindFirstObjectByType<CloudwakeController>();
        var renderer = GameObject.Find("Volumetric Cloud Sea").GetComponent<Renderer>();
        var boat = GameObject.Find("Rowboat").transform;
        var camera = Camera.main;
        var mouse = InputSystem.AddDevice<Mouse>();
        var keyboard = InputSystem.AddDevice<Keyboard>();
        controller.AutoRow = false;
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        bool passed = true;
        var waterPoint = new Vector3(3, 0, 1.9f);
        yield return new WaitForSeconds(0.7f);
        float idle = FieldAt(renderer, waterPoint);
        yield return SaveFrame("cloudwake-idle.png");
        Vector2 a = camera.WorldToScreenPoint(waterPoint + new Vector3(-0.7f, 0, -1.7f));
        Vector2 b = camera.WorldToScreenPoint(waterPoint);
        Vector2 c = camera.WorldToScreenPoint(waterPoint + new Vector3(0.45f, 0, 1.65f));
        InputSystem.QueueStateEvent(mouse, new MouseState { position = a }.WithButton(MouseButton.Left));
        yield return new WaitForSeconds(0.15f);
        InputSystem.QueueStateEvent(mouse, new MouseState { position = b }.WithButton(MouseButton.Left));
        yield return new WaitForSeconds(0.15f);
        InputSystem.QueueStateEvent(mouse, new MouseState { position = c }.WithButton(MouseButton.Left));
        yield return new WaitForSeconds(0.15f);
        float painted = FieldAt(renderer, waterPoint);
        yield return SaveFrame("cloudwake-pointer.png");
        InputSystem.QueueStateEvent(mouse, new MouseState { position = c });
        yield return new WaitForSeconds(5.15f);
        float refilled = FieldAt(renderer, waterPoint);
        Debug.Log($"Pointer field idle={idle:F3} painted={painted:F3} refilled={refilled:F3}");
        passed &= idle < 0.03f && painted > 0.85f && refilled < 0.03f;

        Vector3 start = boat.position;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
        yield return new WaitForSeconds(2.35f);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        float displacement = Vector3.Distance(boat.position, start);
        Vector3 trailPoint = boat.position - Vector3.right * 2.4f;
        float wake = FieldAt(renderer, trailPoint);
        Debug.Log($"Keyboard boat travel={displacement:F2} wake={wake:F3}");
        passed &= displacement > 4f && wake > 0.55f;

        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
        yield return new WaitForSeconds(0.15f);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        passed &= controller.AutoRow;
        yield return new WaitForSeconds(3.4f);
        yield return SaveFrame("cloudwake.png");
        yield return new WaitForSeconds(2.1f);
        yield return SaveFrame("cloudwake-turn.png");
        File.WriteAllText(Path.Combine(folder, "verification.txt"), passed ? "PASS" : "FAIL");
        Application.Quit(passed ? 0 : 1);
    }

    static float FieldAt(Renderer renderer, Vector3 world)
    {
        var properties = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(properties);
        Vector4 bounds = properties.GetVector("_WakeBounds");
        var field = properties.GetTexture("_WakeField");
        int x = Mathf.Clamp((int)(((world.x - bounds.x) * bounds.z + 0.5f) * field.width), 0, field.width - 1);
        int y = Mathf.Clamp((int)(((world.z - bounds.y) * bounds.z + 0.5f) * field.height), 0, field.height - 1);
        var read = AsyncGPUReadback.Request(field, 0);
        read.WaitForCompletion();
        if (read.hasError) return -1;
        var values = read.GetData<ushort>();
        float peak = 0;
        for (int i = 0; i < values.Length; i += 2)
            peak = Mathf.Max(peak, Mathf.HalfToFloat(values[i]));
        float FloatAt(int px, int py) => Mathf.HalfToFloat(values[(py * field.width + px) * 2]);
        Debug.Log($"Wake sample ({x},{y}) center={FloatAt(field.width / 2, field.height / 2):F3} max={peak:F3} mirrored={FloatAt(x, field.height - 1 - y):F3}");
        return FloatAt(x, y);
    }

    static IEnumerator SaveFrame(string name)
    {
        yield return new WaitForEndOfFrame();
        var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
        RenderPipeline.SubmitRenderRequest(Camera.main, new RenderPipeline.StandardRequest { destination = target });
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var frame = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        frame.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        frame.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(target);
        File.WriteAllBytes(Path.Combine(folder, name), frame.EncodeToPNG());
        Destroy(frame);
    }
}
