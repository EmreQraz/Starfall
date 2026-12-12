using UnityEngine;

namespace Starfall.Combat
{
    /// <summary>
    /// Base for the procedural enemy animators (AlienAnimator, InfectedAnimator). AlienEnemy drives the
    /// behaviour and calls these hooks; each animator also says how long its spawn and attack wind-up take,
    /// so the damage lands exactly when the strike is seen.
    /// </summary>
    public abstract class EnemyAnimator : MonoBehaviour
    {
        /// <summary>What the head tracks (the player).</summary>
        public Transform LookTarget { get; set; }

        /// <summary>Seconds of the spawn animation; the enemy does not move or attack before it ends.</summary>
        public abstract float SpawnDuration { get; }

        /// <summary>Seconds from the start of an attack to the moment the blow connects.</summary>
        public abstract float AttackHitDelay { get; }

        public abstract void Spawn();
        public abstract void Attack();
        public abstract void Hit();
        public abstract void Die();
    }
}
