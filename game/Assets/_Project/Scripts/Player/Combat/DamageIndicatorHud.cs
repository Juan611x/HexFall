using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HexFall.Player
{
    // The directional damage indicator on the player HUD: when the local player takes damage, a glowing rune arc
    // appears around the crosshair pointing toward where the hit came from and fades out. It lives on its own
    // overlay canvas (scaled with the screen like the rest of the HUD), shows a small pool of marks, and turns
    // them with the camera every frame. The line is drawn by the DamageArc shader in canvas units; the tip and the
    // runes are small sprites placed along the arc, so the radius is a free setting that never stretches the line.
    public class DamageIndicatorHud : MonoBehaviour
    {
        // Share of a rune cell its glyph fills (the atlas draws a 40 px glyph in a 96 px cell).
        private const float GlyphShare = 40f / 96f;
        private const float TipSpriteSize = 96f;

        [Header("Shape")]
        [Tooltip("Distance of the arc from the crosshair, in canvas units (1280x720 reference; 180 is about halfway to the screen edge).")]
        [SerializeField] private float radius = 180f;
        [Tooltip("Thickness of the arc line, in canvas units. Independent of the radius.")]
        [SerializeField] private float thickness = 4f;
        [Tooltip("How far the thorn at the tip rises above the line, in canvas units. Fixed, so it does not grow with the radius.")]
        [SerializeField] private float thornHeight = 30f;
        [Tooltip("Half of the thorn's width along the arc, in canvas units.")]
        [SerializeField] private float thornHalfWidth = 28f;
        [Tooltip("Half of the arc's width, in degrees around the tip.")]
        [SerializeField] private float halfSpan = 48f;
        [Tooltip("The arc is at full strength this many degrees around the tip, then fades toward its ends.")]
        [SerializeField] private float fullStrengthSpan = 14f;
        [Tooltip("Width of the soft glow around the line, in canvas units.")]
        [SerializeField] private float glowWidth = 8f;

        [Header("Marks")]
        [Tooltip("Seconds a mark takes to fade out.")]
        [SerializeField] private float lifetimeSeconds = 1.5f;
        [Min(1), SerializeField] private int maxMarks = 3;
        [Tooltip("Hits from within this distance (metres) of a live mark refresh it instead of adding another.")]
        [SerializeField] private float mergeDistance = 3f;
        [Tooltip("Strength of the smallest hit that gets through the shield; the whole health or more is 1.")]
        [Range(0f, 1f), SerializeField] private float minStrength = 0.35f;

        [Header("Runes and tip")]
        [Tooltip("Rune slots along the arc (the ones next to the tip are left empty).")]
        [SerializeField] private int runeCount = 26;
        [Tooltip("Share of the half span around the tip with no runes.")]
        [Range(0f, 1f), SerializeField] private float tipGap = 0.20f;
        [Tooltip("Glyph height in canvas units for the smallest rune (at the ends of the arc).")]
        [SerializeField] private float runeMinSize = 7f;
        [Tooltip("Glyph height in canvas units for the biggest rune (next to the tip).")]
        [SerializeField] private float runeMaxSize = 22f;
        [Tooltip("Space between the line and the runes, in canvas units.")]
        [SerializeField] private float runeGap = 4f;
        [Tooltip("Scale of the tip sprite.")]
        [SerializeField] private float tipScale = 0.875f;

        [Header("Look")]
        [SerializeField] private Color coreColor = new Color(1f, 0.894f, 0.902f, 1f);
        [SerializeField] private Color glowColor = new Color(0.882f, 0.114f, 0.282f, 1f);
        [Tooltip("Material with the HexFall/UI/DamageArc shader; each indicator works on its own copy.")]
        [SerializeField] private Material arcMaterial;
        [SerializeField] private Sprite tipSprite;
        [Tooltip("The rune glyphs (T_DamageRunes slices); runes take them in turn, mirrored around the tip.")]
        [SerializeField] private Sprite[] runeSprites;

        public sealed class Slot
        {
            public RectTransform Root;
            public RawImage Arc;
            public Image Tip;
            public readonly List<Image> Runes = new List<Image>();
            public readonly List<float> RuneOffsets = new List<float>();
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private DamageIndicatorTracker _tracker;
        private Material _material;
        private Vector3 _viewerPosition;
        private Vector3 _viewerForward = Vector3.forward;

        public IReadOnlyList<Slot> Slots => _slots;
        public int ActiveMarks => _tracker?.Count ?? 0;

        private void OnEnable()
        {
            _tracker = new DamageIndicatorTracker(lifetimeSeconds, maxMarks, mergeDistance);
            Build();
            LocalDamageFeed.Received += OnDamage;
        }

        private void OnDisable()
        {
            LocalDamageFeed.Received -= OnDamage;
            foreach (var slot in _slots) Dispose(slot.Root.gameObject);
            _slots.Clear();
            if (_material != null) Dispose(_material);
            _material = null;
            _tracker = null;
        }

        private void OnValidate()
        {
            if (_slots.Count > 0) Layout();
        }

        private void Update()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                _viewerPosition = cam.transform.position;
                _viewerForward = cam.transform.forward;
            }
            Tick(Time.deltaTime, _viewerPosition, _viewerForward);
        }

        private void OnDamage(LocalDamage damage) =>
            _tracker?.Add(damage.Origin, DamageIndicatorTracker.StrengthOf(damage.Taken, damage.MaxHealth, minStrength));

        // Ages the marks and aims each one at its attacker as seen from the viewer; unused marks are hidden.
        public void Tick(float deltaTime, Vector3 viewerPosition, Vector3 viewerForward)
        {
            if (_tracker == null) return;
            _tracker.Step(deltaTime);
            var marks = _tracker.Marks;
            for (var i = 0; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                var visible = i < marks.Count;
                if (slot.Root.gameObject.activeSelf != visible) slot.Root.gameObject.SetActive(visible);
                if (!visible) continue;

                var mark = marks[i];
                var angle = DamageDirection.ScreenAngle(mark.Origin, viewerPosition, viewerForward);
                slot.Root.localRotation = Quaternion.Euler(0f, 0f, -angle);
                slot.Arc.color = new Color(1f, 1f, 1f, mark.Alpha);
                slot.Tip.color = new Color(1f, 1f, 1f, mark.Alpha);
                for (var r = 0; r < slot.Runes.Count; r++)
                    slot.Runes[r].color = new Color(1f, 1f, 1f, mark.Alpha * RuneArcLayout.EdgeFade(slot.RuneOffsets[r], halfSpan, fullStrengthSpan));
            }
        }

        // Places the arc, tip and runes from the shape settings (also after a setting changes).
        public void Layout()
        {
            if (_material != null)
            {
                _material.SetFloat("_Size", ArcSide());
                _material.SetFloat("_Radius", radius);
                _material.SetFloat("_Thickness", thickness);
                _material.SetFloat("_HalfSpan", halfSpan);
                _material.SetFloat("_FadeStart", fullStrengthSpan);
                _material.SetFloat("_GlowWidth", glowWidth);
                _material.SetFloat("_ThornHeight", thornHeight);
                _material.SetFloat("_ThornHalfWidth", thornHalfWidth);
                _material.SetColor("_CoreColor", coreColor);
                _material.SetColor("_GlowColor", glowColor);
            }

            var runes = RuneArcLayout.Build(halfSpan, tipGap, runeCount);
            foreach (var slot in _slots)
            {
                var arc = slot.Arc.rectTransform;
                arc.sizeDelta = new Vector2(ArcSide(), ArcSide());

                var tip = slot.Tip.rectTransform;
                tip.pivot = new Vector2(0.5f, 0.25f);
                tip.sizeDelta = new Vector2(TipSpriteSize, TipSpriteSize) * tipScale;
                tip.anchoredPosition = new Vector2(0f, radius);

                while (slot.Runes.Count < runes.Count) slot.Runes.Add(NewImage(slot.Root, "Rune" + slot.Runes.Count, null));
                while (slot.Runes.Count > runes.Count)
                {
                    Dispose(slot.Runes[slot.Runes.Count - 1].gameObject);
                    slot.Runes.RemoveAt(slot.Runes.Count - 1);
                }
                slot.RuneOffsets.Clear();
                for (var i = 0; i < runes.Count; i++)
                {
                    var rune = runes[i];
                    slot.RuneOffsets.Add(rune.AngleOffset);
                    var glyph = Mathf.Lerp(runeMinSize, runeMaxSize, rune.Size);
                    var distance = radius + thickness * 0.5f + runeGap + glyph * 0.5f;
                    var radians = rune.AngleOffset * Mathf.Deg2Rad;
                    var image = slot.Runes[i];
                    image.sprite = RuneSprite(i, runes.Count);
                    var rect = image.rectTransform;
                    rect.sizeDelta = Vector2.one * (glyph / GlyphShare);
                    rect.anchoredPosition = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * distance;
                    rect.localRotation = Quaternion.Euler(0f, 0f, -rune.AngleOffset);
                }
            }
        }

        private float ArcSide() => 2f * (radius + Mathf.Max(0f, thornHeight) + thickness + glowWidth * 1.5f + 4f);

        private Sprite RuneSprite(int index, int count)
        {
            if (runeSprites == null || runeSprites.Length == 0) return null;
            // Mirrored around the tip, so both sides carry the same glyph at the same distance.
            return runeSprites[Mathf.Min(index, count - 1 - index) % runeSprites.Length];
        }

        private void Build()
        {
            if (arcMaterial != null) _material = new Material(arcMaterial);
            else
            {
                var shader = Shader.Find("HexFall/UI/DamageArc");
                if (shader != null) _material = new Material(shader);
            }
            if (_material != null) _material.hideFlags = HideFlags.DontSave;

            for (var i = 0; i < Mathf.Max(1, maxMarks); i++)
            {
                var root = new GameObject("Mark" + i, typeof(RectTransform)).GetComponent<RectTransform>();
                root.gameObject.hideFlags = HideFlags.DontSave;
                root.SetParent(transform, false);
                root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
                root.pivot = new Vector2(0.5f, 0.5f);
                root.anchoredPosition = Vector2.zero;
                root.sizeDelta = Vector2.zero;

                var arcObject = new GameObject("Arc", typeof(RectTransform), typeof(RawImage));
                arcObject.hideFlags = HideFlags.DontSave;
                arcObject.transform.SetParent(root, false);
                var arc = arcObject.GetComponent<RawImage>();
                arc.raycastTarget = false;
                if (_material != null) arc.material = _material;

                var slot = new Slot { Root = root, Arc = arc, Tip = NewImage(root, "Tip", tipSprite) };
                _slots.Add(slot);
                root.gameObject.SetActive(false);
            }
            Layout();
        }

        private static Image NewImage(Transform parent, string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static void Dispose(Object target)
        {
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }
    }
}
