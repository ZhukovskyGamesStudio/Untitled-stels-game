using UnityEngine;
using UnityEngine.InputSystem;

namespace Stealth.Player
{
    /// <summary>Owner-side first person motor: acceleration based movement, crouch and camera. Tuning: <see cref="MovementSettings"/>.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        MovementSettings m_S = new();

        /// <summary>Applies the tuning (from PlayerConfig): movement and stamina.</summary>
        public void Configure(MovementSettings movement, StaminaSettings stamina)
        {
            m_S = movement ?? new MovementSettings();
            Stamina = new Stamina(stamina);
        }

        public float WalkSpeed => m_S.WalkSpeed;
        public float SprintSpeed => m_S.SprintSpeed;
        public float CrouchSpeed => m_S.CrouchSpeed;
        float GroundAccel => m_S.GroundAccel;
        float GroundDecel => m_S.GroundDecel;
        float AirAccel => m_S.AirAccel;
        float JumpHeight => JumpHeightOverride > 0f ? JumpHeightOverride : m_S.JumpHeight;

        /// <summary>A higher jump than the tuned one (0: the tuned one): the jump boots.</summary>
        public float JumpHeightOverride { get; set; }
        float CoyoteTime => m_S.CoyoteTime;
        float JumpBuffer => m_S.JumpBuffer;
        float GroundSnapDistance => m_S.GroundSnapDistance;
        float SprintFovKick => m_S.SprintFovKick;
        float BobAmplitude => m_S.BobAmplitude;
        float StepsPerMeter => m_S.StepsPerMeter;

        public Vector3 Velocity => m_Velocity;
        public float HorizontalSpeed => new Vector3(m_Velocity.x, 0, m_Velocity.z).magnitude;
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        /// <summary>The player wants to stand up but something is right above the head.</summary>
        public bool BlockedByCeiling { get; private set; }
        public bool Grounded => m_Controller.isGrounded;
        public float Pitch => m_Pitch;
        public Stamina Stamina { get; private set; } = new();

        /// <summary>Raised on landing with the downward speed at impact (m/s).</summary>
        public event System.Action<float> Landed;
        public event System.Action Jumped;

        CharacterController m_Controller;
        Vector3 m_Velocity;
        float m_Pitch;
        float m_HeadHeight = 1.6f;
        float m_LastGroundedTime = -10f;
        float m_JumpQueuedUntil = -10f;
        bool m_WasGrounded = true;
        float m_FallSpeed;
        bool m_CrouchToggled;
        float m_Trauma;
        Vector3 m_Impulse;
        float m_Fov = GameSettings.DefaultFov;
        float m_HeadVelocity;
        float m_BobPhase;
        float m_BobWeight;
        float m_Dip;
        float m_DipVelocity;

        void Awake() => m_Controller = GetComponent<CharacterController>();

        // (desk monitors and the like: a body goes through them, PassableForPlayers)
        void OnEnable() => Stealth.Level.PassableForPlayers.Register(m_Controller != null ? m_Controller : GetComponent<CharacterController>());
        void OnDisable() => Stealth.Level.PassableForPlayers.Unregister(m_Controller);

        public void SetPitch(float pitch) => m_Pitch = pitch;

        /// <summary>Knockback: applied as velocity, horizontal part decays through normal deceleration.</summary>
        public void AddImpulse(Vector3 impulse) => m_Impulse += impulse;

        public void AddTrauma(float amount) => m_Trauma = Mathf.Clamp01(m_Trauma + amount);

        /// <summary>Down in the hatch: the eyes sink to just above the floor (peeking out), the body stays put.</summary>
        public bool InHatch { get; set; }
        /// <summary>The walk's speed × this (the instant coffee, a hard landing: <see cref="PlayerController"/> sets it).</summary>
        public float SpeedScale { get; set; } = 1f;
        /// <summary>Degrees added to the field of view (running on coffee feels fast).</summary>
        public float FovBoost { get; set; }

        /// <summary>
        /// The owner's own body's eyes over its feet, metres (<see cref="HumanRig.EyeHeight"/>; 0 — no body to look out
        /// of): the view stands and crouches at them, not at a height of its own.
        /// </summary>
        public float BodyEyes { get; set; }
        /// <summary>How far the body's own eyes moved level to help a hand reach (world; <see cref="HumanRig.ViewLean"/>): the view goes with them.</summary>
        public Vector3 BodyLean { get; set; }
        /// <summary>The free view turns by itself this fast, degrees per second, and the body with it (a dizzy head: <see cref="PlayerAilments"/> sets it every frame); not in a menu, not held to a seat or a ladder.</summary>
        public float Spin { get; set; }
        /// <summary>The view leans this far to a side, degrees (a dizzy head); not in a menu or at a screen.</summary>
        public float Tilt { get; set; }
        /// <summary>Sitting in the car: no walking, falling or crouching (the car carries the player).</summary>
        public bool Seated { get; set; }

        /// <summary>
        /// The body held facing <see cref="HoldYaw"/> (on the ladder: the rungs; in a seat: the road): the mouse turns the
        /// head up to <see cref="HoldHead"/> degrees to either side and the body a share of it up to <see cref="HoldBody"/>
        /// (<see cref="LookLimits"/>), never round the back. Let go, the body turns to where the head looked.
        /// </summary>
        public bool LookHeld { get; set; }
        public float HoldYaw { get; set; }
        public float HoldHead { get; set; } = 90f;
        public float HoldBody { get; set; }
        /// <summary>Held: the head's turn off the body, and the body's off <see cref="HoldYaw"/>, degrees (0 when free).</summary>
        public float HeadYaw { get; private set; }
        public float BodyYaw { get; private set; }

        float m_Look;          // held: the look's degrees off HoldYaw
        bool m_WasHeld;

        /// <summary>The held look straight at the anchor (sitting down: eyes on the road).</summary>
        public void ResetLook()
        {
            m_Look = 0f;
            HeadYaw = BodyYaw = 0f;
        }
        public const float HatchEyeHeight = 0.24f;

        /// <summary>Crouched at once (pulled up into a duct: no room to stand); it stays crouched until there is (BlockedByCeiling).</summary>
        public void ForceCrouch()
        {
            IsCrouching = true;
            m_Controller.height = PlayerController.CrouchHeight;
            m_Controller.center = new Vector3(0, m_Controller.height / 2f, 0);
        }

        /// <summary>
        /// Ghost mode (a cheat of the F4 panel, owner side): the body collides with nothing and flies where the view looks —
        /// forward and back along the look, sideways, up with jump, down with crouch, faster with sprint.
        /// </summary>
        public bool Ghost { get; private set; }

        public void SetGhost(bool on)
        {
            if (Ghost == on) return;
            Ghost = on;
            if (m_Controller == null) m_Controller = GetComponent<CharacterController>();
            m_Controller.enabled = !on;
            if (!on) Level.PassableForPlayers.Refresh(m_Controller); // (a body switched off and on has lost what it went through)
            ResetMotion();
        }

        public void ResetMotion()
        {
            m_Impulse = Vector3.zero;
            m_Trauma = 0f;
            m_Velocity = Vector3.zero;
            m_CrouchToggled = false;
            m_Tucked = false;
        }

        /// <summary>Simulates one frame. <paramref name="canAct"/> = false while downed or in a menu.</summary>
        public void Tick(PlayerInputState input, bool canAct, bool downed, Transform head, Camera cam, float dt)
        {
            if (!canAct) input = default;
            if (Seated) input = new PlayerInputState { Look = input.Look }; // in the car: look around, the car moves us

            // Raw mouse delta, no smoothing: the camera reacts on the same frame.
            float sens = GameSettings.Sensitivity;
            // (a dizzy head turns the free view only: held to a seat or a ladder it would run to the limit and stay there)
            float turn = input.Look.x * sens + (canAct && !LookHeld ? Spin * dt : 0f);
            if (LookHeld)
            {
                // the body faces its anchor (a share of the look at most), the head turns within its limit
                if (!m_WasHeld) m_Look = LookLimits.Take(transform.eulerAngles.y + HeadYaw, HoldYaw, HoldHead, HoldBody);
                m_Look = LookLimits.Turn(m_Look, turn, HoldHead, HoldBody);
                BodyYaw = LookLimits.Body(m_Look, HoldHead, HoldBody);
                HeadYaw = m_Look - BodyYaw;
                transform.rotation = Quaternion.Euler(0f, HoldYaw + BodyYaw, 0f);
            }
            else
            {
                if (m_WasHeld && HeadYaw != 0f) transform.Rotate(0f, HeadYaw, 0f); // let go: the body turns to where the head looked (the view stays)
                HeadYaw = BodyYaw = 0f;
                transform.Rotate(0f, turn, 0f);
            }
            m_WasHeld = LookHeld;
            m_Pitch = Mathf.Clamp(m_Pitch - input.Look.y * sens * (GameSettings.InvertY ? -1f : 1f), -88f, 88f);

            if (Ghost && !Seated)
            {
                // flying: no floor, no walls, no gravity; what is left of the frame only turns the view
                if (m_Controller.enabled) m_Controller.enabled = false;
                bool up = canAct && Controls.Held(GameAction.Jump);
                transform.position += GhostRules.Velocity(m_Pitch, transform.eulerAngles.y + HeadYaw, input.Move, up, input.CrouchHeld, input.Sprint,
                    m_S.GhostSpeed, m_S.GhostFastSpeed) * dt;
                m_Velocity = Vector3.zero;
                m_LastGroundedTime = -10f;
                input = new PlayerInputState { Look = input.Look };
            }

            if (input.CrouchToggle) m_CrouchToggled = !m_CrouchToggled;
            if (input.Sprint && input.Move.y > 0.1f && m_CrouchToggled && CanStandUp()) m_CrouchToggled = false; // sprint stands up
            if (downed) m_CrouchToggled = false;
            bool crouch = (input.CrouchHeld || m_CrouchToggled) && !downed;
            if (m_Tucked && (m_Controller.isGrounded || downed)) m_Tucked = false; // landed: the knees come down (BlockedByCeiling keeps it low if it must)
            if (m_Tucked) crouch = true;
            BlockedByCeiling = !crouch && IsCrouching && !CanStandUp();
            if (BlockedByCeiling) crouch = true;
            IsCrouching = crouch;
            bool wantsSprint = !crouch && input.Sprint && input.Move.y > 0.1f;
            IsSprinting = wantsSprint && Stamina.CanSprint;
            Stamina.Tick(IsSprinting && HorizontalSpeed > 0.5f, dt);

            float speed = (crouch ? CrouchSpeed : IsSprinting ? SprintSpeed : WalkSpeed) * SpeedScale;
            var wish = transform.forward * input.Move.y + transform.right * input.Move.x;
            if (wish.sqrMagnitude > 1f) wish.Normalize();

            // (ridden along after the last Tick, the controller was switched off and on: it forgot it stood)
            bool grounded = m_Controller.isGrounded || (m_RodeLate && m_WasGrounded);
            m_RodeLate = false;
            var horizontal = MovementMath.Accelerate(m_Velocity, wish, speed * Mathf.Min(1f, input.Move.magnitude),
                grounded ? GroundAccel : AirAccel, grounded ? GroundDecel : AirAccel * 0.5f, dt);
            float now = Time.time;
            if (grounded) m_LastGroundedTime = now;
            if (input.Jump) m_JumpQueuedUntil = now + JumpBuffer;
            // crouched, a jump only from furniture (the way up to a grate): not on a floor, not in a duct
            bool canJump = !downed && canAct && (!crouch || OnFurniture()) && MovementMath.CanJump(now, m_LastGroundedTime, m_JumpQueuedUntil, CoyoteTime);
            if (canJump && !crouch && OnFurniture() && Headroom() < TuckHeadroom)
            {
                // a ceiling right over the head (standing on a desk): the knees come up for the jump, or it is no jump at all
                m_Tucked = crouch = IsCrouching = true;
                m_Controller.height = PlayerController.CrouchHeight;
                m_Controller.center = new Vector3(0, m_Controller.height / 2f, 0);
            }
            if (m_Impulse.sqrMagnitude > 0f)
            {
                horizontal += new Vector3(m_Impulse.x, 0f, m_Impulse.z);
                if (m_Impulse.y > 0f) { m_Velocity.y = m_Impulse.y; grounded = false; }
                m_Impulse = Vector3.zero;
            }
            float vertical;
            bool jumpedNow = canJump;
            if (canJump)
            {
                vertical = MovementMath.JumpVelocity(JumpHeight, Physics.gravity.y);
                m_JumpQueuedUntil = -10f;
                m_LastGroundedTime = -10f;
                Stamina.SpendJump();
                Jumped?.Invoke();
            }
            else vertical = grounded && m_Velocity.y <= 0f ? -2f : m_Velocity.y + Physics.gravity.y * dt;
            m_Velocity = new Vector3(horizontal.x, vertical, horizontal.z);
            var step = m_Velocity * dt;
            // While grounded push down by at least a few centimeters per frame: at high frame rates a tiny push
            // stays inside the skin width and isGrounded starts flickering.
            if (grounded && !jumpedNow && m_Velocity.y <= 0f) step.y = Mathf.Min(step.y, -0.03f);
            if (Seated) { m_Velocity = Vector3.zero; step = Vector3.zero; }
            // standing in the lift's cab: carried up or down with it (the cab's floor moves under the controller)
            float carry = Seated ? 0f : Level.LiftCab.CarryAt(transform.position, dt);
            if (carry != 0f && m_Controller.enabled)
            {
                m_Controller.enabled = false;
                transform.position += Vector3.up * carry;
                m_Controller.enabled = true;
                Level.PassableForPlayers.Refresh(m_Controller);
                if (m_Velocity.y < 0f) m_Velocity.y = -2f;
            }
            // walking in the van's saloon: along with the moving car, turning with it
            if (!Seated && m_Controller.enabled && Vehicles.Car.CarryAt(transform.position, out var along, out float carTurn))
                Ride(along, carTurn);
            if (m_StepOffset < 0f) m_StepOffset = m_Controller.stepOffset;
            m_Controller.stepOffset = StepFor(m_Controller, step, m_StepOffset);
            var flags = Seated || !m_Controller.enabled ? CollisionFlags.None : m_Controller.Move(step);
            if ((flags & CollisionFlags.Above) != 0 && m_Velocity.y > 0f) m_Velocity.y = 0f;

            bool nowGrounded = m_Controller.isGrounded;
            bool recentlyGrounded = grounded || now - m_LastGroundedTime < 0.15f;
            if (!nowGrounded && recentlyGrounded && !jumpedNow && m_Velocity.y <= 0.5f && TrySnapToGround())
            {
                nowGrounded = true;
                SnapCount++;
            }
            if (!nowGrounded) m_FallSpeed = Mathf.Max(0f, -m_Velocity.y);
            if (nowGrounded && !m_WasGrounded)
            {
                Landed?.Invoke(m_FallSpeed);
                m_DipVelocity -= Mathf.Min(m_FallSpeed, 12f) * 0.35f; // camera sinks a little on landing
            }
            m_WasGrounded = nowGrounded;
            if ((flags & CollisionFlags.Sides) != 0)
            {
                // Lose the speed that went into the wall so that we do not "stick" when sliding along it.
                var actual = m_Controller.velocity;
                m_Velocity.x = actual.x;
                m_Velocity.z = actual.z;
            }

            // Crouch height & camera.
            float targetHeight = crouch ? PlayerController.CrouchHeight : PlayerController.StandHeight;
            m_Controller.height = Mathf.MoveTowards(m_Controller.height, targetHeight, dt * 5f);
            m_Controller.center = new Vector3(0, m_Controller.height / 2f, 0);
            float targetHead = InHatch ? HatchEyeHeight : downed ? 0.35f : BodyEyes > 0f ? BodyEyes : (crouch ? HumanMath.CrouchEyes : 1.6f);
            m_HeadHeight = Mathf.SmoothDamp(m_HeadHeight, targetHead, ref m_HeadVelocity, 0.09f, Mathf.Infinity, dt);

            // Head bob follows the distance travelled, so it matches the footsteps at any speed.
            float speedNow = HorizontalSpeed;
            m_BobPhase += speedNow * StepsPerMeter * Mathf.PI * dt;
            float targetWeight = GameSettings.HeadBob && nowGrounded && !downed ? Mathf.Clamp01(speedNow / WalkSpeed) : 0f;
            m_BobWeight = Mathf.MoveTowards(m_BobWeight, targetWeight, dt * 6f);
            float amplitude = BobAmplitude * (crouch ? 0.5f : IsSprinting ? 1.6f : 1f) * m_BobWeight;
            var bob = MovementMath.HeadBob(m_BobPhase, amplitude);
            m_Dip = MovementMath.SpringStep(m_Dip, ref m_DipVelocity, 0f, 2.2f, 0.7f, dt);
            m_Dip = Mathf.Clamp(m_Dip, -0.25f, 0.1f);
            // a body bowing to reach something carries the view with its head (HumanRig.ViewLean: the bow itself is eased)
            var lean = head.parent != null ? head.parent.InverseTransformVector(BodyLean) : BodyLean;
            head.localPosition = new Vector3(bob.x, m_HeadHeight + bob.y + m_Dip, 0) + lean;
            m_Trauma = Mathf.Max(0f, m_Trauma - dt * 1.6f);
            var shake = MovementMath.Shake(m_Trauma, Time.time, 6f);
            head.localRotation = Quaternion.Euler(m_Pitch + shake.x, HeadYaw + shake.y, (downed ? 25f : 0f) + (canAct ? Tilt : 0f) + shake.z);

            // Field of view: a subtle widening while actually running fast.
            bool fast = IsSprinting && HorizontalSpeed > WalkSpeed + 0.5f;
            float targetFov = GameSettings.Fov + (fast ? SprintFovKick : 0f) + FovBoost;
            m_Fov = Mathf.Lerp(m_Fov, targetFov, 1f - Mathf.Exp(-8f * dt));
            if (cam != null) cam.fieldOfView = m_Fov;
        }

        /// <summary>Along with what carries the body, turning with it.</summary>
        void Ride(Vector3 along, float turn)
        {
            bool on = m_Controller.enabled;
            m_Controller.enabled = false;
            transform.position += along;
            transform.Rotate(0f, turn, 0f);
            m_Controller.enabled = on;
            if (!on) return;
            Level.PassableForPlayers.Refresh(m_Controller);
            Physics.SyncTransforms(); // (the car's walls where the car is now, not a frame behind: they would shove the body)
        }

        /// <summary>In the car, sitting or standing: along with what the network moved it after this frame's Update (<see cref="Vehicles.Car.MovedLate"/>).</summary>
        public void RideLate(Vehicles.Car car)
        {
            if (car == null || !car.MovedLate(out var pivot, out var step, out var turn)) return;
            m_RodeLate = true;
            Ride(step + turn * (transform.position - pivot) - (transform.position - pivot), Mathf.DeltaAngle(0f, turn.eulerAngles.y));
        }

        bool m_RodeLate;

        float m_StepOffset = -1f; // the controller's own (the prefab's)
        /// <summary>
        /// How high the controller may step on this move. A CharacterController lifts itself by its step before it goes
        /// sideways, so it needs that much headroom over its own height: crouched (1.1 m + 0.35) it was stopped by the edge
        /// over a hole in a wall it fits into (1.25 m). With a ceiling that low over the body or just ahead, it does not step.
        /// </summary>
        public static float StepFor(CharacterController cc, Vector3 move, float step)
        {
            var dir = new Vector3(move.x, 0f, move.z);
            if (dir.sqrMagnitude < 1e-8f || step <= LowStep) return step;
            dir.Normalize();
            var side = new Vector3(dir.z, 0f, -dir.x) * (cc.radius + 0.05f);
            var middle = cc.transform.TransformPoint(cc.center);
            float up = cc.height / 2f + step + cc.skinWidth + 0.02f;
            for (int ahead = 0; ahead < 3; ahead++)
                for (int s = -1; s <= 1; s++)
                {
                    var from = middle + dir * (ahead * (cc.radius + 0.05f)) + side * s;
                    // (a ray that starts inside a wall does not see it: only what is over a free spot counts)
                    if (Level.PassableForPlayers.Raycast(from, Vector3.up, out var hit, up, Level.LevelMetrics.SolidMask)
                        && hit.normal.y < -0.5f && !hit.collider.transform.IsChildOf(cc.transform)) return LowStep;
                }
            return step;
        }

        /// <summary>The step left under a low ceiling, metres.</summary>
        const float LowStep = 0.03f;

        /// <summary>Pulls the controller down onto walkable ground right below (stairs, curbs, slopes).</summary>
        bool TrySnapToGround()
        {
            const float lift = 0.1f;
            var origin = transform.position + Vector3.up * lift;
            if (!Level.PassableForPlayers.Raycast(origin, Vector3.down, out var hit, GroundSnapDistance + lift, Level.LevelMetrics.SolidMask))
                return false;
            if (Vector3.Angle(hit.normal, Vector3.up) > m_Controller.slopeLimit + 1f) return false;
            float drop = hit.distance - lift;
            if (drop <= 0.001f) return false;
            m_Controller.Move(Vector3.down * (drop + m_Controller.skinWidth));
            m_Velocity.y = -2f;
            return m_Controller.isGrounded;
        }

        public int SnapCount { get; private set; }

        /// <summary>
        /// Under this much room over a standing head a jump is tucked (crouched in the air): standing on a desk under a 2.75 m
        /// ceiling the head nearly touches it, and a standing jump went nowhere — the way up to a ceiling grate (a desk, then
        /// the chest-high piece under the grate) could not be climbed (user, 2026-12-14).
        /// </summary>
        public const float TuckHeadroom = 0.85f;

        /// <summary>
        /// The feet stand on something raised over the storey's floor but below its ceiling — furniture, the way up to a grate
        /// (not a floor under a door frame or a stair flight, not a duct over the ceiling).
        /// </summary>
        bool OnFurniture()
        {
            float y = transform.position.y;
            float over = y - Stealth.Level.LevelLayout.FloorY(Stealth.Level.LevelLayout.FloorOf(y));
            return over > 0.3f && over < Stealth.Level.LevelMetrics.WallHeight - 0.5f;
        } // (from a room's floor 0.95 m: a jump there stays a standing one)
        bool m_Tucked;

        /// <summary>The free height over the standing head, up to a metre.</summary>
        float Headroom()
        {
            // (from the chest: a cast that starts inside the ceiling does not see it)
            float r = m_Controller.radius * 0.9f, chest = 0.9f, toHead = PlayerController.StandHeight - r - chest;
            return Level.PassableForPlayers.SphereCast(transform.position + Vector3.up * chest, r, Vector3.up, out var hit, toHead + 1f, Level.LevelMetrics.SolidMask)
                ? Mathf.Max(0f, hit.distance - toHead) : 1f;
        }

        bool CanStandUp() =>
            !Level.PassableForPlayers.SphereCast(transform.position + Vector3.up * 0.5f, m_Controller.radius * 0.9f, Vector3.up, out _,
                PlayerController.StandHeight - 0.5f, Level.LevelMetrics.SolidMask);
    }
}
