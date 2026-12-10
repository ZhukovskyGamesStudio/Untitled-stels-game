using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>A thing lying in the car's bed on its cells (prefab Vehicles/CargoPiece, shown by <see cref="Car"/> at <see cref="Cargo.Place"/>): E takes it into the backpack.</summary>
    public class CargoPiece : Interactable
    {
        // what it takes from the run (null with no game)
        static bool InRun => Game.Run.Active;
        static Stealth.Game.IRunView View => Game.Run.View;

        [SerializeField] internal MeshFilter MeshFilter;
        [SerializeField] internal MeshRenderer Renderer;

        public CargoItem Item { get; private set; }
        /// <summary>A piece in the bed is taken with E; one in the shredder's mouth (index −1) only shows what is being eaten.</summary>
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
                // in the bed it lies on its thinnest side along its cells, as on the shelves (RaccoonPack.RestOf); in the
                // shredder's mouth it stays as it stands (the shredder turns it itself)
                if (index >= 0)
                {
                    var rest = Game.RaccoonPack.RestOf(item.Shape, model, MeshFilter.sharedMesh);
                    m_Special.transform.SetLocalPositionAndRotation(rest.Offset, rest.Turn);
                }
            }
            Renderer.forceRenderingOff = m_Special != null;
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

        public override string Prompt(PlayerController player, out bool available)
        {
            available = true;
            return Loc.T("use.cargo");
        }
    }
}
