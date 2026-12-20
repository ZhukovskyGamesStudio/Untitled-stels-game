using Stealth.Audio;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The inventory and the car's workbench (<see cref="PlayerController.AtBench"/>): its 4 x 4 grid above the backpack,
    /// «combine» right of it with what will come of it over the button — the result's picture and name if the team has
    /// made these things into it this run (<see cref="BenchRules.KnownResult"/>), «result unknown» if not — and an (i)
    /// that tells the rules on hover. Things go on and off the bench by drag as between the backpack and the stash, and
    /// straight from the car's crates (<see cref="InventoryCratesView"/>, open over it).
    /// </summary>
    public sealed class InventoryBenchView
    {
        // what it takes from the run (null with no game)
        static TeamStash Bench => Run.Bench;
        static bool InRun => Run.Active;
        static IRunView View => Run.View;

        readonly InventoryUI m_Ui;

        internal InventoryBenchView(InventoryUI owner)
        {
            m_Ui = owner;
        }

        static Sprite s_Question;

        UiPool<InventoryBlockView> m_BenchItems;

        internal UiPool<Image> BenchIconPool, BenchHighlightPool;

        int m_CombineSeen = -1;

        DrawnFrom<(TeamStash of, int version, int dragged, int recipes, int language)> m_Things;

        (int version, int mask, int result) m_KnownFor = (-1, 0, -1);

        float m_FeedbackUntil;

        string m_Feedback;

        int m_FeedbackShape = -1;

        internal static TeamStash BenchStash => InRun ? Bench : null;

        internal void AwakeBench()
        {
            if (m_Ui.QuestionIcon != null) s_Question = m_Ui.QuestionIcon;
            if (m_Ui.HighlightPrefab != null) s_Sticker = m_Ui.HighlightPrefab.sprite;
            if (m_Ui.BenchItems == null) return;
            m_BenchItems = new UiPool<InventoryBlockView>(m_Ui.BlockPrefab, m_Ui.BenchItems);
            BenchIconPool = new UiPool<Image>(m_Ui.HighlightPrefab, m_Ui.BenchItems);
            BenchHighlightPool = new UiPool<Image>(m_Ui.HighlightPrefab, m_Ui.BenchHighlights);
        }

        bool BenchOpen(PlayerController me) => m_Ui.BenchPanel != null && me != null && me.AtBench && BenchStash != null;

        /// <summary>What on the bench's panel the cursor is over: its grid (and the cell), «combine», the (i), or nothing.</summary>
        internal InventoryUI.Target BenchTarget(PlayerController me, out Vector2Int cell)
        {
            cell = default;
            if (!BenchOpen(me)) return InventoryUI.Target.None;
            if (InventoryUI.CellIn(m_Ui.BenchGrid, null, m_Ui.MouseScreen, out cell)) return InventoryUI.Target.Bench;
            if (m_Ui.CombineButton != null && RectTransformUtility.RectangleContainsScreenPoint(m_Ui.CombineButton, m_Ui.MouseScreen, null)) return InventoryUI.Target.Combine;
            if (m_Ui.InfoZone != null && RectTransformUtility.RectangleContainsScreenPoint(m_Ui.InfoZone, m_Ui.MouseScreen, null)) return InventoryUI.Target.Info;
            return InventoryUI.Target.None;
        }

        internal void BeginBenchDrag(InventoryUI.Target over, Vector2Int cell, PlayerInventory inv, bool press)
        {
            var bench = BenchStash;
            if (bench == null) return;
            if (over == InventoryUI.Target.Combine)
            {
                if (press && BenchRules.CanCombine(bench.Items.Count))
                {
                    inv.Bench.RequestCombine();
                    Sfx.Ui(Sfx.Bank?.Click, 0.8f);
                }
                return;
            }
            if (over != InventoryUI.Target.Bench) return;
            int idx = bench.IndexAt(cell);
            if (idx < 0) return;
            var e = bench.Items[idx];
            m_Ui.TooltipText = ItemCatalog.Describe(e.Shape, e.Color);
            if (!press) return;
            m_Ui.Source = InventoryUI.DragSource.Bench;
            m_Ui.DragBenched = e;
            m_Ui.StartShape(e, cell);
        }

        /// <summary>The dragged thing let go over a cell of the bench.</summary>
        internal void DropOnBench(PlayerInventory inv, byte x, byte y, byte rot)
        {
            var bench = BenchStash;
            if (bench == null) return;
            bool placed = true;
            if (m_Ui.Source == InventoryUI.DragSource.Inventory && bench.CanPlace(m_Ui.DragShape, rot, x, y)) inv.Bench.RequestBench(m_Ui.DragIndex, x, y, rot);
            else if (m_Ui.Source == InventoryUI.DragSource.Bench && bench.CanPlace(m_Ui.DragShape, rot, x, y, bench.IndexOf(m_Ui.DragBenched))) inv.Bench.RequestBenchMove(m_Ui.DragBenched, x, y, rot);
            else if (m_Ui.Source == InventoryUI.DragSource.Crate && bench.CanPlace(m_Ui.DragShape, rot, x, y)) { m_Ui.CratesView.CrateToBench(inv, x, y, rot); return; }
            else placed = false;
            if (placed) Sfx.Ui(Sfx.Bank?.Stash, 0.8f, Sfx.Group.Items);
        }

        /// <summary>A thing from the bench let go off its grid: into the first free spot of the backpack.</summary>
        internal void BenchToBackpack(PlayerInventory inv)
        {
            if (inv.Backpack.FindSpot(m_Ui.DragShape, out var x, out var y, out var r)) { inv.Bench.RequestUnbench(m_Ui.DragBenched, x, y, r); Sfx.Ui(Sfx.Bank?.Pickup, 0.8f, Sfx.Group.Items); }
            else m_Ui.FullUntil = Time.time + 1.5f;
        }

        internal void HighlightBench(Vector2Int target, bool ok)
        {
            if (BenchHighlightPool == null) return;
            foreach (var cc in ItemCatalog.RotatedCells(m_Ui.DragShape, m_Ui.DragRot))
            {
                var h = BenchHighlightPool.Next();
                h.rectTransform.anchoredPosition = new Vector2((target.x + cc.x) * InventoryUI.Cell + 1, -((target.y + cc.y) * InventoryUI.Cell + 1));
                h.color = ok ? UiPalette.MarkGreen.A(0.45f) : UiPalette.Stamp.A(0.4f);
            }
        }

        internal void DrawBench(PlayerController me, PlayerInventory inv)
        {
            bool open = BenchOpen(me);
            if (m_Ui.BenchPanel == null) return;
            if (m_Ui.BenchPanel.activeSelf != open) m_Ui.BenchPanel.SetActive(open);
            var gm = View;
            if (!open && InRun) m_CombineSeen = gm.LastCombine; // (what came of a press while it was shut is old news)
            if (!open || m_BenchItems == null) return;
            var bench = Bench;
            bool dragging = m_Ui.Source != InventoryUI.DragSource.None;
            int taken = m_Ui.Source == InventoryUI.DragSource.Bench ? bench.IndexOf(m_Ui.DragBenched) : -1;
            if (m_Things.Renew((bench, bench.Version, taken, View.KnownRecipes, Loc.Version))) DrawThings(bench, taken);

            // what the last press of «combine» did, for a moment: made / nothing came of it / one thing broke
            if (gm.LastCombine != m_CombineSeen)
            {
                bool first = m_CombineSeen < 0;
                m_CombineSeen = gm.LastCombine;
                var outcome = (GameManager.BenchOutcome)(gm.LastCombine & 0xFF);
                int shape = gm.LastCombine >> 8 & 0xFF;
                if (!first && outcome != GameManager.BenchOutcome.None)
                {
                    m_FeedbackUntil = Time.time + 2.5f;
                    m_FeedbackShape = outcome == GameManager.BenchOutcome.Failed ? -1 : shape;
                    m_Feedback = outcome switch
                    {
                        GameManager.BenchOutcome.Made => Loc.F("bench.made", Loc.T(ItemCatalog.NameKey(shape))),
                        GameManager.BenchOutcome.Broke => Loc.F("bench.broke", ItemName(shape)),
                        _ => Loc.T("bench.failed"),
                    };
                    var bank = Sfx.Bank;
                    Sfx.Ui(outcome == GameManager.BenchOutcome.Made ? bank?.Pickup : bank?.Drop, 0.9f, Sfx.Group.Items);
                }
            }

            if (bench.Version != m_KnownFor.version || View.KnownRecipes != m_KnownFor.mask)
                m_KnownFor = (bench.Version, View.KnownRecipes, BenchRules.KnownResult(bench.Items, gm.Book, View.KnownRecipes));
            int known = m_KnownFor.result;
            string label;
            Sprite picture = null;
            if (Time.time < m_FeedbackUntil)
            {
                label = m_Feedback;
                if (m_FeedbackShape >= 0) picture = InventoryUI.IconOf(m_FeedbackShape);
            }
            else if (known >= 0)
            {
                byte result = gm.Book.Get(known).Result;
                label = Loc.T(ItemCatalog.NameKey(result));
                picture = InventoryUI.IconOf(result);
            }
            else label = Loc.T("bench.unknown");
            if (m_Ui.ResultIcon != null)
            {
                Ui.Show(m_Ui.ResultIcon, picture != null);
                if (picture != null && m_Ui.ResultIcon.sprite != picture) { m_Ui.ResultIcon.sprite = picture; m_Ui.ResultIcon.preserveAspect = true; }
            }
            InventoryGridView.SetIfChanged(m_Ui.ResultLabel, label);
            bool can = BenchRules.CanCombine(bench.Items.Count);
            bool over = !dragging && me.CursorMode && m_Ui.MouseTarget(me, out _) == InventoryUI.Target.Combine;
            if (m_Ui.CombineBackground != null)
                m_Ui.CombineBackground.color = !can ? UiPalette.ClosedSteel : over ? UiPalette.PickedSteel : Color.white;
            if (m_Ui.InfoTip != null)
            {
                bool tip = !dragging && me.CursorMode && m_Ui.MouseTarget(me, out _) == InventoryUI.Target.Info;
                if (m_Ui.InfoTip.activeSelf != tip) m_Ui.InfoTip.SetActive(tip);
            }
        }

        void DrawThings(TeamStash bench, int dragged)
        {
            m_BenchItems.Begin();
            BenchIconPool.Begin();
            for (int i = 0; i < bench.Items.Count; i++)
            {
                if (i == dragged) continue;
                var e = bench.Items[i];
                InventoryGridView.AddShape(m_BenchItems, BenchIconPool, new Vector2Int(e.X, e.Y), e.Shape, e.Color, e.Rot, 1f);
            }
            m_BenchItems.End();
            BenchIconPool.EndOnTop();
        }

        static string ItemName(int shape) => ItemCatalog.ShortName(shape);

        internal void HideBench()
        {
            if (m_Ui.BenchPanel != null && m_Ui.BenchPanel.activeSelf) m_Ui.BenchPanel.SetActive(false);
        }

        /// <summary>
        /// A blueprint in a grid: over its sheet, the pictures of the things its recipe takes and, last, the thing it makes —
        /// a «?» until the team has made it this run — on a yellow sticker in the bottom right place, so it is not taken for one
        /// of the things; all of them as big as fits the sheet as it lies, turned or not (<see cref="BlueprintLayout"/>).
        /// </summary>
        internal static void DrawBlueprint(UiPool<Image> icons, Vector2Int origin, int recipe, Vector2Int turned, float alpha)
        {
            var gm = View;
            var book = InRun ? gm.Book : CraftBook.Current;
            var r = book.Get(recipe);
            if (r == null) return;
            const float gap = 3f, inset = 5f, sticker = 3f;
            float w = turned.x * InventoryUI.Cell - 2f * inset, h = turned.y * InventoryUI.Cell - 2f * inset;
            int n = r.Ingredients.Length + 1;
            var (columns, rows, size) = BlueprintLayout.Fit(n, w - 2f * sticker, h - 2f * sticker, gap + sticker, 26f);
            float x0 = (w - columns * size - (columns - 1) * gap) / 2f, y0 = (h - rows * size - (rows - 1) * gap) / 2f;
            for (int i = 0; i < n; i++)
            {
                bool result = i == n - 1;
                bool known = result && InRun && BenchRules.IsKnown(View.KnownRecipes, recipe);
                var sprite = !result ? InventoryUI.IconOf(r.Ingredients[i]) : known ? InventoryUI.IconOf(r.Result) : s_Question;
                var place = BlueprintLayout.Place(i, n, columns, rows);
                var at = new Vector2(origin.x * InventoryUI.Cell + inset + x0 + place.x * (size + gap), -(origin.y * InventoryUI.Cell + inset + y0 + place.y * (size + gap)));
                if (result) Picture(icons, s_Sticker, at - new Vector2(sticker, -sticker), size + 2f * sticker, ItemCatalog.RarityColor(r.Result).A(alpha), Image.Type.Sliced); // the colour of what it makes
                if (sprite != null) Picture(icons, sprite, at, size, new Color(1f, 1f, 1f, alpha), Image.Type.Simple);
            }
        }

        /// <summary>The sticker under the thing a blueprint makes (the cell highlight's sprite).</summary>
        static Sprite s_Sticker;

        static void Picture(UiPool<Image> icons, Sprite sprite, Vector2 topLeft, float size, Color color, Image.Type type)
        {
            var img = icons.Next();
            var rt = img.rectTransform;
            img.sprite = sprite;
            img.type = sprite != null ? type : Image.Type.Simple;
            img.preserveAspect = type == Image.Type.Simple;
            img.raycastTarget = false;
            img.color = color;
            rt.pivot = new Vector2(0f, 1f);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = topLeft;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Question = default;
            s_Sticker = default;
        }
    }
}
