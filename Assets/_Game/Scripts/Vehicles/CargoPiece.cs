using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>A thing lying loose on the car's floor (prefab Vehicles/CargoPiece, shown by <see cref="Car"/> at <see cref="Cargo.Place"/>): E takes it into the backpack.</summary>
    public class CargoPiece : Interactable
    {
        // what it takes from the run (null with no game)
        static bool InRun => Game.Run.Active;
        static Stealth.Game.IRunView View => Game.Run.View;

        [SerializeField] internal MeshFilter MeshFilter;
        [SerializeField] internal MeshRenderer Renderer;

        public CargoItem Item { get; private set; }
        /// <summary>A piece on the floor is taken with E; one in the shredder's mouth (index −1) only shows what is being eaten.</summary>
        public override bool Usable(PlayerController player) => Index >= 0;

        public override UseKind Kind => UseKind.CarCargo;
        public override float Reach => 2.2f;
        public override Vector3 Point => transform.position;
        public override float AimRadius => 0.3f; // pieces lie close together: the one looked at
        public override Transform ReachRoot => GetComponentInParent<Car>() is Car car ? car.transform : transform; // inside the bed's walls

        public void Show(int index, CargoItem item, ItemVisuals visuals)
        {
            Index = index;
            if (Item.Equals(item) && MeshFilter.sharedMesh != null) return;
            Item = item;
            if (visuals == null) return;
            MeshFilter.sharedMesh = visuals.Meshes[Mathf.Clamp(item.Shape, 0, visuals.Meshes.Length - 1)];
            Renderer.sharedMaterial = visuals.ColorMaterials[Mathf.Clamp(item.Color, 0, visuals.ColorMaterials.Length - 1)];
            // a tool with a model of its own (the lure speaker): that model, as on the floor, not the tinted piece
            var model = visuals.Models != null && item.Shape < visuals.Models.Length ? visuals.Models[item.Shape] : null;
            if (m_Special != null && (model == null || m_Special.name != model.name)) { Destroy(m_Special); m_Special = null; }
            if (model != null && m_Special == null)
            {
                m_Special = Instantiate(model, transform);
                m_Special.name = model.name;
                Level.VisualStyles.Dress(m_Special);
            }
            Renderer.forceRenderingOff = m_Special != null;
            // on the floor it stands as on a room's floor (WorldItem): its lowest point on the floor; in the shredder's mouth
            // it stays as it is (the shredder turns it itself)
            if (index >= 0) Settle();
            // a blueprint's face: what it takes and a «?» for what it makes, as on the floor (WorldItem) — without it the
            // sheet lay blank, as if face down (play of P46, 2026-12-05)
            ShowSheet(m_Special, item.Shape, item.Color, visuals);
        }

        /// <summary>The face of a blueprint's model (<see cref="BlueprintSheet"/>), if the thing is one: its colour byte is its recipe.</summary>
        public static void ShowSheet(GameObject model, int shape, int color, ItemVisuals visuals)
        {
            if (shape != ItemCatalog.Blueprint || model == null || !model.TryGetComponent(out BlueprintSheet sheet)) return;
            sheet.Show(color, visuals.Icons, InRun && BenchRules.IsKnown(View.KnownRecipes, color));
        }

        GameObject m_Special;

        /// <summary>How far over the floor the piece's origin stands so the shown model's lowest point is on it, metres.</summary>
        public float Lift { get; private set; }

        /// <summary>The shown model (its own or the tinted piece) at rest, as on a room's floor: <see cref="Lift"/> from its lowest point.</summary>
        void Settle()
        {
            if (m_Special == null)
            {
                var mesh = MeshFilter.sharedMesh;
                Lift = mesh != null ? -mesh.bounds.min.y : 0f;
                return;
            }
            m_Special.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            float low = float.MaxValue;
            foreach (var r in m_Special.GetComponentsInChildren<Renderer>())
                low = Mathf.Min(low, r.bounds.min.y - transform.position.y);
            Lift = low < float.MaxValue ? -low : 0f;
        }

        public override string Prompt(PlayerController player, out bool available)
        {
            available = true;
            return Loc.T("use.cargo");
        }
    }
}
