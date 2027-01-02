using System.Collections.Generic;
using Stealth.Player;
using UnityEngine;

namespace Stealth.UI
{
    /// <summary>One line of the hint stack (bottom right): one or two keys drawn as key caps and a short word.</summary>
    public readonly struct Hint
    {
        public readonly KeyBinding Key, Key2;
        public readonly string Text;
        /// <summary>Can't be done now (no key for the door): the line is dimmer.</summary>
        public readonly bool Dim;

        public Hint(KeyBinding key, string text, bool dim = false) : this(key, default, text, dim) { }

        public Hint(KeyBinding key, KeyBinding key2, string text, bool dim = false)
        {
            Key = key;
            Key2 = key2;
            Text = text;
            Dim = dim;
        }

        public override string ToString() => (Key.IsNone ? "" : $"[{Key}]") + (Key2.IsNone ? "" : $"[{Key2}]") + " " + Text;
    }

    /// <summary>
    /// The hint stack in the bottom right corner (pure, unit tested): only the keys that are specific to this game and to
    /// this moment, one short word each — never the obvious ones (WASD to drive, the mouse to look). The last line is the
    /// most important (it sits at the bottom, next to the corner).
    /// </summary>
    public static class HintRules
    {
        static KeyBinding K(GameAction a) => Controls.Get(a);
        static readonly KeyBinding Lmb = KeyBinding.MouseButton(0), Rmb = KeyBinding.MouseButton(1), Wheel = new(KeyBinding.WheelCode);

        public static List<Hint> Collect(in PromptContext c, List<Hint> into)
        {
            into.Clear();
            if (c.MenuOpen) return into;
            if (c.CranksRadio) into.Add(new Hint(K(GameAction.Jump), Loc.T("hint.crank_radio"))); // (wherever one talks from: down, in the car, at a terminal)
            if (c.Downed)
            {
                if (c.Watching) into.Add(new Hint(Lmb, Rmb, Loc.T("hint.watch_next")));
                if (c.Watching) into.Add(new Hint(K(GameAction.CallHelp), Loc.T("hint.call_help")));
                return into;
            }
            if (c.Netted) into.Add(new Hint(K(GameAction.Interact), Loc.T("hint.struggle")));
            if (c.Cracking) return into; // the safe's own screen
            if (c.AtTerminal)
            {
                // the cameras: only the monitors, like a safe's dial — nothing on the screen (E or Esc stands up)
                if (c.SittingKind == Level.TerminalKind.Map)
                {
                    // the big map: the wheel (or A/D, the mouse buttons) flips the floors
                    into.Add(new Hint(K(GameAction.Interact), Loc.T("hint.leave")));
                    into.Add(new Hint(Wheel, Loc.T("hint.map.floor")));
                    return into;
                }
                if (c.SittingKind == Level.TerminalKind.Overload)
                {
                    // the charging room's power dial: the wheel (or A/D) turns it, 10 % a step
                    into.Add(new Hint(K(GameAction.Interact), Loc.T("hint.leave")));
                    into.Add(new Hint(Wheel, Loc.T("hint.power")));
                    return into;
                }
                if (c.SittingKind != Level.TerminalKind.Hacking) return into;
                into.Add(new Hint(K(GameAction.Interact), Loc.T("hint.leave"))); // (a tap; Esc too)
                into.Add(new Hint(Lmb, Rmb, Loc.T("hint.terminal.next_target")));
                if (c.SittingCanHack) into.Add(new Hint(K(GameAction.Interact), Loc.T("hint.hack_hold")));
                return into;
            }
            if (c.Driving || c.Passenger)
            {
                if (c.Driving) into.Add(new Hint(K(GameAction.Horn), Loc.T("hint.horn")));
                // what E does with what one looks at (one's door: out of the car), else getting up where one does: the pickup's
                // front seats are left through their doors only, and a hint shown all the time said E got out anywhere (play of P46, 2026-12-05)
                if (c.HasUse && !string.IsNullOrEmpty(c.UseText)) into.Add(new Hint(K(GameAction.Interact), c.UseText, !c.UseAvailable));
                else if (c.GetsUp) into.Add(new Hint(K(GameAction.Interact), Loc.T("hint.car.up")));
                return into;
            }
            if (c.BigMap) into.Add(new Hint(Wheel, Loc.T("hint.map.floor")));
            if (c.CursorMode)
            {
                into.Add(new Hint(K(GameAction.Rotate), Loc.T("hint.rotate")));
                into.Add(new Hint(K(GameAction.Mirror), Loc.T("hint.mirror")));
            }
            if (c.HandUse != null && !c.CursorMode) into.Add(new Hint(K(GameAction.UseHand), c.HandUse));
            if (c.InHatch)
            {
                into.Add(new Hint(K(GameAction.Hands), Loc.T("hint.stash")));
                if (c.CarriedItems > 0) into.Add(new Hint(K(GameAction.StashAll), Loc.T("hint.stash_all")));
                into.Add(new Hint(K(GameAction.Interact), Loc.T("hint.hatch.out")));
                return into;
            }
            // at Linus with things on us: G puts everything in his backpack — with the cursor out too (the board has no button for it)
            if (c.NearTrade && c.CarriedItems > 0)
            {
                if (!c.CursorMode) into.Add(new Hint(K(GameAction.Hands), Loc.T("hint.stash")));
                into.Add(new Hint(K(GameAction.StashAll), Loc.T("hint.stash_all")));
            }
            else if (c.AtCar && c.CarriedItems > 0) into.Add(new Hint(K(GameAction.StashAll), Loc.T("hint.stash_all"))); // onto the bed
            if (c.Knockable && !c.CursorMode) into.Add(new Hint(K(GameAction.HitOpen), Loc.T("hint.hit_open")));
            var target = Target(c);
            if (c.WayUp != Player.PullUpOffer.None && !c.CursorMode && (c.WayUp == Player.PullUpOffer.Grab || target.Text == null))
            {
                // under an open grate: the jump, then E as the hands come to its edge (its row lights up while it would take hold)
                if (c.WayUp == Player.PullUpOffer.Jump) into.Add(new Hint(K(GameAction.Jump), Loc.T("hint.jump")));
                into.Add(new Hint(K(GameAction.Interact), Loc.T("use.vent_up"), c.WayUp == Player.PullUpOffer.Jump));
            }
            else if (target.Text != null) into.Add(target);
            return into;
        }

        /// <summary>The key line of what the reticle points at (the same priority as <see cref="ReticleRules"/>).</summary>
        static Hint Target(in PromptContext c)
        {
            var e = K(GameAction.Interact);
            if (c.CursorMode) return default;
            if (c.CanRevive) return new Hint(e, Loc.T("hint.revive"));
            if (c.CanHack && c.NeedsKeyboard && !c.Unscrew) return new Hint(e, Loc.T("hint.need_keyboard"), true);
            if (c.CanHack && c.TakeCargo) return new Hint(e, Loc.T("hint.take"));
            if (c.CanHack) return new Hint(e, Loc.T(c.Unscrew ? "hint.take_apart" : c.SearchOnly ? "hint.search" : "hint.hack"));
            if (c.LockedDoor) return new Hint(e, Loc.T(c.LockedByUnit ? "hint.hack" : "hint.pick_lock"));
            if (c.SafeNear) return new Hint(e, Loc.T("hint.safe"));
            if (c.Storage != null) return new Hint(e, c.Storage);
            if (c.HasUse && !string.IsNullOrEmpty(c.UseText)) return new Hint(e, c.UseText, !c.UseAvailable);
            if (c.NearTerminal) return new Hint(e, Loc.T("hint.terminal"), !c.TerminalUsable);
            if (c.HoverItem) return new Hint(Lmb, Loc.T("hint.take"));
            return default;
        }
    }
}
