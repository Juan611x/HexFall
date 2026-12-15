using HexFall.Player.Spells;
using UnityEngine;

namespace HexFall.Player
{
    // Makes a training dummy fire a slow bolt straight ahead at a fixed rhythm, so the player can test
    // taking damage and parrying. Stops while the dummy is dead.
    // With a spell the shot is that spell's bolt (look, impact and the hit shell on the struck wizard), but it flies
    // at the dummy's speed and deals the dummy's damage, so it stays easy to read and parry.
    [RequireComponent(typeof(TrainingDummy))]
    public class DummyShooter : MonoBehaviour
    {
        [SerializeField] private Bolt boltPrefab;
        [Tooltip("Optional: the spell whose bolt is fired. Empty fires the plain bolt.")]
        [SerializeField] private SpellDefinition spell;
        [SerializeField] private Transform muzzle;
        [SerializeField] private float intervalSeconds = 2.5f;
        [SerializeField] private float windUpSeconds = 0.25f;
        [SerializeField] private float boltSpeed = 12f;
        [SerializeField] private int damage = 10;

        private static readonly int ShootTrigger = Animator.StringToHash("Shoot");

        private TrainingDummy _dummy;
        private Animator _animator;
        private float _nextShotAt;
        private float _fireAt = float.PositiveInfinity;

        private void Awake()
        {
            _dummy = GetComponent<TrainingDummy>();
            _animator = GetComponentInChildren<Animator>();
            _nextShotAt = Time.time + intervalSeconds;
        }

        private void Update()
        {
            if (_dummy.CurrentHealth <= 0)
            {
                _fireAt = float.PositiveInfinity;
                _nextShotAt = Time.time + intervalSeconds;
                return;
            }

            if (Time.time >= _nextShotAt)
            {
                _nextShotAt = Time.time + intervalSeconds;
                _fireAt = Time.time + windUpSeconds;
                if (_animator != null) _animator.SetTrigger(ShootTrigger);
            }

            if (Time.time < _fireAt) return;
            _fireAt = float.PositiveInfinity;
            Fire();
        }

        // Launches one shot from the muzzle along the dummy's facing. Null when there is no bolt to fire.
        internal Bolt Fire()
        {
            var prefab = spell != null ? spell.ProjectileOr(boltPrefab) : boltPrefab;
            if (prefab == null) return null;
            var origin = muzzle != null ? muzzle : transform;
            var bolt = BoltPool.Get(prefab, origin.position, Quaternion.identity);
            try
            {
                if (spell == null)
                {
                    bolt.Launch(gameObject, transform.forward, boltSpeed, damage);
                }
                else
                {
                    var projectile = spell.Projectile;
                    projectile.speed = boltSpeed;
                    bolt.Launch(gameObject, transform.forward, projectile, damage, spell);
                }
            }
            catch
            {
                BoltPool.Release(bolt); // a bolt that never flew must not stay active
                throw;
            }
            if (spell != null && spell.Effects.castEffect != null)
                Instantiate(spell.Effects.castEffect, origin.position, Quaternion.LookRotation(transform.forward));
            return bolt;
        }
    }
}
