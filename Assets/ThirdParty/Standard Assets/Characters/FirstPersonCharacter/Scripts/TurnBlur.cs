using UnityEngine;

namespace UnityStandardAssets.Characters.FirstPerson
{
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    public sealed class TurnBlur : MonoBehaviour
    {
        [SerializeField] private Shader shader;
        [SerializeField, Range(0f, 1f)] private float strength = 0.5f;
        [SerializeField] private bool enableOnMobile = true;

        private Material material;
        private Vector3 previousForward;
        private bool hasHistory;

        private void OnEnable()
        {
            ResetHistory();
            if (!shader || !shader.isSupported || (Application.isMobilePlatform && !enableOnMobile))
            {
                enabled = false;
                return;
            }
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        private void OnDisable()
        {
            if (material) Destroy(material);
        }

        public void ResetHistory() => hasHistory = false;

        // Sample the final view, independent of input device, translation and stride.
        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            float dt = Time.unscaledDeltaTime;
            Vector3 view = transform.forward;
            float speed = hasHistory && dt > 0f && dt < 0.15f
                ? Vector3.Angle(previousForward, view) / dt : 0f;
            Vector3 local = transform.InverseTransformDirection(previousForward);
            previousForward = view;
            hasHistory = Time.timeScale > 0f;

            float radius = strength * 0.009f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(35f, 240f, speed));
            if (!hasHistory || radius <= 0f || !material)
            {
                Graphics.Blit(source, destination);
                return;
            }

            Vector2 axis = new Vector2(local.x, local.y).normalized * radius;
            axis.x *= (float)source.height / source.width;
            material.SetVector("_Axis", new Vector4(axis.x, axis.y, 0f, 0f));
            Graphics.Blit(source, destination, material);
        }
    }
}
