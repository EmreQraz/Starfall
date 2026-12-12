using UnityEngine;

namespace Starfall.Combat
{
    /// <summary>
    /// Procedural animation for the jointed infected crew model (no rig or clips), built like AlienAnimator
    /// but with a human, broken body language:
    /// - a shambling, uneven gait driven by the distance actually travelled (no sliding feet): the left leg
    ///   drags stiffly, the body drops and lurches onto it, steps speed up and stall;
    /// - arms reaching forward, a lolling head that now and then snaps towards the player;
    /// - crawling up out of the floor on spawn, a long readable wind-up before the lunge, a stagger when hit
    ///   and a collapse (knees buckle, then the body falls flat on its face).
    /// Signs follow Unity's axes: a negative X rotation swings a hanging limb forward.
    /// </summary>
    public class InfectedAnimator : EnemyAnimator
    {
        private const float STRIDE_LENGTH = 0.95f;     // metres per full walk cycle
        private const float SPAWN_TIME = 2.3f;
        private const float WIND_UP = 0.55f;           // arms up and back; the blow lands right after
        private const float ATTACK_TIME = 1.05f;
        private const float DEATH_TIME = 1.35f;
        private const float HIT_RECOVERY = 4.5f;
        private const float POSE_SHARPNESS = 10f;
        private const float BELOW_FLOOR = -1.95f;      // pelvis offset at the start of the spawn: fully under the floor
        private const float LYING_PELVIS = -0.78f;     // pelvis offset when lying face down
        private const string BASE_COLOR = "_BaseColor";

        [Header("Joints")]
        [SerializeField] private Transform pelvis;
        [SerializeField] private Transform torso;
        [SerializeField] private Transform head;
        [SerializeField] private Transform jaw;
        [SerializeField] private Transform upperArmL, foreArmL, upperArmR, foreArmR;
        [SerializeField] private Transform thighL, shinL, thighR, shinR;

        [Header("Motion")]
        [Tooltip("Speed treated as a full stride; slower movement blends towards standing.")]
        [SerializeField] private float walkSpeed = 2f;
        [SerializeField] private float legSwing = 30f;
        [SerializeField] private float kneeBend = 52f;
        [Tooltip("0 = even gait, 1 = the left leg barely bends and drags.")]
        [SerializeField, Range(0f, 1f)] private float limp = 0.6f;
        [SerializeField] private float hunch = 16f;
        [Tooltip("How far the arms reach forward (degrees from hanging).")]
        [SerializeField] private float reach = 68f;
        [SerializeField] private float headLoll = 20f;
        [SerializeField] private Vector2 snapInterval = new Vector2(1.8f, 4f);
        [SerializeField] private float snapHold = 0.7f;
        [SerializeField] private Color hitFlashColor = new Color(1f, 1f, 1f);

        private Vector3 pelvisRest;
        private Vector3 lastPosition;
        private float lastYaw;
        private float phase;
        private float speed01;
        private float turnRoll;
        private float spawnTimer = -1f;
        private float attackTimer;
        private float deathTimer = -1f;
        private float hitKick;
        private float hitSide;
        private float flashTimer;
        private float nextSnap;
        private float snapUntil;
        private Vector2 headAngles;
        private float seed;
        private Renderer[] renderers;
        private MaterialPropertyBlock block;

        public override float SpawnDuration => SPAWN_TIME;
        public override float AttackHitDelay => WIND_UP;
        public bool IsDeathFinished => deathTimer >= DEATH_TIME;

        private void Awake()
        {
            pelvisRest = pelvis.localPosition;
            lastPosition = transform.position;
            lastYaw = transform.eulerAngles.y;
            seed = Random.value * 100f;
            phase = Random.value * Mathf.PI * 2f;
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            nextSnap = Time.time + Random.Range(snapInterval.x, snapInterval.y);
        }

        public override void Spawn()
        {
            spawnTimer = 0f;
            pelvis.localPosition = pelvisRest + Vector3.up * BELOW_FLOOR;   // hidden until the climb starts
        }

        public override void Attack()
        {
            attackTimer = ATTACK_TIME;
            snapUntil = Time.time + ATTACK_TIME;   // stare at the target through the whole attack
        }

        public override void Hit()
        {
            hitKick = 1f;
            hitSide = Random.value < 0.5f ? -1f : 1f;
            attackTimer = 0f;                       // a hit breaks the swing
            flashTimer = 0.09f;
            SetFlash(true);
        }

        public override void Die()
        {
            deathTimer = 0f;
            spawnTimer = -1f;
            SetFlash(false);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            UpdateLocomotion(dt);
            UpdateTimers(dt);

            if (deathTimer >= 0f)
            {
                deathTimer += dt;
                PoseDeath(Mathf.Clamp01(deathTimer / DEATH_TIME), dt);
                return;
            }

            float t = Time.time + seed;
            PoseAlive(dt, t);
            if (spawnTimer >= 0f)
            {
                spawnTimer += dt;
                PoseSpawn(Mathf.Clamp01(spawnTimer / SPAWN_TIME), t);
                if (spawnTimer >= SPAWN_TIME) spawnTimer = -1f;
            }
        }

        private void UpdateLocomotion(float dt)
        {
            Vector3 delta = transform.position - lastPosition;
            delta.y = 0f;
            lastPosition = transform.position;
            float speed = delta.magnitude / dt;
            speed01 = Mathf.Lerp(speed01, Mathf.Clamp01(speed / walkSpeed), 1f - Mathf.Exp(-6f * dt));

            // Uneven cadence: the cycle hurries through the good step and stalls on the bad one. The average
            // over a cycle is still one stride per STRIDE_LENGTH, so the feet keep up with the ground.
            float advance = delta.magnitude / STRIDE_LENGTH * Mathf.PI * 2f;
            phase += advance * (1f + limp * 0.45f * Mathf.Cos(phase));

            float yaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
            lastYaw = yaw;
            turnRoll = Mathf.Lerp(turnRoll, Mathf.Clamp(-yawRate * 0.06f, -12f, 12f), 1f - Mathf.Exp(-5f * dt));
        }

        private void UpdateTimers(float dt)
        {
            attackTimer = Mathf.Max(0f, attackTimer - dt);
            hitKick *= Mathf.Exp(-HIT_RECOVERY * dt);
            if (flashTimer > 0f)
            {
                flashTimer -= dt;
                if (flashTimer <= 0f) SetFlash(false);
            }
        }

        private void PoseAlive(float dt, float t)
        {
            float idle = 1f - speed01;
            float sinP = Mathf.Sin(phase);
            float cosP = Mathf.Cos(phase);
            // Weight on the bad (left) leg during the second half of the cycle.
            float onBadLeg = Mathf.Max(0f, -sinP) * speed01;
            float onGoodLeg = Mathf.Max(0f, sinP) * speed01;
            float sway = Mathf.Sin(t * 0.8f) * idle;

            // Attack: wind-up (arms up and back, lean back), lunge (fall forward, arms slam down), recover.
            float a = attackTimer > 0f ? 1f - attackTimer / ATTACK_TIME : 0f;
            float windUpEnd = WIND_UP / ATTACK_TIME;
            float windUp = a > 0f && a < windUpEnd ? Mathf.SmoothStep(0f, 1f, a / windUpEnd) : 0f;
            float lunge = a >= windUpEnd ? Mathf.Sin(Mathf.Clamp01((a - windUpEnd) / (1f - windUpEnd)) * Mathf.PI) : 0f;
            float strike = a >= windUpEnd ? Mathf.Clamp01((a - windUpEnd) / 0.15f) * (1f - Mathf.Clamp01((a - 0.8f) / 0.2f)) : 0f;

            // Pelvis: drops hard onto the bad leg, small hop off the good one, hips roll with the limp.
            float bob = onGoodLeg * 0.045f - onBadLeg * 0.08f - idle * 0.03f + lunge * -0.06f;
            pelvis.localPosition = pelvisRest + new Vector3(sinP * 0.035f * speed01 + sway * 0.02f, bob, lunge * 0.12f - hitKick * 0.08f);
            float hipRoll = onBadLeg * 11f - onGoodLeg * 4f + turnRoll * 0.5f;
            Blend(pelvis, Quaternion.Euler(0f, sinP * 7f * speed01, hipRoll), dt);

            // Torso: hunched, lurching forward and sideways over the bad leg, thrown back by hits.
            float lean = hunch + onBadLeg * 12f + Mathf.Sin(t * 1.3f) * 3f * idle - windUp * 16f + lunge * 34f - hitKick * 30f;
            float roll = -onBadLeg * 9f + onGoodLeg * 3f + turnRoll + sway * 4f + hitKick * hitSide * 12f;
            Blend(torso, Quaternion.Euler(lean, -sinP * 8f * speed01 + hitKick * hitSide * 10f, roll), dt);

            // Legs: the good leg swings normally; the bad leg swings short and stays almost straight.
            PoseLeg(thighR, shinR, sinP, cosP, 1f, 0f, dt);
            PoseLeg(thighL, shinL, -sinP, -cosP, 1f - limp * 0.45f, limp, dt);

            // Arms reach forward, swaying loosely; the infected left arm hangs lower. Up and back in the wind-up.
            float armSway = Mathf.Sin(t * 1.4f) * 7f;
            float walkLag = Mathf.Sin(phase - 0.7f) * 9f * speed01;
            float raise = windUp * -95f;                      // further forward and up, over the head
            float slam = strike * 85f;                        // fast swing down
            float flail = hitKick * 35f;
            Blend(upperArmR, Quaternion.Euler(-reach - walkLag + armSway + raise + slam + flail, 0f, 10f + windUp * 15f), dt);
            Blend(upperArmL, Quaternion.Euler(-reach * 0.72f + walkLag - armSway * 0.8f + raise + slam + flail, 0f, -14f - windUp * 15f), dt);
            float elbow = -22f + Mathf.Sin(t * 2.1f) * 6f - windUp * 25f + strike * 20f;
            Blend(foreArmR, Quaternion.Euler(elbow, 0f, 0f), dt);
            Blend(foreArmL, Quaternion.Euler(elbow * 0.6f - 8f, 0f, 0f), dt);

            PoseHead(dt, t, windUp, lunge);
        }

        private void PoseLeg(Transform thigh, Transform shin, float sinP, float cosP, float swingScale, float stiffness, float dt)
        {
            float swing = -sinP * legSwing * swingScale * speed01;              // negative = leg forward
            float knee = Mathf.Max(0f, cosP) * kneeBend * (1f - stiffness * 0.7f) * speed01;
            float idleBend = (1f - speed01) * 10f;
            float splay = stiffness * 5f * speed01;                             // the dragged leg swings out a little
            Blend(thigh, Quaternion.Euler(swing - idleBend, 0f, thigh == thighL ? -splay : splay), dt);
            Blend(shin, Quaternion.Euler(knee + idleBend * 1.5f + 4f, 0f, 0f), dt);
        }

        private void PoseHead(float dt, float t, float windUp, float lunge)
        {
            bool snapping = Time.time < snapUntil;
            if (!snapping && Time.time >= nextSnap)
            {
                snapUntil = Time.time + snapHold;
                nextSnap = snapUntil + Random.Range(snapInterval.x, snapInterval.y);
                snapping = true;
            }

            // Lolling: slow drifting tilt and droop. Snapping: a jerk straight at the player.
            Vector2 desired = new Vector2(18f + Mathf.Sin(t * 0.7f) * 8f, Mathf.Sin(t * 0.43f) * 14f);
            float rollTarget = Mathf.Sin(t * 0.55f) * headLoll;
            if (snapping && LookTarget != null)
            {
                Vector3 local = torso.InverseTransformPoint(LookTarget.position + Vector3.up * 1.5f) - head.localPosition;
                desired.x = Mathf.Clamp(-Mathf.Atan2(local.y, Mathf.Max(0.1f, local.z)) * Mathf.Rad2Deg, -35f, 35f);
                desired.y = Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(0.1f, local.z)) * Mathf.Rad2Deg, -60f, 60f);
                rollTarget *= 0.2f;
            }
            float rate = snapping ? 22f : 2.5f;
            headAngles = Vector2.Lerp(headAngles, desired, 1f - Mathf.Exp(-rate * dt));

            float roll = Mathf.Lerp(rollTarget, 0f, windUp);
            head.localRotation = Quaternion.Euler(headAngles.x - windUp * 30f + lunge * 10f - hitKick * 35f,
                headAngles.y, roll + hitKick * hitSide * 25f);

            float jawOpen = 12f + Mathf.Max(0f, Mathf.Sin(t * 1.7f)) * 6f + windUp * 25f + lunge * 15f + hitKick * 10f;
            jaw.localRotation = Quaternion.Euler(jawOpen, 0f, Mathf.Sin(t * 3.1f) * 3f);
        }

        /// <summary>
        /// Climbing up out of the floor: the hands come up first, grab the floor and pull the body up,
        /// then it rises jerkily from a crouch and the head snaps up. Overrides the alive pose.
        /// </summary>
        private void PoseSpawn(float k, float t)
        {
            float twitch = Mathf.Sin(t * 37f) * Mathf.Sin(t * 11f);
            float height;
            float armPitch, elbow, lean;
            if (k < 0.25f)
            {
                float u = k / 0.25f;
                height = Mathf.Lerp(BELOW_FLOOR, -1.2f, Mathf.SmoothStep(0f, 1f, u));
                armPitch = -170f + twitch * 6f;            // arms straight up, groping
                elbow = -10f;
                lean = 5f;
            }
            else if (k < 0.65f)
            {
                float u = (k - 0.25f) / 0.4f;
                // Two heaves with a stall between them.
                float heave = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.8f)) * 0.55f
                              + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.5f) * 2f)) * 0.45f;
                height = Mathf.Lerp(-1.2f, -0.6f, heave) + twitch * 0.015f;
                armPitch = Mathf.Lerp(-150f, -15f, heave);  // hands planted on the floor, pushing
                elbow = Mathf.Lerp(-60f, -15f, heave);
                lean = Mathf.Lerp(20f, 55f, heave);
            }
            else
            {
                float u = (k - 0.65f) / 0.35f;
                float rise = Mathf.SmoothStep(0f, 1f, u);
                height = Mathf.Lerp(-0.6f, 0f, rise) + twitch * 0.01f * (1f - rise);
                armPitch = Mathf.Lerp(-15f, -reach, rise);
                elbow = Mathf.Lerp(-15f, -22f, rise);
                lean = Mathf.Lerp(55f, hunch, rise);
                if (u > 0.85f) snapUntil = Time.time + snapHold;   // head snaps up at the player at the end
            }

            pelvis.localPosition = pelvisRest + Vector3.up * height;
            torso.localRotation = Quaternion.Euler(lean, twitch * 4f, twitch * 3f);
            upperArmL.localRotation = Quaternion.Euler(armPitch + 6f, 0f, -12f);
            upperArmR.localRotation = Quaternion.Euler(armPitch - 4f, 0f, 12f);
            foreArmL.localRotation = foreArmR.localRotation = Quaternion.Euler(elbow, 0f, 0f);
            float crouch = Mathf.Clamp01((height + 0.6f) / 0.6f);           // 0 crouched .. 1 standing
            thighL.localRotation = thighR.localRotation = Quaternion.Euler(Mathf.Lerp(-70f, -6f, crouch), 0f, 0f);
            shinL.localRotation = shinR.localRotation = Quaternion.Euler(Mathf.Lerp(110f, 10f, crouch), 0f, 0f);
        }

        /// <summary>Knees buckle, the body tips forward and slams flat on its face; arms splay out.</summary>
        private void PoseDeath(float k, float dt)
        {
            const float BUCKLE = 0.3f;
            if (k < BUCKLE)
            {
                float e = Mathf.SmoothStep(0f, 1f, k / BUCKLE);
                pelvis.localPosition = Vector3.Lerp(pelvis.localPosition, pelvisRest + new Vector3(0f, -0.38f, 0.05f), e);
                Settle(pelvis, Quaternion.Euler(10f, 0f, 6f), e);
                Settle(torso, Quaternion.Euler(30f, 8f, -6f), e);
                Settle(head, Quaternion.Euler(-25f, 0f, 15f), e);           // head thrown back as the knees go
                Settle(thighL, Quaternion.Euler(-70f, 0f, 6f), e);
                Settle(thighR, Quaternion.Euler(-60f, 0f, -6f), e);
                Settle(shinL, Quaternion.Euler(100f, 0f, 0f), e);
                Settle(shinR, Quaternion.Euler(95f, 0f, 0f), e);
                Settle(upperArmL, Quaternion.Euler(-30f, 0f, -20f), e);
                Settle(upperArmR, Quaternion.Euler(-40f, 0f, 20f), e);
                return;
            }

            // Falling forward: accelerating, with a small bounce on impact.
            float f = (k - BUCKLE) / (1f - BUCKLE);
            float fall = Mathf.Clamp01(f / 0.6f);
            fall *= fall;
            float bounce = f > 0.6f ? Mathf.Sin((f - 0.6f) / 0.4f * Mathf.PI) * 0.06f * (1f - f) : 0f;
            float s = 1f - Mathf.Exp(-14f * dt);
            pelvis.localPosition = Vector3.Lerp(pelvis.localPosition,
                pelvisRest + new Vector3(0f, Mathf.Lerp(-0.38f, LYING_PELVIS, fall) + bounce, Mathf.Lerp(0.05f, 0.45f, fall)), s * 2f);
            pelvis.localRotation = Quaternion.Slerp(pelvis.localRotation, Quaternion.Euler(Mathf.Lerp(10f, 86f, fall), 0f, 6f), s * 2f);
            Settle(torso, Quaternion.Euler(4f, 6f, -4f), s);
            Settle(head, Quaternion.Euler(-10f, 70f, 20f), s);              // face turned to the side on the floor
            Settle(jaw, Quaternion.Euler(28f, 0f, 0f), s);
            Settle(thighL, Quaternion.Euler(4f, 0f, 10f), s);
            Settle(thighR, Quaternion.Euler(-12f, 0f, -8f), s);
            Settle(shinL, Quaternion.Euler(15f, 0f, 0f), s);
            Settle(shinR, Quaternion.Euler(40f, 0f, 0f), s);
            Settle(upperArmL, Quaternion.Euler(-160f, 0f, -35f), s);         // one arm flung past the head
            Settle(upperArmR, Quaternion.Euler(10f, 0f, 25f), s);            // the other along the body
            Settle(foreArmL, Quaternion.Euler(-20f, 0f, 0f), s);
            Settle(foreArmR, Quaternion.Euler(-35f, 0f, 0f), s);
        }

        private static void Settle(Transform joint, Quaternion target, float amount)
        {
            joint.localRotation = Quaternion.Slerp(joint.localRotation, target, amount);
        }

        private static void Blend(Transform joint, Quaternion target, float dt)
        {
            joint.localRotation = Quaternion.Slerp(joint.localRotation, target, 1f - Mathf.Exp(-POSE_SHARPNESS * dt));
        }

        private void SetFlash(bool isOn)
        {
            foreach (var r in renderers)
            {
                if (isOn)
                {
                    block.SetColor(BASE_COLOR, hitFlashColor);
                    r.SetPropertyBlock(block);
                }
                else
                {
                    r.SetPropertyBlock(null);
                }
            }
        }
    }
}
