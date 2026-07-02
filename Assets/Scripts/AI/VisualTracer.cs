using System.Collections;
using UnityEngine;

namespace GameMP.Visuals
{
    [RequireComponent(typeof(LineRenderer))]
    public class VisualTracer : MonoBehaviour
    {
        [SerializeField] private float duration = 0.15f; // How long the line stays on screen
        private LineRenderer _lineRenderer;

        private void Awake()
        {
            _lineRenderer = GetComponent<LineRenderer>();
        }

        public void Initialize(Vector3 start, Vector3 end)
        {
            _lineRenderer.SetPosition(0, start);
            _lineRenderer.SetPosition(1, end);
            StartCoroutine(FadeRoutine());
        }

        private IEnumerator FadeRoutine()
        {
            float elapsed = 0f;
            Color startColor = _lineRenderer.startColor;
            Color endColor = _lineRenderer.endColor;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float progress = elapsed / duration;

                // Fade the line out over time
                _lineRenderer.startColor = new Color(startColor.r, startColor.g, startColor.b, 1f - progress);
                _lineRenderer.endColor = new Color(endColor.r, endColor.g, endColor.b, 1f - progress);

                yield return null;
            }

            Destroy(gameObject);
        }
    }
}