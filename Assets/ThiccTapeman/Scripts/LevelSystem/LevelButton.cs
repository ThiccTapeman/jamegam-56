using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace ThiccTapeman.LevelSystem
{
    [DisallowMultipleComponent]
    public class LevelButton : MonoBehaviour
    {
        [Header("Behavior")]
        [SerializeField] private bool onByDefault = false;
        [SerializeField] private bool isToggle = false;
        [SerializeField] private bool onWhileObjectOnTop = false;

        [Header("Interactions")]
        [SerializeField] private bool useWithSpear = false;
        [SerializeField] private string spearTag = "Spear";
        [SerializeField] private bool useWithBox = false;
        [SerializeField] private string boxTag = "Box";
        [SerializeField] private bool useWithPlayer = true;
        [SerializeField] private string playerTag = "Player";

        [Header("Sprites")]
        [SerializeField] private SpriteRenderer[] targetRenderers;
        [SerializeField] private Sprite[] pressedSprites;
        [SerializeField] private Sprite[] depressedSprites;

        [Header("Events")]
        [SerializeField] private UnityEvent onTurnedOn;
        [SerializeField] private UnityEvent onTurnedOff;
        [SerializeField] private UnityEvent onToggled;

        [Header("Debug")]
        [SerializeField] private bool drawDebugGizmos = true;
        [SerializeField] private Color onGizmoColor = new Color(0.2f, 0.9f, 0.2f, 0.9f);
        [SerializeField] private Color offGizmoColor = new Color(0.9f, 0.2f, 0.2f, 0.9f);
        [SerializeField] private Color triggerGizmoColor = new Color(0.9f, 0.9f, 0.2f, 0.6f);

        private readonly HashSet<int> togglePressers = new HashSet<int>();
        private readonly HashSet<int> momentaryPressers = new HashSet<int>();
        private readonly HashSet<int> spearPressers = new HashSet<int>();
        private bool isOn;
        private LevelManager levelManager;

        public bool IsOn => isOn;

        private void Awake()
        {
            isOn = onByDefault;
            ApplyVisuals();
        }

        private void OnEnable()
        {
            levelManager = LevelManager.GetInstance();
            if (levelManager != null)
            {
                levelManager.OnReset += HandleLevelReset;
            }
        }

        private void OnDisable()
        {
            if (levelManager != null)
            {
                levelManager.OnReset -= HandleLevelReset;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            HandleEnter(other, other.gameObject);
        }

        private void OnTriggerExit(Collider other)
        {
            HandleExit(other, other.gameObject);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            HandleEnter(other, other.gameObject);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            HandleExit(other, other.gameObject);
        }

        public void Toggle()
        {
            SetState(!isOn, false);
        }

        public void SetOn(bool value)
        {
            SetState(value, false);
        }

        private void HandleEnter(Component collider, GameObject target)
        {
            if (onWhileObjectOnTop)
            {
                if (!IsSpear(target) && !IsBox(target) && !IsPlayer(target))
                {
                    return;
                }

                int id = GetPresserId(collider);
                if (momentaryPressers.Add(id) && momentaryPressers.Count == 1)
                {
                    SetState(true, false);
                }
                return;
            }

            if (IsSpear(target))
            {
                int id = GetPresserId(collider);
                if (spearPressers.Add(id) && spearPressers.Count == 1)
                {
                    Toggle();
                }
                return;
            }

            if (IsBox(target))
            {
                int id = GetPresserId(collider);
                if (spearPressers.Add(id) && spearPressers.Count == 1)
                {
                    Toggle();
                }
                return;
            }

            if (!IsPlayer(target))
            {
                return;
            }

            int playerId = GetPresserId(collider);
            if (isToggle)
            {
                if (togglePressers.Add(playerId) && togglePressers.Count == 1)
                {
                    Toggle();
                }
                return;
            }

            if (momentaryPressers.Add(playerId) && momentaryPressers.Count == 1)
            {
                SetState(true, false);
            }
        }

        private void HandleExit(Component collider, GameObject target)
        {
            if (onWhileObjectOnTop)
            {
                if (!IsSpear(target) && !IsBox(target) && !IsPlayer(target))
                {
                    return;
                }

                int id = GetPresserId(collider);
                if (momentaryPressers.Remove(id) && momentaryPressers.Count == 0)
                {
                    SetState(false, false);
                }
                return;
            }

            if (IsSpear(target))
            {
                int id = GetPresserId(collider);
                if (spearPressers.Remove(id))
                {
                    Toggle();
                }
                return;
            }

            if (IsBox(target))
            {
                int id = GetPresserId(collider);
                if (spearPressers.Remove(id))
                {
                    Toggle();
                }
                return;
            }

            if (!IsPlayer(target))
            {
                return;
            }

            int playerId = GetPresserId(collider);
            if (isToggle)
            {
                togglePressers.Remove(playerId);
                return;
            }

            if (momentaryPressers.Remove(playerId) && momentaryPressers.Count == 0)
            {
                SetState(false, false);
            }
        }

        private bool IsSpear(GameObject target)
        {
            return useWithSpear && !string.IsNullOrWhiteSpace(spearTag) && target.CompareTag(spearTag);
        }

        private bool IsBox(GameObject target)
        {
            return useWithBox && !string.IsNullOrWhiteSpace(boxTag) && target.CompareTag(boxTag);
        }

        private bool IsPlayer(GameObject target)
        {
            return useWithPlayer && !string.IsNullOrWhiteSpace(playerTag) && target.CompareTag(playerTag);
        }

        private int GetPresserId(Component collider)
        {
            if (collider is Collider c && c.attachedRigidbody != null)
            {
                return c.attachedRigidbody.GetInstanceID();
            }

            if (collider is Collider2D c2 && c2.attachedRigidbody != null)
            {
                return c2.attachedRigidbody.GetInstanceID();
            }

            return collider.transform.root.GetInstanceID();
        }

        private void SetState(bool newState, bool suppressEvents)
        {
            if (isOn == newState)
            {
                return;
            }

            isOn = newState;
            ApplyVisuals();

            if (suppressEvents)
            {
                return;
            }

            if (isOn)
            {
                onTurnedOn?.Invoke();
            }
            else
            {
                onTurnedOff?.Invoke();
            }

            onToggled?.Invoke();
        }

        private void ApplyVisuals()
        {
            if (targetRenderers == null || targetRenderers.Length == 0)
            {
                return;
            }

            Sprite[] source = isOn ? pressedSprites : depressedSprites;
            if (source == null || source.Length == 0)
            {
                return;
            }

            bool singleSprite = source.Length == 1;
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                SpriteRenderer renderer = targetRenderers[i];
                if (renderer == null)
                {
                    continue;
                }

                if (singleSprite)
                {
                    renderer.sprite = source[0];
                    continue;
                }

                if (i < source.Length)
                {
                    renderer.sprite = source[i];
                }
            }
        }

        private void HandleLevelReset()
        {
            togglePressers.Clear();
            momentaryPressers.Clear();
            spearPressers.Clear();
            isOn = onByDefault;
            ApplyVisuals();
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawDebugGizmos)
            {
                return;
            }

            bool currentOn = Application.isPlaying ? isOn : onByDefault;
            Gizmos.color = currentOn ? onGizmoColor : offGizmoColor;
            Gizmos.DrawWireSphere(transform.position, 0.2f);

            Collider collider3D = GetComponent<Collider>();
            if (collider3D != null)
            {
                Gizmos.color = triggerGizmoColor;
                Bounds bounds = collider3D.bounds;
                Gizmos.DrawWireCube(bounds.center, bounds.size);
                return;
            }

            Collider2D collider2D = GetComponent<Collider2D>();
            if (collider2D != null)
            {
                Gizmos.color = triggerGizmoColor;
                Bounds bounds = collider2D.bounds;
                Gizmos.DrawWireCube(bounds.center, bounds.size);
            }
        }
    }
}
