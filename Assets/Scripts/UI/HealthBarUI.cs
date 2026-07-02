using UnityEngine;
using UnityEngine.UI;

namespace GameMP.UI
{
    /// <summary>
    /// A generic world-space health bar that can be attached to ANY object implementing IHealth
    /// (PlayerHealth, AIGuard, AICrew, AIShip). A single script works for every health-owning type,
    /// so there's no need to write a separate UI script for each one.
    ///
    /// Setup:
    /// 1) Add a World Space Canvas (e.g. "HealthBarCanvas") under the relevant prefab, containing
    ///    one Image (background) and one Image using fillAmount ("fillBar").
    /// 2) Add this script to the same root object as the prefab (the same object that implements
    ///    IHealth), and assign the fillBar and canvasRoot references.
    /// 3) The bar hides itself when Health reaches 0 or IsDead becomes true; for the Player it
    ///    reappears after respawn.
    /// 4) For large objects like the ship (AIShip), increase heightOffset so the bar appears above it.
    /// </summary>
    public class HealthBarUI : MonoBehaviour
    {
        [Header("Referanslar")]
        [SerializeField] private GameObject canvasRoot;   // World-space canvas object (toggled on/off)
        [SerializeField] private Image fillBar;            // Image.type = Filled; fillAmount is used
        [SerializeField] private Transform billboardTarget; // Usually canvasRoot itself; made to face the camera

        [Header("Davranış")]
        [SerializeField] private bool hideWhenFull = false;  // Enable to hide the bar at full health.
        [SerializeField] private bool hideWhenDead = true;
        [SerializeField] private Vector3 worldOffset = new(0f, 2.2f, 0f); // Height of the bar above the object.

        private GameMP.AI.IHealth _health;
        private Camera _mainCamera;

        private void Awake()
        {
            // Find the IHealth interface among this object's components (PlayerHealth, AIGuard, AICrew, AIShip).
            _health = GetComponent<GameMP.AI.IHealth>();
            if (_health == null)
            {
                Debug.LogWarning($"[HealthBarUI] No component implementing IHealth was found on {name}.");
                enabled = false;
                return;
            }

            if (billboardTarget == null && canvasRoot != null) billboardTarget = canvasRoot.transform;
        }

        private void OnEnable()
        {
            if (_health == null) return;
            _health.OnHealthChanged += HandleHealthChanged;

            // Immediately show the initial value (in case the event hasn't fired yet).
            HandleHealthChanged(_health.CurrentHealth, _health.MaxHealth);
        }

        private void OnDisable()
        {
            if (_health != null) _health.OnHealthChanged -= HandleHealthChanged;
        }

        private void Start()
        {
            _mainCamera = Camera.main;
        }

        private void LateUpdate()
        {
            if (canvasRoot == null) return;

            canvasRoot.transform.position = transform.position + worldOffset;

            // Always face the active camera (billboard effect).
            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera != null && billboardTarget != null)
            {
                billboardTarget.rotation = Quaternion.LookRotation(
                    billboardTarget.position - _mainCamera.transform.position);
            }
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (fillBar != null && max > 0f)
                fillBar.fillAmount = Mathf.Clamp01(current / max);

            if (canvasRoot == null) return;

            bool isDead = _health.IsDead || current <= 0f;
            bool isFull = max > 0f && current >= max;

            bool shouldShow = true;
            if (hideWhenDead && isDead) shouldShow = false;
            if (hideWhenFull && isFull) shouldShow = false;

            canvasRoot.SetActive(shouldShow);
        }
    }
}
