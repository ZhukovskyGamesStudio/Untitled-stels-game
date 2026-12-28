using Stealth.Items;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A thing of the world as a hand works it: a door's lever, a button (<see cref="Interactable"/>), a drawer of a piece of
    /// furniture (<see cref="StoragePart"/>). It says where the hand goes and what moves under it; the act names it by its kind
    /// and index (<see cref="HandAct"/>), every peer finds its own (<see cref="HandThings.Find"/>).
    /// </summary>
    internal interface IHandThing
    {
        UseKind Kind { get; }
        int Index { get; }
        /// <summary>It is still there (its house has not been taken down).</summary>
        bool Stands { get; }
        Vector3 Point { get; }

        /// <summary>
        /// How a hand takes it, for a person at <paramref name="from"/> (<see cref="HandJob.None"/>: used without a hand on
        /// it); <paramref name="hurry"/>: they come at a run. <paramref name="side"/>: which of its faces or handles — kept
        /// while the hand is on it, given back to <see cref="HandOn"/>; −1: none is towards the person.
        /// </summary>
        HandJob HandFor(Vector3 from, bool hurry, out int side);
        /// <summary>Where the hand goes on it now (it may move under the hand: a door's leaf).</summary>
        HandPlace HandOn(HandJob job, int side);
        /// <summary>Where the other hand helps, if it is free (a big wheel); its job None: nowhere.</summary>
        HandPlace Beside { get; }
        /// <summary>A hand works it this frame, <paramref name="amount"/> 0…1 of the way: a lever goes down, a key's cap in. Let go, it comes back by itself.</summary>
        void HandWorks(int side, float amount);
        /// <summary>The step up to it (<paramref name="step"/> from <paramref name="from"/>, over the floor) as far as one may stand there: not in a door's way — out of it, if one stands in it and shuts the door.</summary>
        Vector3 StepClear(Vector3 from, Vector3 step);

        /// <summary>One walks up to it this far, metres, and it waits for the hands (the vault's wheel: from as far as it is used); 0: one quick step, as to a door.</summary>
        float WalksUp { get; }

        /// <summary>How far open it stands, 0…1 (a door): the hand leads it that far.</summary>
        float OpenShare { get; }
        /// <summary>How it stands by the house's word, as a number (a door: shut, or swung to either side): a use that waited for the hand is dropped if somebody else has changed it meanwhile.</summary>
        int StandsAs { get; }
        /// <summary>It may be low (a drawer by the floor, a hatch in it): the body goes down to it, not only leans.</summary>
        bool Stoops { get; }
        /// <summary>One of many beside each other (a keypad's keys): a hand is held ready before the one looked at.</summary>
        bool AmongKeys { get; }
        /// <summary>Taken by E at all just now.</summary>
        bool Usable(PlayerController player);
    }

    /// <summary>The things hands work, by what an act calls them.</summary>
    internal static class HandThings
    {
        /// <summary>The thing of this kind with this index in the house, or null; <paramref name="at"/>: the very one (a film of it, no house built).</summary>
        internal static IHandThing Find(UseKind kind, int index, Component at = null)
        {
            if (kind != UseKind.StoragePart) return at as Interactable ?? Interactable.Find(kind, index);
            var (prop, part) = OpenKeys.StoragePartOf(index);
            var storage = at as Storage ?? Storage.ByIndex(prop);
            return storage != null ? storage.PartAt(part) : null;
        }

        /// <summary>
        /// The step (over the floor) a person at <paramref name="body"/> takes up to a thing as the hand of the shoulder at
        /// <paramref name="shoulder"/> goes to it (<see cref="HandWorkRules.StepUpTo"/>); up to one for two hands
        /// (<see cref="IHandThing.Beside"/>), to before its middle — the left hand alone, to before its own end of it.
        /// </summary>
        internal static Vector3 StepUp(IHandThing thing, HandJob job, int side, bool left, Vector3 body, Vector3 shoulder, HandWorkSettings s)
        {
            var place = thing.HandOn(job, side).Point;
            var beside = thing.Beside;
            if (beside.Job == job) (place, shoulder) = left ? (beside.Point, shoulder) : ((place + beside.Point) / 2f, body);
            return thing.StepClear(body, HandWorkRules.StepUpTo(job, body, shoulder, place, s, thing.WalksUp));
        }

        /// <summary>There is such a thing, and it still stands.</summary>
        internal static bool Is(IHandThing thing) => thing is { Stands: true };
    }
}
