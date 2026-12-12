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

        // ---- Parkour (ROOM 2) ----
        // Platform positions and gaps (1.5-2.5 m) are geometry and live in Level2SceneBuilder.BuildRoom2Course.
        // Walking jump reaches ~3.2 m, sprint jump ~4.8 m (Starter Assets defaults).
        public const float SHUTTLE_PLATFORM_TRAVEL = 2.4f;   // the platform moving along the course
        public const float SHUTTLE_PLATFORM_PAUSE = 1.2f;
        public const float SLIDER_PLATFORM_TRAVEL = 2.8f;    // the last platform sliding sideways
        public const float SLIDER_PLATFORM_PAUSE = 1.3f;
        public const float SLIDER_PLATFORM_PHASE = 0.35f;

        // ---- Steam vents (ROOM 3) ----
        // 15 damage per hit: a careless run through all five rows costs most of the player's health.
        // Each vent cycles idle -> warning -> burst. Idle times per row, easy to hard.
        public const float STEAM_DAMAGE = 15f;
        public const float STEAM_WARNING = 0.5f;
        public const float STEAM_BURST = 1f;
        public const float VENT_ROW1_IDLE = 2.0f;      // single floor vent
        public const float VENT_ROW2_IDLE = 2.2f;      // wall jet
        public const float VENT_ROW3_IDLE = 1.8f;      // three floor vents firing in turn
        public const float VENT_ROW4_IDLE = 1.6f;      // two alternating wall jets
        public const float VENT_ROW5_IDLE = 2.4f;      // full-width curtain
        public const float VENT_ROW5_BURST = 1.3f;
        public const float FLOOR_VENT_PUSH = 5f;       // knockback back towards the entry (m/s)
        public const float WALL_JET_PUSH = 5f;         // knockback across the corridor (m/s)
    }
}
