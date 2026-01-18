using UnityEngine;
using ThiccTapeman.Input;

namespace ThiccTapeman.Movement
{
    public abstract class MovementAbility : ScriptableObject
    {
        [Header("Default")]
        public string actionMap = "Player";
        public bool activeByDefault;
        public bool lockOthersWhilePerforming;

        [HideInInspector] public bool currentlyActive;
        [HideInInspector] public bool isPerforming;

        /// <summary>
        /// Initializes it with the manager.
        /// </summary>
        /// <param name="inputManager">The input manager that will be used</param>
        /// <param name="rb">The rigidbody that the movement is linked too</param>
        public virtual void Initialize(InputManager inputManager, Rigidbody2D rb) { }

        /// <summary>
        /// Initializes it with the manager for 3D rigidbodies.
        /// </summary>
        /// <param name="inputManager">The input manager that will be used</param>
        /// <param name="rb">The rigidbody that the movement is linked too</param>
        public virtual void Initialize(InputManager inputManager, Rigidbody rb) { }

        /// <summary>
        /// Called when the inputmananger issues OnLoad.
        /// </summary>
        public virtual void Awake() { }

        /// <summary>
        /// Calls every tick if no other ability is locking it.
        /// </summary>
        public virtual void Tick() { }

        /// <summary>
        /// Calls before every tick to get the inputs.
        /// </summary>
        public virtual void Inputs() { }

        /// <summary>
        /// Calls late every tick
        /// </summary>
        public virtual void LateTick() { }

        /// <summary>
        /// Calls OnDrawGizmos, red gizmos if the ability is currently locked
        /// </summary>
        public virtual void DrawGizmos() { }

        /// <summary>
        /// Calls OnDrawGizmosSelected, red gizmos if the ability is currently locked
        /// </summary>
        public virtual void DrawGizmosSelected() { }
    }

}
