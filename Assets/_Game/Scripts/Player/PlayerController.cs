using System;
using System.Collections;
using UnityEngine;

namespace VerdantRelics
{
    public enum DeathKind { Pit, Water, Bite, Tar }

    /// <summary>
    /// Platformer controller on a legacy dynamic Rigidbody2D. Input arrives through public
    /// members (SetMove / JumpPressed / JumpReleased) so touch and verification share one path.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public class PlayerController : MonoBehaviour
    {
        public enum Mode { Normal, Swinging, Stumbling, Dead }

        [Header("Run")]
        public float runSpeed = 6.8f;
        public float groundAccel = 70f;
        public float airAccel = 34f;
        public float airDrag = 2.5f;
        [Header("Jump")]
        public float jumpVelocity = 13.2f;
        public float gravityScale = 3.3f;
        public float fallGravityMultiplier = 1.35f;
        public float coyoteTime = 0.1f;
        public float jumpBuffer = 0.13f;
        public float jumpCutMultiplier = 0.5f;
        public float vineJumpBoost = 0.65f;
        [Header("Hazards")]
        public float invulnerableAfterHit = 1.2f;
        public float respawnDelay = 1.5f;

        public Vector2 MoveInput { get; private set; }
        public Mode CurrentMode { get; private set; } = Mode.Normal;
        public bool Grounded { get; private set; }
        public Collider2D GroundCollider { get; private set; }
        public int Facing { get; private set; } = 1;
        public Vector2 Velocity => _rb.linearVelocity;
        public bool Invulnerable => Time.time < _invulnerableUntil;
        public float RespawnX { get; set; }
        public DeathKind LastDeath { get; private set; }

        /// <summary>World point the hands hold — used by vines.</summary>
        public Vector2 HandPoint => (Vector2)transform.position + new Vector2(0.1f * Facing, 1.45f);

        public event Action Jumped;
        public event Action<float> Landed;   // impact speed
        public event Action<DeathKind> Died;
        public event Action Respawned;
        public event Action Stumbled;
        public event Action GrabbedVine;

        Rigidbody2D _rb;
        float _noJumpCutUntil, _lastGroundedAt = -10f, _jumpPressedAt = -10f, _invulnerableUntil, _vineReleasedAt = -10f;
        Vine _vine;
        readonly ContactPoint2D[] _contacts = new ContactPoint2D[8];

        void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Dynamic;
            _rb.gravityScale = gravityScale;
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = GetComponent<CapsuleCollider2D>();
            col.size = new Vector2(0.62f, 1.6f);
            col.offset = new Vector2(0f, 0.8f);
            col.sharedMaterial = new PhysicsMaterial2D("Player") { friction = 0f, bounciness = 0f };
            RespawnX = transform.position.x;
        }

        // ------------------------------------------------------------ Input surface
        public void SetMove(Vector2 v) => MoveInput = Vector2.ClampMagnitude(v, 1f);

        public void JumpPressed()
        {
            if (CurrentMode == Mode.Swinging) { ReleaseVine(true); return; }
            _jumpPressedAt = Time.time;
        }

        public void JumpReleased()
        {
            // Variable jump height — but a vine launch is never cut short
            if (CurrentMode == Mode.Normal && _rb.linearVelocityY > 0f && Time.time > _noJumpCutUntil)
                _rb.linearVelocityY *= jumpCutMultiplier;
        }

        bool Playing => GameLoop.Instance == null || GameLoop.Instance.State == RunState.Running;

        // ------------------------------------------------------------ Simulation
        void FixedUpdate()
        {
            UpdateGrounded();
            switch (CurrentMode)
            {
                case Mode.Normal: TickNormal(); break;
                case Mode.Swinging: TickSwing(); break;
                case Mode.Stumbling: TickStumble(); break;
            }
        }

        void UpdateGrounded()
        {
            bool was = Grounded;
            Grounded = false;
            GroundCollider = null;
            if (CurrentMode == Mode.Swinging || CurrentMode == Mode.Dead) return;
            int n = _rb.GetContacts(_contacts);
            for (int i = 0; i < n; i++)
            {
                if (_contacts[i].normal.y > 0.55f && !_contacts[i].collider.isTrigger)
                {
                    Grounded = true;
                    GroundCollider = _contacts[i].collider;
                    break;
                }
            }
            if (Grounded) _lastGroundedAt = Time.time;
            if (Grounded && !was) Landed?.Invoke(Mathf.Abs(_lastFallSpeed));
            _lastFallSpeed = _rb.linearVelocityY;
        }
        float _lastFallSpeed;

        void TickNormal()
        {
            float input = Playing ? MoveInput.x : 0f;
            if (Mathf.Abs(input) > 0.2f) Facing = input > 0 ? 1 : -1;

            float target = input * runSpeed;
            float vx = _rb.linearVelocityX;
            if (Grounded)
                vx = Mathf.MoveTowards(vx, target, groundAccel * Time.fixedDeltaTime);
            else if (Mathf.Abs(input) > 0.2f)
            {
                // Steer in the air, but never brake a vine launch that is already faster than running
                bool carrying = Mathf.Sign(input) == Mathf.Sign(vx) && Mathf.Abs(vx) > Mathf.Abs(target);
                vx = Mathf.MoveTowards(vx, target, (carrying ? airDrag : airAccel) * Time.fixedDeltaTime);
            }
            else
                vx = Mathf.MoveTowards(vx, 0f, airDrag * Time.fixedDeltaTime); // momentum carries
            _rb.linearVelocityX = vx;

            // Better-feeling arc: heavier fall
            _rb.gravityScale = _rb.linearVelocityY < 0f ? gravityScale * fallGravityMultiplier : gravityScale;

            bool canJump = Time.time - _lastGroundedAt <= coyoteTime;
            bool wantsJump = Time.time - _jumpPressedAt <= jumpBuffer;
            if (Playing && canJump && wantsJump)
            {
                _jumpPressedAt = -10f;
                _lastGroundedAt = -10f;
                _rb.linearVelocityY = jumpVelocity;
                Jumped?.Invoke();
            }
        }

        void TickStumble()
        {
            _rb.gravityScale = gravityScale;
            _rb.linearVelocityX = Mathf.MoveTowards(_rb.linearVelocityX, 0f, 10f * Time.fixedDeltaTime);
        }

        // ------------------------------------------------------------ Vines
        public bool CanGrabVine => CurrentMode == Mode.Normal && !Grounded && Time.time - _vineReleasedAt > 0.7f && Playing;

        public void GrabVine(Vine v)
        {
            if (!CanGrabVine) return;
            _vine = v;
            CurrentMode = Mode.Swinging;
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.linearVelocity = Vector2.zero;
            GrabbedVine?.Invoke();
        }

        void TickSwing()
        {
            if (_vine == null) { ReleaseVine(false); return; }
            Vector2 grip = _vine.GripPoint;
            Vector2 offset = HandPoint - (Vector2)transform.position;
            _rb.MovePosition(grip - offset);
            if (Mathf.Abs(_vine.GripVelocity.x) > 0.3f) Facing = _vine.GripVelocity.x > 0 ? 1 : -1;
            if (Playing && MoveInput.y < -0.6f) ReleaseVine(false); // drop
        }

        public void ReleaseVine(bool jump)
        {
            if (CurrentMode != Mode.Swinging) return;
            Vector2 v = _vine != null ? _vine.GripVelocity : Vector2.zero;
            _vine?.Released();
            _vine = null;
            _rb.bodyType = RigidbodyType2D.Dynamic;
            CurrentMode = Mode.Normal;
            _vineReleasedAt = Time.time;
            _rb.linearVelocity = new Vector2(v.x * 1.1f, Mathf.Max(v.y, 0f) + (jump ? jumpVelocity * vineJumpBoost : 0f));
            _noJumpCutUntil = Time.time + 0.4f;
            if (jump) Jumped?.Invoke();
        }

        public Vine CurrentVine => _vine;

        // ------------------------------------------------------------ Hazards
        public void Stumble(float fromX)
        {
            if (CurrentMode == Mode.Dead || Invulnerable || !Playing) return;
            if (CurrentMode == Mode.Swinging) return;
            _invulnerableUntil = Time.time + invulnerableAfterHit;
            CurrentMode = Mode.Stumbling;
            float dir = Mathf.Sign(transform.position.x - fromX);
            if (dir == 0) dir = -Facing;
            _rb.linearVelocity = new Vector2(dir * 4.5f, 6f);
            GameLoop.Instance?.Stumble();
            Stumbled?.Invoke();
            StartCoroutine(EndStumble());
        }

        IEnumerator EndStumble()
        {
            yield return new WaitForSeconds(0.55f);
            if (CurrentMode == Mode.Stumbling) CurrentMode = Mode.Normal;
        }

        public void Die(DeathKind kind)
        {
            if (CurrentMode == Mode.Dead || !Playing) return;
            if (CurrentMode == Mode.Swinging) ReleaseVine(false);
            CurrentMode = Mode.Dead;
            LastDeath = kind;
            _rb.linearVelocity = kind == DeathKind.Pit ? new Vector2(0f, -2f) : Vector2.zero;
            _rb.bodyType = kind == DeathKind.Pit ? RigidbodyType2D.Dynamic : RigidbodyType2D.Kinematic;
            if (kind == DeathKind.Bite) _rb.linearVelocity = new Vector2(0f, -1.2f);
            Died?.Invoke(kind);
            bool lives = GameLoop.Instance == null || GameLoop.Instance.LoseLife();
            StartCoroutine(DeathSequence(lives));
        }

        IEnumerator DeathSequence(bool respawn)
        {
            float t = 0f;
            while (t < respawnDelay)
            {
                if (LastDeath != DeathKind.Pit) _rb.MovePosition(_rb.position + Vector2.down * (0.9f * Time.fixedDeltaTime)); // sink
                else if (t > 0.45f && _rb.bodyType == RigidbodyType2D.Dynamic)
                {
                    // out of sight at the bottom of the pit: stop simulating the fall
                    _rb.linearVelocity = Vector2.zero;
                    _rb.bodyType = RigidbodyType2D.Kinematic;
                }
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            if (!respawn) yield break; // run is over: stay where we fell
            _rb.bodyType = RigidbodyType2D.Dynamic;
            _rb.linearVelocity = Vector2.zero;
            _rb.position = new Vector2(RespawnX, 1.5f);
            transform.position = _rb.position;
            _invulnerableUntil = Time.time + invulnerableAfterHit;
            CurrentMode = Mode.Normal;
            Facing = 1;
            Respawned?.Invoke();
        }

        /// <summary>Teleport for verification / debugging (keeps physics consistent).</summary>
        public void PlaceAt(Vector2 p)
        {
            if (CurrentMode == Mode.Swinging) ReleaseVine(false);
            _rb.position = p;
            transform.position = p;
            _rb.linearVelocity = Vector2.zero;
        }
    }
}
