using UnityEngine;

// Run after the loop manager translates the camera rig.
[DefaultExecutionOrder(100)]
public sealed class StairwellAtmosphere : MonoBehaviour
{
    public Camera view;
    public ParticleSystem dust;
    public Light flashlight;
    [Header("Flashlight beam")]
    [SerializeField] Shader beamShader;
    [SerializeField, Range(0f, 1f)] float beamBrightness = 0.55f;
    [SerializeField, Range(0.1f, 1f)] float beamSoftness = 0.85f;

    Vector3 lensOffset;
    Mesh cone;
    Material beam;

    Vector3 lastEye;
    ParticleSystem.Particle[] motes;
    float nextCluster;
    bool lowCost;
    readonly System.Random random = new System.Random(731);

    void OnEnable()
    {
        if (flashlight && beamShader && beamShader.isSupported)
        {
            view.depthTextureMode |= DepthTextureMode.Depth;
            beam = new Material(beamShader) { hideFlags = HideFlags.HideAndDontSave };
            cone = CreateCone();
            // The spotlight is offset forward and to one side of the glass.
            Transform spot = flashlight.transform;
            if (spot.parent && spot.parent.TryGetComponent(out MeshFilter model) && model.sharedMesh)
            {
                Bounds bounds = model.sharedMesh.bounds;
                Vector3 rim = model.transform.TransformPoint(bounds.center + Vector3.forward * bounds.extents.z);
                lensOffset = spot.InverseTransformPoint(rim);
            }
        }
        lowCost = Application.isMobilePlatform || QualitySettings.GetQualityLevel() <= 1;
        var main = dust.main;
        if (lowCost)
        {
            var emission = dust.emission;
            emission.rateOverTime = 6f;
            main.maxParticles = 80;
        }
        motes = new ParticleSystem.Particle[main.maxParticles];
        lastEye = dust.transform.position = view.transform.position;
        nextCluster = Time.time;
        dust.Play();
    }

    float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    void LateUpdate()
    {
        Vector3 eye = view.transform.position;
        Vector3 travel = eye - lastEye;
        Transform space = dust.main.customSimulationSpace;
        if (travel.sqrMagnitude > 144f) space.position += travel;
        lastEye = dust.transform.position = eye;
        bool lit = flashlight && flashlight.isActiveAndEnabled && flashlight.intensity > 0;
        if (lit && beam && beamBrightness > 0f) DrawBeam();
        if (Time.timeScale == 0f) return;
        // Small pockets share the same simulation space and particle budget as the haze.
        if (Time.time >= nextCluster)
        {
            nextCluster = Time.time + Range(0.65f, 1.2f);
            // The lamp sits well ahead of the camera. Seed from the lens so even
            // the smaller mobile pool intersects the moving cone.
            Transform lens = lit ? flashlight.transform : view.transform;
            float depth = Range(2.4f, 4.6f);
            float radius = lit ? depth * Mathf.Tan(flashlight.spotAngle * Mathf.Deg2Rad * 0.15f) : 1f;
            Vector3 center = space.InverseTransformPoint(lens.position + lens.rotation *
                new Vector3(Range(-radius, radius), Range(-radius, radius), depth));
            for (int i = 0; i < (lowCost ? 3 : 6); ++i)
                dust.Emit(new ParticleSystem.EmitParams {
                    position = center + new Vector3(Range(-0.5f, 0.5f), Range(-0.4f, 0.4f), Range(-0.55f, 0.55f)),
                    startSize = Range(0.042f, 0.085f),
                    startLifetime = Range(3f, 5f)
                }, 1);
        }

        // The cloud material is unlit. Modulate existing motes as the beam sweeps past.
        Vector3 origin = lit ? space.InverseTransformPoint(flashlight.transform.position) : default;
        Vector3 axis = lit ? space.InverseTransformDirection(flashlight.transform.forward) : default;
        float edge = lit ? Mathf.Cos(flashlight.spotAngle * 0.5f * Mathf.Deg2Rad) : 1f;
        int count = dust.GetParticles(motes);
        for (int i = 0; i < count; i++)
        {
            Color32 color = motes[i].startColor;
            float gain = 0;
            if (lit)
            {
                Vector3 delta = motes[i].position - origin;
                float cosine = Vector3.Dot(axis, delta.normalized);
                gain = Mathf.InverseLerp(edge, 1f, cosine) * Mathf.Clamp01(flashlight.intensity / 1.5f);
            }
            color.a = (byte)((26 + motes[i].randomSeed % 42) * (1f + 2.5f * gain));
            motes[i].startColor = color;
        }
        dust.SetParticles(motes, count);
    }

    void DrawBeam()
    {
        // Ignore the hand model's nonuniform scale. Light range is in world units.
        Transform lens = flashlight.transform;
        Vector3 origin = lens.TransformPoint(lensOffset);
        float length = flashlight.range + Vector3.Dot(lens.position - origin, lens.forward);
        float radius = length * Mathf.Tan(flashlight.spotAngle * Mathf.Deg2Rad * 0.5f);
        var matrix = Matrix4x4.TRS(origin, lens.rotation, new Vector3(radius, radius, length));
        beam.SetColor("_Tint", flashlight.color * (beamBrightness * Mathf.Clamp01(flashlight.intensity / 2f)));
        beam.SetFloat("_Softness", beamSoftness);
        beam.SetFloat("_Length", length);
        var draw = new RenderParams(beam) { camera = view, layer = flashlight.gameObject.layer };
        Graphics.RenderMesh(draw, cone, 0, matrix);
    }

    static Mesh CreateCone()
    {
        const int sides = 24;
        var vertices = new Vector3[sides + 2];
        vertices[1] = Vector3.forward;
        var indices = new int[sides * 6];
        for (int i = 0; i < sides; i++)
        {
            float angle = i * (2f * Mathf.PI / sides);
            int current = i + 2;
            int next = (i + 1) % sides + 2;
            vertices[current] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 1f);
            int j = i * 6;
            indices[j] = 0;
            indices[j + 1] = next;
            indices[j + 2] = current;
            indices[j + 3] = 1;
            indices[j + 4] = current;
            indices[j + 5] = next;
        }
        return new Mesh { name = "Flashlight beam", vertices = vertices, triangles = indices };
    }

    void OnDisable()
    {
        if (beam) Destroy(beam);
        if (cone) Destroy(cone);
        if (dust) dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
