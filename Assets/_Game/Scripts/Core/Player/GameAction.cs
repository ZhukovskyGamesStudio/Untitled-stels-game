using System;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>Everything the player can press. Mouse look, dragging items with the left button and Esc are fixed.</summary>
    public enum GameAction
    {
        Forward, Back, Left, Right, Sprint, Jump, CrouchHold, CrouchToggle,
        // E uses whatever is looked at (a drawer, a hatch, a lever…), R whatever is in the hand (a flashlight, the stunner…)
        Interact, Hands, Rotate, Mirror, StashAll,
        // one callout on two keys: Q, and the middle mouse button (a mark on a robot or a thing, else a ping on the spot)
        Ping, PingAlt,
        Unstuck, Cheats, Horn,
        UseHand,
        // the team's storage robot: come to me; go to the exit through the ducts
        BotCall, BotExit,
        // knocked out: call the team (seen through walls)
        CallHelp,
        // voice chat: hold to talk (when the microphone is set to push-to-talk)
        PushToTalk,
        // testing: fly through walls (the cheat panel's ghost mode)
        Ghost,
        // the quick slots above the backpack: put that slot's thing in the hand (again: back into the slot)
        Quick1, Quick2, Quick3,
        // held at a piece of furniture: one blow and all of it flies open (E opens it drawer by drawer, quietly)
        HitOpen,
    }
}
