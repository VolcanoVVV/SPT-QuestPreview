using UnityEngine;

namespace ObjectsPreview.UI
{
    internal static class ObjectiveButtonLayout
    {
        internal const float Gap = 4f;

        // Shared by standalone map pins, side pins and the gunsmith shortcut.
        internal const int IconSize = 24;
        internal const int HitSize = 28;

        // The dot straddles the root's left edge. Some skins draw the selected
        // background even farther left. Reserve both, including when inactive.
        internal static float LocationRightEdge(float nativeLeft) =>
            System.Math.Min(-IconSize * .5f, nativeLeft) - 6f;

        // Sibling buttons stay centered within the row, to the left of the item.
        internal static Vector2 SideButtonCenter(Vector2 hostPosition, Vector2 hostSize,
            Vector2 hostPivot, float buttonSize, int column)
        {
            return new Vector2(
                hostPosition.x - hostSize.x * hostPivot.x - Gap - buttonSize * 0.5f -
                    column * (buttonSize + Gap),
                hostPosition.y + (0.5f - hostPivot.y) * hostSize.y);
        }
    }
}
