using UnityEngine;

namespace Starfall.EditorTools
{
    /// <summary>
    /// Every gameplay number of Level 2 in one place. The builders copy them onto the components, so after
    /// changing a value here rebuild with Starfall > Build Level 2 Scene (enemy values: Build Level 2 Assets).
    /// </summary>
    public static class Level2Tuning
    {
        // ---- Player ----
        public const float PLAYER_HEALTH = 100f;

        // ---- Infected crew (ROOM 1) ----
        // The blaster deals 34 per shot, so 70 health = 3 hits. Speeds are well below the player's walk (4 m/s).
        public const float INFECTED_HEALTH = 70f;
        public static readonly Vector2 INFECTED_SPEED = new Vector2(1.45f, 2.05f);
        public const float INFECTED_DAMAGE = 11f;
        public const float INFECTED_ATTACK_RANGE = 1.9f;
        public const float INFECTED_ATTACK_COOLDOWN = 1.7f;   // wind-up 0.55 s is fixed by InfectedAnimator
        public const float INFECTED_STAGGER = 0.45f;          // a hit stops them and breaks a wind-up
        public const float INFECTED_LURCH = 1.55f;            // speed multiplier of the occasional lurch forward
        public const float INFECTED_CORPSE_TIME = 5f;
        public static readonly int[] ROOM1_WAVES = { 3 };
        public const float ROOM1_FIRST_DELAY = 1.2f;
        public const float ROOM1_SPAWN_INTERVAL = 1.6f;
        public const float ROOM1_HEAL_ON_CLEAR = 30f;

        // ---- Steam vents (ROOM 3) ----
        // 15 damage per hit: a careless run through all five rows costs most of the player's health.
        // Per-vent timing (idle / phase) is laid out row by row in Level2SceneBuilder.BuildRoom3Vents.
        public const float STEAM_DAMAGE = 15f;
    }
}
