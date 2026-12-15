using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // Draws a TutorialPixelArt picture scaled to the element, one crisp square cell per grid cell.
    public sealed class TutorialPixelArtElement : VisualElement
    {
        public TutorialPixelArtElement(IReadOnlyList<TutorialPixelRect> rects, int grid)
        {
            Rects = rects;
            Grid = grid;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;
        }

        public int Grid { get; }

        public IReadOnlyList<TutorialPixelRect> Rects { get; }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            var size = contentRect;
            var cell = Mathf.Min(size.width, size.height) / Grid;
            if (!(cell > 0f)) return;

            var painter = ctx.painter2D;
            foreach (var r in Rects)
            {
                painter.fillColor = r.Color;
                var x0 = r.X * cell;
                var y0 = r.Y * cell;
                var x1 = (r.X + r.Width) * cell;
                var y1 = (r.Y + r.Height) * cell;
                painter.BeginPath();
                painter.MoveTo(new Vector2(x0, y0));
                painter.LineTo(new Vector2(x1, y0));
                painter.LineTo(new Vector2(x1, y1));
                painter.LineTo(new Vector2(x0, y1));
                painter.ClosePath();
                painter.Fill();
            }
        }
    }
}
