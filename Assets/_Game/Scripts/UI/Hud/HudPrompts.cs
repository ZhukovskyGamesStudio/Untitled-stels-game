using System.Collections.Generic;
using System.Linq;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The reticle and the hint stack: what E would do at the crosshair (<see cref="ReticleRules"/>) and the keys of the moment
    /// in the bottom right corner (<see cref="HintRules"/>), from one <see cref="PromptContext"/> of the frame.
    /// </summary>
    public sealed class HudPrompts
    {
        // what it takes from the run (null with no game)
        static GameSewer Sewer => Run.Sewer;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static InventoryUI TheInventoryUI => InventoryUI.Instance;

        readonly GameHUD m_Hud;

        readonly List<Hint> m_Hints = new();
        UiPool<HintView> m_HintRows;

        /// <summary>The hint lines of this frame, joined (logs of the autopilot).</summary>
        public Prompt CurrentPrompt => m_Hints.Count > 0 ? new Prompt(1, "", string.Join(" · ", m_Hints)) : default;
        public Reticle CurrentReticle { get; private set; }
        public IReadOnlyList<Hint> Hints => m_Hints;

        internal HudPrompts(GameHUD hud)
        {
            m_Hud = hud;
            m_HintRows = new UiPool<HintView>(m_Hud.HintPrefab, m_Hud.HintStack);
        }

        /// <summary>The frame's context → the reticle and the hints (none during the drive scene).</summary>
        public void Collect(IRunView gm, PlayerController me, bool driveScene)
        {
            var context = BuildContext(gm, me);
            CurrentReticle = driveScene ? Reticle.Hidden : ReticleRules.Choose(context);
            HintRules.Collect(context, m_Hints);
            if (driveScene) m_Hints.Clear();
        }

        /// <summary>The reticle: a dot, or the glyph of what E would do (dimmed when it can't now), a ring while holding.</summary>
        public void ShowReticle()
        {
            var r = CurrentReticle;
            Ui.Show(m_Hud.ReticleGlyph, r.Visible);
            Ui.Show(m_Hud.ReticleRing, r.Visible && r.Progress > 0f);
            if (!r.Visible) return;
            bool dot = r.Icon == ReticleIcon.Dot;
            int i = (int)r.Icon;
            var sprite = i < m_Hud.ReticleSprites.Length ? m_Hud.ReticleSprites[i] : null;
            if (m_Hud.ReticleGlyph.sprite != sprite) m_Hud.ReticleGlyph.sprite = sprite;
            float size = dot ? 5f : 30f;
            if (!Mathf.Approximately(m_Hud.ReticleGlyph.rectTransform.sizeDelta.x, size)) m_Hud.ReticleGlyph.rectTransform.sizeDelta = new Vector2(size, size);
            var color = dot ? UiPalette.OnWorld.A(0.85f) : r.Available ? UiPalette.OnWorld : UiPalette.OnWorld.A(0.4f);
            if (m_Hud.ReticleGlyph.color != color) m_Hud.ReticleGlyph.color = color;
            if (r.Progress > 0f) m_Hud.ReticleRing.fillAmount = Mathf.Clamp01(r.Progress);
        }

        public void ShowHints()
        {
            m_HintRows.Begin();
            foreach (var h in m_Hints) m_HintRows.Next().Set(h, GameHUD.HintAlpha);
            m_HintRows.End();
        }

        /// <summary>The hint of the hand key (R: whatever the hand holds is used by it): switch the flashlight, put the battery in a flashlight, set off the stunner…</summary>
        static string HandUse(PlayerController me, PlayerInventory inventory)
        {
            int hand = inventory.Backpack.HandIndex();
            if (hand < 0 || me.Driving) return null; // (the driver's hands are on the wheel)
            var e = inventory.Items[hand];
            if (e.Shape == ItemCatalog.ShelterMap) return Loc.T("hint.tablet");
            if (e.Shape == ItemCatalog.Flashlight) return e.Color > 0 || me.FlashlightOn ? Loc.T(me.FlashlightOn ? "hint.flashlight.off" : "hint.flashlight.on") : null;
            if (e.Shape == ItemCatalog.Battery)
                for (int i = 0; i < inventory.Items.Count; i++) if (inventory.Backpack.CanRecharge(i)) return Loc.T("hint.battery.use");
            if (e.Shape == ItemCatalog.Medkit) return me.Traumas != Trauma.None ? Loc.T("hint.medkit") : null;
            if (e.Shape == ItemCatalog.Bandage) return me.Traumas != Trauma.None ? Loc.T("hint.bandage") : null;
            if (e.Shape == ItemCatalog.Coffee) return Loc.T("hint.coffee");
            if (e.Shape == ItemCatalog.Espresso) return Loc.T("hint.espresso");
            if (e.Shape is ItemCatalog.Tablet or ItemCatalog.ProTablet) return Loc.T("hint.tablet");
            if (e.Shape == ItemCatalog.Hammer) return me.TiredArms ? null : Loc.T("hint.hammer");
            if (e.Shape == ItemCatalog.RoboSensor) return Loc.T("hint.robosensor");
            if (e.Shape == ItemCatalog.Stun) return Loc.T("hint.stun");
            return null;
        }

        PromptContext BuildContext(IRunView gm, PlayerController me)
        {
            var hover = TheInventoryUI != null ? TheInventoryUI.Hover : null;
            var inventory = me.Inventory;
            var terminal = me.UsingTerminal;
            var view = me.TerminalView;
            return new PromptContext
            {
                Downed = me.Downed,
                Netted = me.Netted && !me.Downed,
                StruggleProgress = me.StruggleShare,
                Watching = me.Watching != null,
                MenuOpen = GameMenu.IsOpen,
                CursorMode = me.CursorMode,
                CanRevive = me.ReviveTarget != null,
                ReviveProgress = me.ReviveShare,
                CanHack = me.HackTarget != null,
                SearchOnly = me.HackTarget is RobotController && !me.CanHackByHand && me.HackTarget.Cargo >= 0,
                TakeCargo = me.TakesCargo,
                Unscrew = me.Unscrewing,
                NeedsKeyboard = me.HackNeedsKeyboard,
                HackProgress = me.HackShare,
                Playing = gm.Phase == RunPhase.Playing,
                NearExit = Hatch.IndexNear(me.transform.position) == 1,
                NearTrade = gm.CanTradeAt(me.transform.position),
                AtCar = gm.Phase is RunPhase.Sewer or RunPhase.Playing && Sewer.AtCar(me.transform.position),
                InHatch = me.InHatch,
                LockedDoor = me.DoorTarget != null,
                LockedByUnit = me.DoorTarget != null && me.DoorTarget.Lock == LockKind.Electronic,
                DoorProgress = me.DoorShare,
                SafeNear = me.SafeTarget != null && me.Cracking == null,
                Storage = me.StorageTarget != null
                    ? Loc.T(me.StorageTarget.IsDrawer(me.StoragePart)
                        ? me.StorageTarget.IsOpen(me.StoragePart) ? "hint.drawer.close" : "hint.drawer.open"
                        : me.StorageTarget.IsOpen(me.StoragePart) ? "hint.locker.close" : "hint.locker.open")
                    : null,
                Knockable = me.FurnitureHit.Target != null,
                HitProgress = me.FurnitureHit.Progress,
                Cracking = me.Cracking != null || me.AtConsole != null,
                NearTerminal = me.TerminalTarget != null && terminal == null,
                TerminalUsable = me.TerminalTarget != null && !me.TerminalTarget.Spent,
                AtTerminal = terminal != null,
                SittingKind = terminal != null ? terminal.Kind : default,
                SittingCanHack = terminal != null && terminal.Charges > 0 && view != null && !view.IsHacked,
                CarriedItems = inventory.Backpack.LooseCount,
                HasUse = me.UsePrompt != null,
                UseKind = me.UseTarget != null ? me.UseTarget.Kind : default,
                UseText = me.UsePrompt,
                UseAvailable = me.UseAvailable,
                UseProgress = me.UseProgress,
                Driving = me.SeatIndex == 0,
                Passenger = me.SeatIndex > 0,
                GetsUp = me.UseActions.GetsUpHere,
                HandUse = HandUse(me, inventory),
                CranksRadio = Audio.VoiceCapture.CranksRadio,
                HoverItem = hover != null,
                BigMap = m_Hud.Maps.MapOpen(gm, me),
                WayUp = me.PullingUp.Offer,
            };
        }
    }
}
