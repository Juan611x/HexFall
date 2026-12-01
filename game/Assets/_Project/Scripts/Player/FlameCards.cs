using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace HexFall.Player
{
    // The flame cards orbiting the fire orb: one quad renderer per card (pooled in the prefab), all sharing one
    // material. FlameCardScheduler decides each card's angle, height, radius and fade; this places the quads on the
    // orbit and passes the per-card fade and noise seed through a MaterialPropertyBlock, so the material stays shared.
    //
    // Orientation: each card is tangent to the sphere, facing outward (its forward axis is the radial direction), so it
    // reads as a wall of flame sliding around the orb. The shader draws both faces, so the back is visible too.
    // Positions are in the orb's local space (orbRadius = the sphere's radius in that space); a card's height is the
    // height of its base, so the quad is lifted by half its size.
    public class FlameCards : MonoBehaviour
    {
        [SerializeField] private Renderer[] cards;
        [Tooltip("Radius of the orb the cards circle, in the local space of this object.")]
        [SerializeField] private float orbRadius = 0.5f;
        [Tooltip("Width and height of a card, in the local space of this object.")]
        [SerializeField] private Vector2 cardSize = new Vector2(0.34f, 0.6f);
        [SerializeField] private float angularSpeedDegrees = 70f;
        [SerializeField] private bool randomDirection = true;
        [SerializeField] private float minLifetime = 1f;
        [SerializeField] private float maxLifetime = 1.8f;
        [Tooltip("Base height of a card, in orb-radius units (0 = the equator).")]
        [SerializeField] private float minHeight = -0.35f;
        [SerializeField] private float maxHeight = 0.5f;
        [Tooltip("Distance from the axis, in orb-radius units (above 1 = outside the sphere).")]
        [SerializeField] private float minRadius = 1.08f;
        [SerializeField] private float maxRadius = 1.3f;
        [SerializeField] private float minExpiryGap = 0.15f;

        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");

        private Random _random;
        private FlameCardScheduler _scheduler;
        private MaterialPropertyBlock _block;
        private float[] _seed;
        private float[] _lastProgress;

        public float OrbRadius => orbRadius;
        public Vector2 CardSize => cardSize;

        public IReadOnlyList<FlameCardState> States
        {
            get
            {
                EnsureScheduler();
                return _scheduler.Cards;
            }
        }

        private void Update() => Step(Time.deltaTime);

        // Test and prefab seam: the quads to drive and the random source (null = a fresh random).
        public void Configure(Renderer[] cardRenderers, Random random)
        {
            cards = cardRenderers;
            _random = random;
            _scheduler = null;
        }

        public void Hide()
        {
            if (cards == null) return;
            foreach (var card in cards)
                if (card != null) card.enabled = false;
        }

        public void Step(float deltaTime)
        {
            EnsureScheduler();
            _scheduler.Tick(deltaTime);

            int count = Math.Min(cards.Length, _scheduler.Cards.Count);
            for (int i = 0; i < count; i++)
            {
                var card = cards[i];
                if (card == null) continue;

                var state = _scheduler.Cards[i];
                if (state.Progress < _lastProgress[i]) _seed[i] = (float)_random.NextDouble() * 100f; // a new card
                _lastProgress[i] = state.Progress;

                Place(card.transform, state);
                card.enabled = state.Fade > 0.001f;
                if (!card.enabled) continue;

                card.GetPropertyBlock(_block);
                _block.SetFloat(FadeId, state.Fade);
                _block.SetFloat(SeedId, _seed[i]);
                card.SetPropertyBlock(_block);
            }
        }

        private void Place(Transform card, FlameCardState state)
        {
            float angle = state.AngleDegrees * Mathf.Deg2Rad;
            var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            card.localPosition = radial * (state.Radius * orbRadius) + Vector3.up * (state.Height * orbRadius + cardSize.y * 0.5f);
            card.localRotation = Quaternion.LookRotation(radial, Vector3.up);
            card.localScale = new Vector3(cardSize.x, cardSize.y, 1f);
        }

        private void EnsureScheduler()
        {
            if (_scheduler != null) return;
            if (cards == null || cards.Length == 0) throw new InvalidOperationException("FlameCards needs card renderers");

            _random = _random ?? new Random();
            _block = _block ?? new MaterialPropertyBlock();
            int count = Mathf.Clamp(cards.Length, 1, FlameCardScheduler.MaxCards);
            _scheduler = new FlameCardScheduler(_random, count, angularSpeedDegrees, randomDirection, minLifetime, maxLifetime,
                minHeight, maxHeight, minRadius, maxRadius, minExpiryGap);
            _seed = new float[count];
            _lastProgress = new float[count];
            for (int i = 0; i < count; i++)
            {
                _seed[i] = (float)_random.NextDouble() * 100f;
                _lastProgress[i] = _scheduler.Cards[i].Progress;
            }
        }
    }
}
