using Stealth.Game;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// The dash alive on every peer: the dials' needles show the fuel in the tank, the revs, the speed and the temperature
    /// (<see cref="CarGauges"/>, <see cref="Car.Motor"/>), the pedals go down under the driver's feet. The parts are the
    /// model's (Tools/Blender/car.py needles(), van.py pedal_steel()): a needle stands straight up its dial with its origin on
    /// the hub, a pedal's origin is on its hinge across the car. The pickup has needles only.
    /// </summary>
    [DefaultExecutionOrder(-19)] // right after the car has moved, before the drivers' feet are put on the pedals
    public class CarDash : MonoBehaviour
    {
        static IRunView View => Run.View;

        /// <summary>A pedal: what turns about its hinge, how far, and its pad (where the foot is).</summary>
        [System.Serializable]
        public class Pedal
        {
            [Tooltip("The pedal's parts (its arm, its pad), each with its origin on the hinge.")]
            [SerializeField] internal Transform[] Parts = System.Array.Empty<Transform>();
            [Tooltip("The pad's renderer: the foot is put on its middle.")]
            [SerializeField] internal MeshFilter Pad;
            [Tooltip("How far it turns about its hinge when pressed to the floor, degrees.")]
            [SerializeField] internal float Travel = 12f;

            /// <summary>The pad's middle now, in the world.</summary>
            public Vector3 Middle => Pad.transform.TransformPoint(Pad.sharedMesh.bounds.center);

            internal bool Made => Pad != null && Pad.sharedMesh != null;
        }

        [SerializeField] internal Car Car;
        [Header("Needles (straight up their dials)")]
        [SerializeField] internal Transform Fuel;
        [SerializeField] internal Transform Revs;
        [SerializeField] internal Transform Speed;
        [SerializeField] internal Transform Heat;
        [Header("Pedals (none on the pickup)")]
        [SerializeField] internal Pedal Gas = new();
        [SerializeField] internal Pedal Brake = new();
        [SerializeField] internal Pedal Clutch = new();

        /// <summary>The dials' face as the model has it (car.py POD_N in Unity's axes): from the face to the driver.</summary>
        static readonly Vector3 FaceAxis = new(0f, Mathf.Sin(20f * Mathf.Deg2Rad), -Mathf.Cos(20f * Mathf.Deg2Rad));

        float m_Fuel;

        /// <summary>The car has pedals for the driver's feet.</summary>
        public bool HasPedals => Gas.Made && Brake.Made && Clutch.Made;

        /// <summary>The driver's feet to the pedals as they stand: the left one rests on the floor beside the clutch, towards the door.</summary>
        internal void Feet(Player.HumanRigControls driver, CarEngine motor)
        {
            var t = Car.transform;
            var floor = Gas.Parts[0].position;                                  // (the accelerator's hinge lies on the floor)
            var clutch = Clutch.Middle;
            var rest = clutch + t.up * Vector3.Dot(floor - clutch, t.up) - t.forward * RestBehind - t.right * RestAside;
            driver.HoldPedals(t, Gas.Middle, Brake.Middle, clutch, rest, motor.Brake > 0.02f, motor.Clutch > 0.02f);
        }

        /// <summary>Where the left foot rests from under the clutch's pad: so far back and to the left, metres.</summary>
        const float RestBehind = 0.06f, RestAside = 0.03f;

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CarDash.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (Car == null) return;
            float fuel = View != null ? CarGauges.FuelShare(View.Collected, View.FuelNeeded, Car.Settings.TankDrives) : 0.5f;
            m_Fuel = Mathf.Lerp(m_Fuel, fuel, 1f - Mathf.Exp(-2f * Time.deltaTime)); // (the float in the tank is slow)
            if (Mathf.Abs(m_Fuel - fuel) < 1e-5f) m_Fuel = fuel; // (settled: the needle stops for good)
            Show(m_Fuel, Car.Speed, Car.Motor, m_Shown);
        }

        /// <summary>What each needle and pedal shows now, degrees (NaN: not yet): a part that would stay so is not written again.</summary>
        readonly float[] m_Shown = { float.NaN, float.NaN, float.NaN, float.NaN, float.NaN, float.NaN, float.NaN };

        /// <summary>The needles and the pedals as they stand for this (also for an editor picture: no frames run there).</summary>
        internal void Show(float fuel, float speed, CarEngine motor)
        {
            Show(fuel, speed, motor, null);
            System.Array.Fill(m_Shown, float.NaN);
        }

        void Show(float fuel, float speed, CarEngine motor, float[] shown)
        {
            Turn(Fuel, CarGauges.Small(fuel), shown, 0);
            Turn(Revs, CarGauges.Revs(motor.Revs), shown, 1);
            Turn(Speed, CarGauges.Speed(speed), shown, 2);
            Turn(Heat, CarGauges.Small(motor.Heat), shown, 3);
            Press(Gas, motor.Gas, shown, 4);
            Press(Brake, motor.Brake, shown, 5);
            Press(Clutch, motor.Clutch, shown, 6);
        }

        /// <summary>The part's angle is new (always so with no record of what it shows).</summary>
        static bool Changed(float[] shown, int slot, float degrees)
        {
            if (shown == null) return true;
            if (shown[slot] == degrees) return false;
            shown[slot] = degrees;
            return true;
        }

        static void Turn(Transform needle, float degrees, float[] shown, int slot)
        {
            if (!Changed(shown, slot, degrees)) return;
            // (the needles' parts rest unturned in the model: the import bakes its axes; + is clockwise for whoever faces the dial)
            if (needle != null) needle.localRotation = Quaternion.AngleAxis(degrees, FaceAxis);
        }

        static void Press(Pedal pedal, float share, float[] shown, int slot)
        {
            float degrees = pedal.Travel * share;
            if (!Changed(shown, slot, degrees)) return;
            // pressed, the pad goes ahead: the hanging pedals' and the floor-hinged gas alike turn by the sign of their travel
            foreach (var part in pedal.Parts)
                if (part != null) part.localRotation = Quaternion.Euler(degrees, 0f, 0f);
        }
    }
}
