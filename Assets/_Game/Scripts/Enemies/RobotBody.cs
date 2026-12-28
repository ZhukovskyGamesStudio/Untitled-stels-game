using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// A robot's body: everything that follows from its model and nothing about how it behaves — the model with its baked
    /// pivots and legs, the arm it drags a body with, its eye and indicator points, its lens and lamps, its status light,
    /// the slot carried loot shows in and how big its capsule is. The root of a body prefab
    /// (<c>Prefabs/Robots/Bodies/&lt;Kind&gt;Body.prefab</c>), placed under a robot's shell by <see cref="RobotParts"/>, so
    /// another model is another body prefab and never a rebuilt robot.
    /// </summary>
    public class RobotBody : MonoBehaviour
    {
        [Tooltip("The model (the FBX with its *_Pivot parents): what the animator leans, bobs and swells.")]
        [SerializeField] internal Transform Model;
        [Tooltip("Where its eye is: sight rays start here.")]
        [SerializeField] internal Transform Eye;
        [Tooltip("The point the HUD's indicators point to.")]
        [SerializeField] internal Transform Point;

        [Header("Size")]
        [Tooltip("Capsule and navmesh agent radius, metres.")]
        [SerializeField] internal float Radius = 0.4f;
        [Tooltip("Capsule height, metres (at least twice the radius).")]
        [SerializeField] internal float Height = 2f;
        [Tooltip("The capsule's centre over the robot's pivot, metres.")]
        [SerializeField] internal float CenterY = 1f;
        [Tooltip("Navmesh agent height, metres.")]
        [SerializeField] internal float AgentHeight = 2f;

        [Header("Lights")]
        [Tooltip("The model's lens (the part named exactly Eye): blue on a robot that sees, a lamp like the others on one that does not.")]
        [SerializeField] internal Renderer[] Lens = new Renderer[0];
        [Tooltip("The model's other glowing parts: they go with its hearing (yellow, or dark on a deaf robot).")]
        [SerializeField] internal Renderer[] Lamps = new Renderer[0];
        [SerializeField] internal Light StatusLight;

        [Tooltip("Where a shot or a net leaves it, forward along the barrel; empty for a robot that throws nothing.")]
        [SerializeField] internal Transform Muzzle;

        [Header("Dragging a body")]
        [Tooltip("The upper link of the arm it drags a body with, a pivot at the shoulder; empty for a robot that carries no one.")]
        [SerializeField] internal Transform DragUpper;
        [SerializeField] internal Transform DragFore;
        [Tooltip("The arm's shoulder, elbow and the middle of its hand as modelled, in the model's space.")]
        [SerializeField] internal Vector3 DragShoulder, DragElbow, DragHand;

        [Header("A weapon")]
        [Tooltip("Its weapon against robots where it hangs (the hammer on the nurse's belt); empty for a robot with none.")]
        [SerializeField] internal GameObject WeaponStowed;
        [Tooltip("The same weapon in the hand of the dragging arm, switched off in the prefab: the animator shows one of the two.")]
        [SerializeField] internal GameObject WeaponDrawn;

        [Header("Cargo")]
        [Tooltip("The arm it loads with (the worker): its two links and the gripper, pivots at the shoulder, the elbow and the wrist, beside the cargo slot; empty for a robot without one.")]
        [SerializeField] internal Transform ArmUpper;
        [SerializeField] internal Transform ArmFore, ArmHand;
        [Tooltip("The gripper's two fingers, children of the wrist.")]
        [SerializeField] internal Transform[] ArmFingers = new Transform[0];
        [Tooltip("Where what it carries shows (the thing's model hangs here); empty for a robot that carries nothing.")]
        [SerializeField] internal Transform CargoSlot;
    }
}
