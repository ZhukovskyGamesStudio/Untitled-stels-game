using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Stealth.UI
{
    /// <summary>A UI element that reports drags over it (the character editor's picture: dragging turns the person).</summary>
    public class UiDrag : MonoBehaviour, IDragHandler
    {
        /// <summary>The drag's movement this frame, in screen pixels.</summary>
        public event Action<Vector2> Dragged;

        public void OnDrag(PointerEventData eventData) => Dragged?.Invoke(eventData.delta);
    }
}
