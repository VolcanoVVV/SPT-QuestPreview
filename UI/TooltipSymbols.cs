using UnityEngine;
using UnityEngine.UI;

namespace ObjectsPreview.UI
{
    // A 20-unit stroke grid. No texture loading, font symbols or non-IL2CPP mesh callbacks.
    internal static class TooltipSymbols
    {
        internal static Image Image(Transform parent, string name)
        {
            var obj = RuntimeApi.Create(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            obj.transform.SetParent(parent, false);
            Image image = obj.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        internal static void Draw(Transform parent, TooltipGlyph glyph, Color color)
        {
            void Line(float x, float y, float u, float v)
            {
                Image stroke = Image(parent, "Stroke");
                stroke.color = color;
                var rect = stroke.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.anchoredPosition = new Vector2((u+x)*.5f-10, 10-(v+y)*.5f);
                rect.sizeDelta = new Vector2(Mathf.Sqrt((u-x)*(u-x)+(v-y)*(v-y))+.9f, 1.65f);
                rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(y-v, u-x) * Mathf.Rad2Deg);
            }
            void Path(params int[] points)
            {
                for (int i = 2; i < points.Length; i += 2)
                    Line(points[i-2], points[i-1], points[i], points[i+1]);
            }
            switch (glyph)
            {
                case TooltipGlyph.Warning:
                    Path(1,17,10,2,19,17,1,17); Line(10,8,10,11); Line(10,14,10,14); break;
                case TooltipGlyph.Clock:
                    Path(6,2,14,2,18,6,18,14,14,18,6,18,2,14,2,6,6,2);
                    Path(10,5,10,10,13,12); break;
                case TooltipGlyph.Range:
                    Path(5,6,1,10,5,14); Path(15,6,19,10,15,14); Line(2,10,18,10); break;
                case TooltipGlyph.Map:
                    Path(2,5,7,2,13,5,18,2,18,15,13,18,7,15,2,18,2,5);
                    Line(7,3,7,15); Line(13,5,13,17); break;
                case TooltipGlyph.Fir:
                    Path(2,10,8,16,18,4); break;
                case TooltipGlyph.Progress:
                    Line(4,12,4,17); Line(9,8,9,17); Line(14,3,14,17); break;
                case TooltipGlyph.Body:
                    Path(8,3,12,3,12,7,8,7,8,3); Line(4,9,16,9);
                    Path(6,18,10,13,14,18); Line(10,9,10,13); break;
                case TooltipGlyph.Health:
                    Line(10,3,10,17); Line(3,10,17,10); break;
                case TooltipGlyph.Buff:
                    Path(11,2,4,11,10,11,9,18,16,8,10,8,11,2); break;
                case TooltipGlyph.Exit:
                    Path(10,3,3,3,3,17,10,17); Line(8,10,18,10); Path(14,6,18,10,14,14); break;
                case TooltipGlyph.Action:
                    Path(4,3,17,10,4,17,4,3); break;
                case TooltipGlyph.Armor:
                    Path(2,5,10,2,18,5,16,13,10,18,4,13,2,5); break;
                case TooltipGlyph.Bullet:
                    Path(7,17,7,7,10,2,13,7,13,17,7,17); Line(7,14,13,14); break;
                case TooltipGlyph.Tool:
                    Path(11,3,7,7,8,11,2,17,4,19,11,13,15,13,18,9,13,10,10,7,11,3); break;
                case TooltipGlyph.Target:
                    Path(10,3,17,10,10,17,3,10,10,3); Line(10,9,10,11); break;
                case TooltipGlyph.Link:
                    Path(8,7,13,2,18,7,13,12); Path(12,13,7,18,2,13,7,8); Line(7,13,13,7); break;
                case TooltipGlyph.Box:
                    Path(2,6,10,2,18,6,18,14,10,18,2,14,2,6,10,10,18,6); Line(10,10,10,18); break;
                case TooltipGlyph.Notes:
                    Line(3,5,17,5); Line(3,10,17,10); Line(3,15,12,15); break;
            }
        }
    }
}
