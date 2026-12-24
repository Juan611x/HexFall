using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // A picture revealed clockwise from the top as Value goes from 0 to 1. The picture is the custom style
    // --hf-rune-texture; UI Toolkit has no radial fill, so the lit part is drawn as a fan of triangles.
    [UxmlElement]
    public partial class RuneProgressElement : VisualElement
    {
        private static readonly CustomStyleProperty<Texture2D> TextureProperty = new CustomStyleProperty<Texture2D>("--hf-rune-texture");
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        private static readonly (float Fraction, Vector2 Point)[] Corners =
        {
            (0.125f, new Vector2(1f, 0f)),
            (0.375f, new Vector2(1f, 1f)),
            (0.625f, new Vector2(0f, 1f)),
            (0.875f, new Vector2(0f, 0f)),
        };

        private readonly List<Vector2> _outline = new List<Vector2>();
        private Texture2D _texture;
        private float _value;

        public RuneProgressElement()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;
            RegisterCallback<CustomStyleResolvedEvent>(OnStyleResolved);
        }

        public float Value
        {
            get => _value;
            set
            {
                var clamped = Mathf.Clamp01(value);
                if (clamped == _value) return;
                _value = clamped;
                MarkDirtyRepaint();
            }
        }

        // The edge of the lit part, in a unit square with y down: from the top centre clockwise to `fraction` of a turn.
        public static void Outline(float fraction, List<Vector2> points)
        {
            points.Clear();
            if (fraction <= 0f) return;
            fraction = Mathf.Min(fraction, 1f);
            points.Add(new Vector2(0.5f, 0f));
            foreach (var corner in Corners)
            {
                if (corner.Fraction < fraction) points.Add(corner.Point);
            }

            var angle = fraction * 2f * Mathf.PI;
            var direction = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
            points.Add(Center + direction * (0.5f / Mathf.Max(Math.Abs(direction.x), Math.Abs(direction.y))));
        }

        private void OnStyleResolved(CustomStyleResolvedEvent evt)
        {
            evt.customStyle.TryGetValue(TextureProperty, out var texture);
            if (texture == _texture) return;
            _texture = texture;
            MarkDirtyRepaint();
        }

        private void OnGenerateVisualContent(MeshGenerationContext context)
        {
            var rect = contentRect;
            if (_texture == null || rect.width <= 0f || rect.height <= 0f) return;
            Outline(_value, _outline);
            if (_outline.Count < 2) return;

            var mesh = context.Allocate(_outline.Count + 1, (_outline.Count - 1) * 3, _texture);
            mesh.SetNextVertex(VertexAt(Center, rect));
            foreach (var point in _outline) mesh.SetNextVertex(VertexAt(point, rect));
            for (var i = 1; i < _outline.Count; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)i);
                mesh.SetNextIndex((ushort)(i + 1));
            }
        }

        private static Vertex VertexAt(Vector2 point, Rect rect) => new Vertex
        {
            position = new Vector3(rect.x + point.x * rect.width, rect.y + point.y * rect.height, Vertex.nearZ),
            tint = Color.white,
            uv = new Vector2(point.x, 1f - point.y),
        };
    }
}
