using System;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// One single-thing slot of the inventory screen, built by the inventory builder: the hand, a quick slot (keys 1–3), the
    /// head, the belt or the feet. <see cref="X"/> is the backpack's code of the place (<see cref="Backpack.HandX"/>,
    /// <see cref="Backpack.QuickX0"/> + n, <see cref="Backpack.HeadX"/>, <see cref="Backpack.WornX"/>, <see cref="Backpack.FeetX"/>);
    /// <see cref="InventorySlotsView"/> draws the thing in it and finds it under the cursor.
    /// </summary>
    [Serializable]
    public sealed class ItemSlot
    {
        [Tooltip("The place in the backpack this slot shows (Backpack.HandX, QuickX0 + n, HeadX, WornX, FeetX).")]
        [SerializeField] internal byte X;
        [Tooltip("The slot itself: the cursor over it is over the slot.")]
        [SerializeField] internal RectTransform Root;
        [Tooltip("The slot's frame: tinted green or red while something is dragged over it.")]
        [SerializeField] internal Image Background;
        [Tooltip("Where its thing is drawn (top-left pivot, cells like the grid), scaled down to fit the slot.")]
        [SerializeField] internal RectTransform Items;
        [Tooltip("The slot's caption (a key, a word); may be empty.")]
        [SerializeField] internal Text Label;
        [Tooltip("The side of the square the thing is fitted into (canvas units).")]
        [SerializeField] internal float Fit = 64f;
        [Tooltip("Shown only while the inventory is open (the body's slots), not in the compact backpack.")]
        [SerializeField] internal bool OpenOnly;

        [NonSerialized] internal UiPool<InventoryBlockView> Blocks;
        [NonSerialized] internal UiPool<Image> Icons;
        [NonSerialized] internal Color Own;
    }
}
