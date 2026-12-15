using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Stealth.Configs;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The team in the car, for a clipping check outside the engine: every seat taken by a player's body seated as the game
    /// seats it (the body's root <see cref="PlayerUseActions.ModelUnderSeat"/> under the seat point, the car's turn; the
    /// driver's hands on the rim at ten to two, <see cref="Car.WheelGrip"/>, his feet on the pedals, <see cref="CarDash"/>), the departments in turn, and Linus asleep
    /// where the car shows him (<see cref="CarUpgradeLook.KennelMule"/>). Their meshes baked in their poses and written,
    /// one object a renderer (S&lt;seat&gt;_&lt;part&gt;, Linus_&lt;part&gt;), to Logs/occupants/&lt;car&gt;.obj in the car
    /// model's Blender frame (Blender = (−x, −z, y) of the car's own): Tools/Blender/car_check.py --occupants reads it and
    /// shows what goes through what. Menu Stealth → Car Occupants, or batch (the editor closed):
    /// <c>Unity -batchmode -projectPath . -executeMethod Stealth.EditorTools.CarOccupants.Batch -logFile Logs/occupants.log</c>
    /// (VAN=0 — the pickup, RIGHT=1 — the car right-hand drive: its bodies sit in the mirrored car, so check them against
    /// a model mirrored back, not the FBX as built).
    /// </summary>
    public static class CarOccupants
    {
        const string VanPath = "Assets/_Game/Prefabs/Vehicles/Van.prefab", PickupPath = "Assets/_Game/Prefabs/Vehicles/Car.prefab";

        [MenuItem("Stealth/Car Occupants")]
        public static void Menu() => Write();

        /// <summary>Seats the bodies and writes the file; false when there is no car to seat them in.</summary>
        static bool Write()
        {
            string Env(string n, string or) => string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable(n)) ? or : System.Environment.GetEnvironmentVariable(n);
            bool isVan = Env("VAN", "1") != "0";
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<Car>(isVan ? VanPath : PickupPath);
            if (prefab == null) { Debug.LogError("[Occupants] no car prefab"); return false; }
            var car = Object.Instantiate(prefab);
            car.ApplySides(new CarSettings { LeftHandDrive = Env("RIGHT", "0") != "1" });

            var obj = new StringBuilder("# the team in the car: Tools/Blender/car_check.py --occupants\n");
            int offset = 1;
            for (int seat = 0; seat < car.SeatCount; seat++)
            {
                var rig = Sit(car, seat, seat % GameConfig.Load().Styles.PlayerHumans.Length);
                offset = Bake(rig.gameObject, car.transform, $"S{seat}", obj, offset);
                Object.DestroyImmediate(rig.gameObject);
            }
            var look = car.GetComponent<CarUpgradeLook>();
            if (look != null && look.KennelMule != null)
            {
                look.KennelMule.SetActive(true);
                offset = Bake(look.KennelMule, car.transform, "Linus", obj, offset);
            }
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "occupants");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, (isVan ? "van" : "pickup") + ".obj");
            File.WriteAllText(path, obj.ToString());
            Debug.Log($"[Occupants] {car.SeatCount} seated{(look != null && look.KennelMule != null ? " and Linus" : "")} → {path}");
            Object.DestroyImmediate(car.gameObject);
            return true;
        }

        /// <summary>A dressed body of a department on a seat as the game seats it; the driver's hands on the wheel, his feet on the pedals as the car's motor has them.</summary>
        internal static HumanRig Sit(Car car, int seat, int dept)
        {
            var styles = GameConfig.Load().Styles;
            var go = Object.Instantiate(styles.PlayerHumans[dept]);
            var rig = go.GetComponent<HumanRig>();
            if (go.TryGetComponent<HumanWardrobe>(out var wardrobe)) wardrobe.Dress(styles.OutfitFor(dept), styles.Wardrobe);
            rig.ApplyLook(rig.PresetLook);
            PlayerPaint.Paint(go.transform, dept, (Department)dept);
            rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            rig.Animator.Rebind();
            go.transform.SetPositionAndRotation(Under(car, seat), car.transform.rotation);
            if (seat == 0 && car.Steering != null)
            {
                float hands = CarLook.HandsAt;
                var a = car.WheelGrip(-hands, 0f, out var hub, out var column);
                var b = car.WheelGrip(hands, 0f, out _, out _);
                if (car.HandsCrossed(go.transform.right)) (a, b) = (b, a);
                rig.Controls.HoldWheel(car.transform, a, b, hub, column);
                if (car.Dash != null && car.Dash.HasPedals) car.Dash.Feet(rig.Controls, car.Motor);
            }
            rig.Eyes = null;
            rig.Passenger = seat > 0;
            rig.SeatFloor = PlayerUseActions.ModelUnderSeat - car.SeatHeight(seat);
            rig.Pose(0f, false, false, 0f, true, BodyPose.None, 0f, holding: false);
            rig.Settle();
            Settle(rig, car, seat);
            return rig;
        }

        static Vector3 Under(Car car, int seat) => car.Seats[seat].position - Vector3.up * PlayerUseActions.ModelUnderSeat;

        /// <summary>Over a second of the seated take, so the hands and feet are where they go.</summary>
        internal static void Settle(HumanRig rig, Car car, int seat)
        {
            for (float t = 0f; t < 1.2f; t += 1f / 30f)
            {
                rig.Pose(0f, false, false, 0f, true, BodyPose.None, 0f, holding: false);
                rig.Animator.Update(1f / 30f);
                rig.transform.SetPositionAndRotation(Under(car, seat), car.transform.rotation); // (a take's root motion: the body stays on its seat, before its hands go to the wheel)
                rig.AfterAnimation(1f / 30f);
            }
        }

        /// <summary>Every renderer under <paramref name="root"/> in its present pose, written as an OBJ object each in the car's Blender frame.</summary>
        static int Bake(GameObject root, Transform car, string who, StringBuilder obj, int offset)
        {
            var inv = CultureInfo.InvariantCulture;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                Mesh mesh;
                Matrix4x4 toWorld;
                if (r is SkinnedMeshRenderer skin)
                {
                    mesh = new Mesh();
                    skin.BakeMesh(mesh, true);
                    toWorld = skin.transform.localToWorldMatrix; // (baked with the scale: in the transform's own space)
                }
                else if (r.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
                {
                    mesh = filter.sharedMesh;
                    toWorld = r.transform.localToWorldMatrix;
                }
                else continue;
                if (!mesh.isReadable && !(r is SkinnedMeshRenderer)) continue;
                var verts = mesh.vertices;
                if (verts.Length == 0) continue;
                obj.Append("o ").Append(who).Append('_').Append(r.name.Replace(' ', '_')).Append('\n');
                bool flipped = toWorld.determinant < 0f;
                foreach (var v in verts)
                {
                    var p = car.InverseTransformPoint(toWorld.MultiplyPoint3x4(v));
                    obj.Append("v ").Append((-p.x).ToString("F4", inv)).Append(' ').Append((-p.z).ToString("F4", inv)).Append(' ').Append(p.y.ToString("F4", inv)).Append('\n');
                }
                // (the frame change reflects: the faces turned back so their normals still point out; a reflected part twice)
                var tris = mesh.triangles;
                for (int i = 0; i < tris.Length; i += 3)
                {
                    int a = tris[i] + offset, b = tris[i + 1] + offset, c = tris[i + 2] + offset;
                    if (flipped) (b, c) = (c, b);
                    obj.Append("f ").Append(a).Append(' ').Append(c).Append(' ').Append(b).Append('\n');
                }
                offset += verts.Length;
                if (r is SkinnedMeshRenderer) Object.DestroyImmediate(mesh);
            }
            return offset;
        }

        /// <summary>Batch entry: the file, then quit.</summary>
        public static void Batch()
        {
            int code = 0;
            try { code = Write() ? 0 : 1; }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            BatchExit.Quit(code);
        }
    }
}
