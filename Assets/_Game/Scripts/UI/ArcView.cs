using UnityEngine;

namespace Stealth.UI
{
    /// <summary>A thin arc round the crosshair pointing to a direction (0 = up, clockwise): <see cref="ArcShape"/> on a turning holder.</summary>
    public class ArcView : MonoBehaviour
    {
        [SerializeField] internal RectTransform Rotator;
        [SerializeField] internal ArcShape Shape;

        /// <summary>Towards <paramref name="angle"/>, <paramref name="radius"/> from the centre, <paramref name="span"/> degrees long.</summary>
        public void Set(float angle, float radius, float span, float thickness, Color color)
        {
            Rotator.localEulerAngles = new Vector3(0f, 0f, -angle);
            Shape.Shape(radius, span, thickness);
            if (Shape.color != color) Shape.color = color;
        }
    }
}
