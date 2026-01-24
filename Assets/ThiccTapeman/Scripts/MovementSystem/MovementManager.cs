using System;
using ThiccTapeman.Input;
using UnityEngine;

namespace ThiccTapeman.Movement
{
    public class MovementManager : MonoBehaviour
    {
        [SerializeField] private Rigidbody2D rb;
        [SerializeField] private Rigidbody rb3d;
        [SerializeField] private MovementAbility[] abilities;
        [SerializeField] private InputManager inputManager;

        private bool inputHasLoaded = false;

        public void Awake()
        {
            if (rb == null)
            {
                rb = GetComponent<Rigidbody2D>();
            }
            if (rb3d == null)
            {
                rb3d = GetComponent<Rigidbody>();
            }

            if (inputManager == null)
            {
                inputManager = InputManager.GetInstance();
            }

            if (abilities != null)
            {
                for (int i = 0; i < abilities.Length; i++)
                {
                    if (abilities[i] == null) continue;
                    abilities[i] = Instantiate(abilities[i]);
                }
            }

            inputManager.OnLoad += OnInputLoad;
        }

        public T GetAbility<T>() where T : MovementAbility
        {
            if (abilities == null) return null;
            for (int i = 0; i < abilities.Length; i++)
            {
                if (abilities[i] is T typed)
                {
                    return typed;
                }
            }
            return null;
        }

        private void OnInputLoad()
        {
            inputHasLoaded = true;
            inputManager.OnLoad -= OnInputLoad;

            foreach (var ability in abilities)
            {
                if (ability == null) continue;
                if (rb != null)
                {
                    ability.Initialize(inputManager, rb);
                }
                else
                {
                    ability.Initialize(inputManager, rb3d);
                }
                ability.Awake();
                ability.currentlyActive = ability.activeByDefault;
            }
        }

        private void Update()
        {
            if (!inputHasLoaded) return;
            bool hasLockingAbility = false;

            foreach (var ability in abilities)
            {
                if (ability == null) continue;
                if (!ability.currentlyActive) continue;
                if (ability.isPerforming && ability.lockOthersWhilePerforming)
                {
                    hasLockingAbility = true;
                    break;
                }
            }

            foreach (var ability in abilities)
            {
                if (ability == null) continue;
                if (!ability.currentlyActive) continue;
                if (hasLockingAbility && !(ability.isPerforming && ability.lockOthersWhilePerforming)) continue;
                ability.Inputs();
                ability.Tick();
            }
        }

        private void LateUpdate()
        {
            if (!inputHasLoaded) return;
            bool hasLockingAbility = false;

            foreach (var ability in abilities)
            {
                if (ability == null) continue;
                if (!ability.currentlyActive) continue;
                if (ability.isPerforming && ability.lockOthersWhilePerforming)
                {
                    hasLockingAbility = true;
                    break;
                }
            }

            foreach (var ability in abilities)
            {
                if (ability == null) continue;
                if (!ability.currentlyActive) continue;
                if (hasLockingAbility && !(ability.isPerforming && ability.lockOthersWhilePerforming)) continue;
                ability.LateTick();
            }
        }

        /// <summary>
        /// Draws the gizmos for all abilities
        /// </summary>
        private void OnDrawGizmos()
        {

            foreach (var ability in abilities)
            {
                if (ability == null) continue;

                Color previousColor = Gizmos.color;
                Gizmos.color = Color.red;
                ability.DrawGizmos();
                Gizmos.color = previousColor;
                continue;
            }
        }

        /// <summary>
        /// Draws the gizmos for all abilities when selected
        /// </summary>
        private void OnDrawGizmosSelected()
        {


            foreach (var ability in abilities)
            {
                if (ability == null) continue;

                Color previousColor = Gizmos.color;
                Gizmos.color = Color.red;
                ability.DrawGizmosSelected();
                Gizmos.color = previousColor;
                continue;
            }
        }
    }
}
