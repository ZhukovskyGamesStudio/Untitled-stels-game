using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Items;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The garage's car upgrade bench, open (E at it: <see cref="PlayerController.AtUpgrades"/>): a card per upgrade
    /// (<see cref="CarUpgradeCardView"/>) — the three levelled ones on top, the unique ones under them — showing at once what
    /// each gives, how far it is and what its next level takes this run (<see cref="GameManager.UpgradeBook"/>); its button
    /// asks the server (<see cref="InventoryUpgrades.RequestCarUpgrade"/>). Everything is pre-built in the prefab: this fills it.
    /// </summary>
    public class CarUpgradeScreen : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static GameUpgradeBench UpgradeBench => Run.UpgradeBench;
        static CarUpgrades Upgrades => Run.Upgrades;
        static IRunView View => Run.View;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        [SerializeField] internal GameObject Root;
        [Tooltip("The cards in CarUpgrade order.")]
        [SerializeField] internal CarUpgradeCardView[] Cards;
        [SerializeField] internal Button Close;
        [Tooltip("The things' pictures (Data/ItemVisuals Icons).")]
        public ItemVisuals Visuals;
        [Tooltip("The tick and the cross over a recipe's thing (have it / not).")]
        [SerializeField] internal Sprite Tick, Cross;

        bool m_Wired;
        readonly List<bool> m_Have = new();
        readonly CardTexts[] m_Texts = new CardTexts[CarUpgrades.Count];

        /// <summary>A card's keys (made once) and its corner value with what it was made from: rebuilt only when one changes.</summary>
        sealed class CardTexts
        {
            public string Key, WhatKey, StatusKey, Status;
            public int Level = -1, Cassette, LocVersion = -1;
        }

        void Wire()
        {
            if (m_Wired) return;
            m_Wired = true;
            for (int i = 0; i < Cards.Length; i++)
            {
                var u = (CarUpgrade)i;
                if (Cards[i] != null && Cards[i].Raise != null) Cards[i].Raise.onClick.AddListener(() => Raise(u));
            }
            if (Close != null) Close.onClick.AddListener(() => LocalPlayer?.UpgradeBench.CloseUpgrades());
        }

        static void Raise(CarUpgrade u)
        {
            var me = LocalPlayer;
            var inv = me != null ? me.Inventory : null;
            if (inv == null) return;
            inv.Upgrades.RequestCarUpgrade(u);
            Audio.Sfx.Ui(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.Pickup : null, 0.6f, Audio.Sfx.Group.Items);
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CarUpgradeScreen.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            var gm = View;
            var me = LocalPlayer;
            bool on = InRun && me != null && me.AtUpgrades && !GameMenu.IsOpen;
            Ui.Show(Root, on);
            if (!on) return;
            Wire();
            var inv = me.Inventory;
            for (int i = 0; i < Cards.Length && i < CarUpgrades.Count; i++)
                if (Cards[i] != null) Fill(Cards[i], (CarUpgrade)i, gm, inv);
        }

        void Fill(CarUpgradeCardView v, CarUpgrade u, IRunView gm, PlayerInventory inv)
        {
            int level = Upgrades.Level(u), max = CarUpgrades.MaxLevel(u);
            bool planned = CarUpgrades.IsPlanned(u), top = !planned && level >= max;
            var texts = m_Texts[(int)u] ??= new CardTexts { Key = GameManager.UpgradeKey(u) };
            string key = texts.Key;
            Ui.Set(v.Name, Loc.T(key), UiPalette.Etch);
            // the level boxes: as many as the upgrade has, ticked up to its level
            for (int b = 0; v.Boxes != null && b < v.Boxes.Length; b++)
            {
                Ui.Show(v.Boxes[b], b < max);
                if (v.Ticks != null && b < v.Ticks.Length) Ui.Show(v.Ticks[b], b < level);
            }
            var s = Tuning.Run.Upgrades;
            Ui.Set(v.What, Loc.T(texts.WhatKey ??= key + ".what"), UiPalette.EtchSoft);
            int cassette = gm != null ? gm.Cassette : -1;
            if (texts.Level != level || texts.Cassette != cassette || texts.LocVersion != Loc.Version)
            {
                texts.Level = level; texts.Cassette = cassette; texts.LocVersion = Loc.Version;
                texts.Status = Status(u, level, s);
            }
            string status = texts.Status;
            Ui.Show(v.StatusLabel, status.Length > 0);
            Ui.Show(v.Status, status.Length > 0);
            if (status.Length > 0)
            {
                Ui.Set(v.StatusLabel, Loc.T(texts.StatusKey ??= key + ".status"), UiPalette.EtchSoft);
                Ui.Set(v.Status, status, UiPalette.Etch);
            }
            Ui.Show(v.Planned, planned);
            Ui.Show(v.Done, top);
            var recipe = planned || top ? null : UpgradeBench.UpgradeBook.Recipe(u, level + 1);
            Ui.Show(v.Recipe, recipe != null);
            bool have = false;
            if (recipe != null)
            {
                if (inv != null) inv.Backpack.RecipeHave(recipe, m_Have); else m_Have.Clear();
                have = m_Have.Count == recipe.Length && !m_Have.Contains(false);
                for (int k = 0; k < v.Things.Length; k++)
                {
                    bool shown = k < recipe.Length;
                    Ui.Show(v.Things[k], shown);
                    if (k < v.Marks.Length) Ui.Show(v.Marks[k], shown);
                    if (!shown) continue;
                    var sprite = Visuals != null && Visuals.Icons != null && recipe[k] < Visuals.Icons.Length ? Visuals.Icons[recipe[k]] : null;
                    if (v.Things[k].sprite != sprite) v.Things[k].sprite = sprite;
                    bool got = k < m_Have.Count && m_Have[k];
                    if (k < v.Marks.Length && v.Marks[k] != null)
                    {
                        var mark = got ? Tick : Cross;
                        if (v.Marks[k].sprite != mark) v.Marks[k].sprite = mark;
                        v.Marks[k].color = got ? UiPalette.Ready : UiPalette.AlertText;
                    }
                }
            }
            Ui.Show(v.Raise, recipe != null);
            if (v.Raise != null) v.Raise.interactable = have;
            if (v.RaiseLabel != null) v.RaiseLabel.text = Loc.T(have ? "upgrade.raise" : "upgrade.missing");
        }

        /// <summary>What the upgrade gives now, as a value for the card's corner (empty: nothing to show — the teleport, a radio not built).</summary>
        static string Status(CarUpgrade u, int level, CarUpgradeSettings s) => u switch
        {
            CarUpgrade.Engine => Mathf.RoundToInt((1f - CarUpgrades.FuelFactor(level, s)) * 100f) + "%",
            CarUpgrade.Trunk => CarCrates.CountAt(level).ToString(),
            CarUpgrade.Kennel => CarUpgrades.StashSize(level, s).x + " × " + CarUpgrades.StashSize(level, s).y,
            CarUpgrade.Radio => level == 0 ? "" : InRun && View.Cassette >= 0
                ? Loc.T(Items.ItemCatalog.CassetteKey(View.Cassette)) : "—",
            _ => "",
        };
    }
}
