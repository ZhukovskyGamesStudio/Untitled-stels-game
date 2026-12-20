using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// The van's body as something to walk into: its floor, walls, roof, seats, workbench and crates as boxes with the saloon left
    /// hollow, the sliding door's and the rear doors' openings closed while those doors are shut, and a ramp up over the
    /// steps at each while it is open (a crouched body cannot step up under the doorway's edge, PlayerMotor.StepFor). A
    /// player standing inside is carried with the moving car (<see cref="Car.CarryAt"/>). The chassis box the car pushes
    /// itself out of walls with does not meet the players (<see cref="Level.LevelMetrics.PlayersPassLayer"/>).
    /// </summary>
    public class CarShell : MonoBehaviour
    {
        [Tooltip("Every box of the shell, each on a child of its own (mirrored with the car's sides); the ones below are among them.")]
        [SerializeField] internal BoxCollider[] Boxes = System.Array.Empty<BoxCollider>();
        [Tooltip("Solid while the sliding door is shut / the ramp while it is open.")]
        [SerializeField] internal BoxCollider SlideShut;
        [SerializeField] internal BoxCollider SlideRamp;
        [Tooltip("The same at the rear doors.")]
        [SerializeField] internal BoxCollider RearShut;
        [SerializeField] internal BoxCollider RearRamp;
        [Tooltip("The stack's crates from the bottom, one box each (among Boxes): solid while that crate is fitted (ShowCrates).")]
        [SerializeField] internal BoxCollider[] Crates = System.Array.Empty<BoxCollider>();
        [Tooltip("The hollow one walks in, the car's space: from the cab seats' backs to the rear doors, the floor to the headliner.")]
        [SerializeField] internal Bounds Saloon;

        /// <summary>A body's feet a little over or under the floor (a step up the ramp, the skin's width) still stand in the saloon.</summary>
        const float FloorSlack = 0.12f;

        /// <summary>Whether feet at this point (the car's space) stand in the saloon.</summary>
        public bool Holds(Vector3 local) =>
            local.x > Saloon.min.x && local.x < Saloon.max.x && local.z > Saloon.min.z && local.z < Saloon.max.z
            && local.y > Saloon.min.y - FloorSlack && local.y < Saloon.max.y;

        /// <summary>The openings as the doors stand (<see cref="CarDoors"/>' bits).</summary>
        public void Show(byte doors)
        {
            bool slide = CarDoors.IsOpen(doors, CarDoors.Slide), rear = CarDoors.IsOpen(doors, CarDoors.Rear);
            Set(SlideShut, !slide);
            Set(SlideRamp, slide);
            Set(RearShut, !rear);
            Set(RearRamp, rear);

            static void Set(BoxCollider box, bool on)
            {
                if (box != null && box.enabled != on) box.enabled = on;
            }
        }

        /// <summary>The bottom <paramref name="count"/> crates solid (as many as stand there: <see cref="CarCrates.CountAt"/>).</summary>
        public void ShowCrates(int count)
        {
            for (int i = 0; i < Crates.Length; i++)
                if (Crates[i] != null && Crates[i].enabled != i < count) Crates[i].enabled = i < count;
        }

        /// <summary>To the other side with the model (<see cref="CarLook.Mirror(Transform)"/>): a box is the same box turned over, only its place and tilt change.</summary>
        public void Mirror()
        {
            foreach (var box in Boxes)
            {
                if (box == null) continue;
                var t = box.transform;
                var p = t.localPosition;
                t.localPosition = new Vector3(-p.x, p.y, p.z);
                t.localRotation = CarLook.Mirror(t.localRotation);
            }
            Saloon.center = new Vector3(-Saloon.center.x, Saloon.center.y, Saloon.center.z);
        }
    }
}
