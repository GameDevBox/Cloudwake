using UnityEngine;
using UnityEngine.InputSystem;

public sealed class CloudwakeController : MonoBehaviour
{
    const int FieldResolution = 512;
    const float FieldSpan = 40f;

    [SerializeField] Camera view;
    [SerializeField] Renderer cloudSea;
    [SerializeField] Transform boat;
    [SerializeField] Transform portOar;
    [SerializeField] Transform starboardOar;
    [SerializeField] ComputeShader fieldShader;
    [SerializeField, Min(0.3f)] float cruiseSpeed = 2.8f;
    [SerializeField, Min(0.1f)] float refillSeconds = 4.8f;
    [SerializeField, Range(0.55f, 1.7f)] float hullRadius = 0.91f;
    [SerializeField, Range(0.25f, 1.2f)] float oarRadius = 0.68f;
    [SerializeField] bool demoOnStart = true;

    readonly Vector4[] strokes = new Vector4[4];
    readonly Vector4[] brushes = new Vector4[4];
    readonly Vector2[] lastOar = new Vector2[2];
    RenderTexture currentField;
    RenderTexture nextField;
    int fieldKernel;
    Material cloudMaterial;
    MaterialPropertyBlock seaProperties;
    Vector2 fieldCenter;
    Vector2 velocity;
    Vector2 previousPointer;
    Vector3 followVelocity;
    float phase;
    float demoTime;
    bool autoRow;
    bool pointerDown;

    public bool AutoRow
    {
        get => autoRow;
        set => autoRow = value;
    }

    void OnEnable()
    {
        fieldKernel = fieldShader.FindKernel("UpdateField");
        cloudMaterial = cloudSea.sharedMaterial;
        currentField = CreateField();
        nextField = CreateField();
        seaProperties = new MaterialPropertyBlock();
        autoRow = demoOnStart;
        fieldCenter = Position2D(boat.position);
        lastOar[0] = OarTip(portOar, -1);
        lastOar[1] = OarTip(starboardOar, 1);
    }

    void OnDisable()
    {
        if (cloudSea) cloudSea.SetPropertyBlock(null);
        ReleaseField(currentField);
        ReleaseField(nextField);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        Keyboard keyboard = Keyboard.current;
        Vector2 input = Vector2.zero;
        if (keyboard != null)
        {
            input.x = Axis(keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed,
                keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed);
            input.y = Axis(keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed,
                keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed);
            if (keyboard.spaceKey.wasPressedThisFrame) AutoRow = !AutoRow;
        }

        if (input.sqrMagnitude > 0) AutoRow = false;
        if (AutoRow)
        {
            demoTime += dt;
            float angle = 1.11f + Mathf.Sin(demoTime * 0.33f) * 0.70f
                + Mathf.Sin(demoTime * 0.14f) * 0.36f;
            input = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        Vector2 previousBoat = Position2D(boat.position);
        velocity = Vector2.Lerp(velocity, Vector2.ClampMagnitude(input, 1) * cruiseSpeed, 1 - Mathf.Exp(-4.1f * dt));
        boat.position += new Vector3(velocity.x, 0, velocity.y) * dt;
        if (velocity.sqrMagnitude > 0.015f)
        {
            Quaternion heading = Quaternion.LookRotation(new Vector3(velocity.x, 0, velocity.y));
            boat.rotation = Quaternion.RotateTowards(boat.rotation, heading, 190f * dt);
        }

        Vector2 center = Position2D(boat.position);
        Vector2 forward = Position2D(boat.forward);
        seaProperties.SetVector("_Boat", new Vector4(center.x, center.y, forward.x, forward.y));
        SetBrush(0, previousBoat - forward * 0.76f, center + forward * 0.82f, hullRadius, 1f, 0.48f);

        float effort = Mathf.Clamp01(velocity.magnitude / cruiseSpeed);
        phase += dt * Mathf.Lerp(0.6f, 5.7f, effort);
        float sweep = Mathf.Sin(phase);
        float lift = Mathf.Cos(phase);
        UpdateOar(0, portOar, -1, sweep, lift, effort);
        UpdateOar(1, starboardOar, 1, sweep, lift, effort);

        Vector3 target = boat.position - view.transform.forward * 24f;
        view.transform.position = Vector3.SmoothDamp(view.transform.position, target, ref followVelocity, 0.25f);
        cloudSea.transform.position = new Vector3(center.x, 0, center.y);
        AddPointerBrush();
        AdvanceField(center, dt);
    }

    void UpdateOar(int index, Transform pivot, int side, float sweep, float lift, float effort)
    {
        pivot.localRotation = Quaternion.Euler(0, -side * (12f + 43f * sweep * effort), side * (1f + 7f * lift * effort));
        Vector2 tip = OarTip(pivot, side);
        float waterContact = Mathf.SmoothStep(0.24f, 1f, Mathf.InverseLerp(0.38f, -0.68f, lift));
        SetBrush(index + 1, lastOar[index], tip, oarRadius, waterContact * effort * 0.78f, 0.67f);
        lastOar[index] = tip;
    }

    void AddPointerBrush()
    {
        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.isPressed)
        {
            Vector2 cursor = mouse.position.ReadValue();
            Ray ray = view.ScreenPointToRay(cursor);
            Plane water = new Plane(Vector3.up, Vector3.zero);
            if (view.pixelRect.Contains(cursor) && water.Raycast(ray, out float distance))
            {
                Vector2 point = Position2D(ray.GetPoint(distance));
                Vector2 start = pointerDown ? previousPointer : point;
                SetBrush(3, start, point, 1.03f, 1f, 0.74f);
                previousPointer = point;
                pointerDown = true;
                return;
            }
        }
        pointerDown = false;
        brushes[3] = Vector4.zero;
    }

    void AdvanceField(Vector2 center, float dt)
    {
        const float texelSize = FieldSpan / FieldResolution;
        Vector2 snapped = new Vector2(Mathf.Round(center.x / texelSize), Mathf.Round(center.y / texelSize)) * texelSize;
        Vector4 wind = cloudMaterial.GetVector("_Wind");
        Vector2 advected = (snapped - fieldCenter - new Vector2(wind.x, wind.y) * dt) / FieldSpan;
        fieldCenter = snapped;
        fieldShader.SetVector("_FieldCenter", new Vector4(snapped.x, snapped.y, FieldSpan, 0));
        fieldShader.SetVector("_FieldMotion", new Vector4(advected.x, advected.y, dt / refillSeconds, dt / refillSeconds));
        fieldShader.SetVectorArray("_Strokes", strokes);
        fieldShader.SetVectorArray("_Brushes", brushes);
        fieldShader.SetTexture(fieldKernel, "_Previous", currentField);
        fieldShader.SetTexture(fieldKernel, "_Next", nextField);
        fieldShader.Dispatch(fieldKernel, FieldResolution / 8, FieldResolution / 8, 1);
        (currentField, nextField) = (nextField, currentField);
        seaProperties.SetTexture("_WakeField", currentField);
        seaProperties.SetVector("_WakeBounds", new Vector4(snapped.x, snapped.y, 1f / FieldSpan, 0));
        cloudSea.SetPropertyBlock(seaProperties);
    }

    void SetBrush(int index, Vector2 start, Vector2 end, float radius, float power, float bank)
    {
        strokes[index] = new Vector4(start.x, start.y, end.x, end.y);
        brushes[index] = new Vector4(radius, power, bank, 0);
    }

    static RenderTexture CreateField()
    {
        var field = new RenderTexture(FieldResolution, FieldResolution, 0, RenderTextureFormat.RGHalf, RenderTextureReadWrite.Linear)
        {
            name = "Cloud Displacement",
            enableRandomWrite = true,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        field.Create();
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = field;
        GL.Clear(false, true, Color.clear);
        RenderTexture.active = previous;
        return field;
    }

    static void ReleaseField(RenderTexture field)
    {
        if (!field) return;
        field.Release();
        Destroy(field);
    }

    static float Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);
    static Vector2 Position2D(Vector3 point) => new Vector2(point.x, point.z);
    static Vector2 OarTip(Transform pivot, int side) => Position2D(pivot.TransformPoint(side * 1.52f, 0, 0));
}
