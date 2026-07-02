using GameMP.AI;
using UnityEngine;
using UnityEngine.UI;

namespace GameMP.UI
{
    public class AIHealthBar : MonoBehaviour
    {
        [SerializeField] private Image fillImage; // Fill image for the health bar

        private IHealth _healthSource;
        private Camera _mainCamera;

        private void Start()
        {
            // Look for the IHealth component on the parent object (AIGuard or AICrew)
            _healthSource = GetComponentInParent<IHealth>();
            _mainCamera = Camera.main;

            if (_healthSource != null)
            {
                _healthSource.OnHealthChanged += UpdateHealthBar;
                // Set the initial value
                UpdateHealthBar(_healthSource.CurrentHealth, _healthSource.MaxHealth);
            }
        }

        private void OnDestroy()
        {
            if (_healthSource != null)
            {
                _healthSource.OnHealthChanged -= UpdateHealthBar;
            }
        }

        private void UpdateHealthBar(float current, float max)
        {
            if (fillImage != null && max > 0f)
            {
                fillImage.fillAmount = Mathf.Clamp01(current / max);
            }
        }

        private void LateUpdate()
        {
            // Make the health bar face the camera (billboard effect)
            if (_mainCamera != null)
            {
                transform.LookAt(transform.position + _mainCamera.transform.rotation * Vector3.forward,
                    _mainCamera.transform.rotation * Vector3.up);
            }
        }
    }
}