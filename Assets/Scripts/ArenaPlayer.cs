using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class ArenaPlayer : MonoBehaviour
{
    public ArenaLook look;
    public Transform artRoot;
    public Transform gunPivot;
    public CharacterController controller;
    public ArenaGun gun;
    public ArenaSounds sounds;
    public ArenaAvatarMotion avatarMotion;
    public float walkSpeed = 6.7f;
    public float sprintSpeed = 8.35f;
    public float acceleration = 27f;
    public float airControl = 10f;
    public float jumpHeight = 2.15f;
    public float gravity = -25f;
    public float rollCooldown = 5.5f;
    public float rollSpeed = 6.5f;
    public float rollSteer = 31f;
    public float rollDuration = 1.35f;
    public int rollContactDamage = 28;
    public ArenaRollVFX rollVfx;
    public int health = 100;

    float verticalSpeed;
    Vector3 planarVelocity;
    float rollRemaining;
    float rollElapsed;
    Vector3 rollHeading;
    float nextRoll;
    readonly System.Collections.Generic.HashSet<ArenaDummy> rollHits = new System.Collections.Generic.HashSet<ArenaDummy>();
    readonly Collider[] rollContacts = new Collider[32];
    float lastGrounded;
    float nextFootstep;
    float nextHurt;
    float bob;
    float landing;
    Vector3 initialPosition;
    Vector3 baseGunPosition;
    Quaternion baseGunRotation;
    float damageUntil;

    public float RollReadyIn => Mathf.Max(0f, nextRoll - Time.time);
    public float RollRemaining => Mathf.Max(0f, rollRemaining);
    public bool IsRolling => rollRemaining > 0f;
    public bool IsGrounded => controller != null && controller.isGrounded;
    public float Speed => planarVelocity.magnitude;
    public Vector3 PlanarVelocity => planarVelocity;
    public float VerticalSpeed => verticalSpeed;
    public float DamagePulse => Mathf.Clamp01((damageUntil - Time.time) / 1.25f);

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        initialPosition = transform.position;
        if (gunPivot != null)
        {
            baseGunPosition = gunPivot.localPosition;
            baseGunRotation = gunPivot.localRotation;
        }
    }

    void Update()
    {
        if (look == null || controller == null) return;
        if (!look.locked) return;
        if (Input.GetKeyDown(KeyCode.H)) ReceiveDamage(20); // Prueba de la barra de vida.
        if (Input.GetKeyDown(KeyCode.P)) ArenaDummy.ResetAll();
        Move();
        Animate();
    }

    void Move()
    {
        bool grounded = controller.isGrounded;
        if (grounded)
        {
            lastGrounded = Time.time;
            if (verticalSpeed < -1.5f) verticalSpeed = -2.6f;
        }
        float x = Input.GetAxisRaw("Horizontal");
        float y = Input.GetAxisRaw("Vertical");
        Vector3 input = new Vector3(x, 0f, y);
        input = Vector3.ClampMagnitude(input, 1f);
        Vector3 relative = Quaternion.Euler(0f, look.yaw, 0f) * input;
        if (Input.GetKeyDown(KeyCode.Q) && grounded && Time.time >= nextRoll)
            BeginRoll(relative);
        float wantedSpeed = Input.GetKey(KeyCode.LeftShift) ? sprintSpeed : walkSpeed;
        Vector3 wanted = relative * wantedSpeed;
        float accel = grounded ? acceleration : airControl;
        if (IsRolling)
        {
            rollElapsed += Time.deltaTime;
            if (relative.sqrMagnitude > .02f)
                rollHeading = Vector3.Slerp(rollHeading, relative.normalized,
                    1f - Mathf.Exp(-8f * Time.deltaTime)).normalized;
            float phase = Mathf.Clamp01(rollElapsed / rollDuration);
            float rollVelocity = rollSpeed * (1f - phase) * (1f - phase);
            wanted = rollHeading * rollVelocity;
            accel = rollSteer;
            rollRemaining = Mathf.Max(0f, rollRemaining - Time.deltaTime);
            if (rollRemaining <= 0f) EndRoll();
        }
        planarVelocity = Vector3.MoveTowards(planarVelocity, wanted, accel * Time.deltaTime);

        // WASD se interpreta respecto a la cámara, mientras el rostro mira hacia la mira.
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, look.yaw, 0f), 1f - Mathf.Exp(-22f * Time.deltaTime));

        if (!IsRolling && Input.GetKeyDown(KeyCode.Space) && (grounded || Time.time - lastGrounded < .12f))
        {
            verticalSpeed = Mathf.Sqrt(jumpHeight * -2f * gravity);
            lastGrounded = -99f;
            sounds.PlayJump();
        }
        verticalSpeed += gravity * Time.deltaTime;

        CollisionFlags flags = controller.Move((planarVelocity + Vector3.up * verticalSpeed) * Time.deltaTime);
        if (IsRolling) CheckRollContacts();
        if ((flags & CollisionFlags.Below) != 0 && verticalSpeed < 0f)
        {
            if (!grounded && verticalSpeed < -4f) landing = .12f;
            verticalSpeed = -2f;
        }
        if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0) verticalSpeed = 0f;
        if (transform.position.y < -9f) TeleportHome();

        if (grounded && !IsRolling && planarVelocity.magnitude > 1.7f && Time.time >= nextFootstep)
        {
            nextFootstep = Time.time + (wantedSpeed > walkSpeed + .2f ? .26f : .35f);
            sounds.PlayFootstep();
        }
    }

    void Animate()
    {
        if (artRoot == null) return;
        if (IsRolling)
        {
            artRoot.localPosition = Vector3.Lerp(artRoot.localPosition, Vector3.up * .30f, 1f - Mathf.Exp(-18f * Time.deltaTime));
            artRoot.localScale = Vector3.Lerp(artRoot.localScale, Vector3.one * .72f, 1f - Mathf.Exp(-18f * Time.deltaTime));
            if (gunPivot != null)
            {
                gunPivot.localPosition = Vector3.Lerp(gunPivot.localPosition, baseGunPosition, 1f - Mathf.Exp(-16f * Time.deltaTime));
                gunPivot.localRotation = Quaternion.Slerp(gunPivot.localRotation, baseGunRotation, 1f - Mathf.Exp(-18f * Time.deltaTime));
            }
            return;
        }
        float moving = Mathf.Clamp01(Speed / 6f);
        if (controller.isGrounded) bob += Time.deltaTime * (8f + Speed * .8f);
        landing = Mathf.MoveTowards(landing, 0f, Time.deltaTime * 1.3f);
        float hop = controller.isGrounded ? Mathf.Sin(bob) * .034f * moving : 0f;
        artRoot.localPosition = Vector3.Lerp(artRoot.localPosition, Vector3.up * (hop - landing), 1f - Mathf.Exp(-15f * Time.deltaTime));
        float squish = landing > 0f ? .12f : 0f;
        artRoot.localScale = Vector3.Lerp(artRoot.localScale, new Vector3(1f + squish, 1f - squish, 1f + squish), 1f - Mathf.Exp(-12f * Time.deltaTime));
        artRoot.localRotation = Quaternion.Slerp(artRoot.localRotation, Quaternion.Euler(0f, 0f, Mathf.Clamp(-Input.GetAxisRaw("Horizontal") * 8f, -8f, 8f)), 1f - Mathf.Exp(-11f * Time.deltaTime));
        if (gunPivot != null)
        {
            float reloadPose = gun != null && gun.reloading ? Mathf.Sin(Mathf.PI * gun.ReloadProgress) : 0f;
            Vector3 gunTarget = baseGunPosition + new Vector3(.20f, -.04f, .27f) * reloadPose;
            Quaternion turn = baseGunRotation * Quaternion.Euler(10f * reloadPose, -26f * reloadPose, -18f * reloadPose);
            gunPivot.localPosition = Vector3.Lerp(gunPivot.localPosition, gunTarget, 1f - Mathf.Exp(-22f * Time.deltaTime));
            gunPivot.localRotation = Quaternion.Slerp(gunPivot.localRotation, turn, 1f - Mathf.Exp(-22f * Time.deltaTime));
        }
    }

    public void WeaponKick()
    {
        if (gunPivot != null) gunPivot.localPosition -= new Vector3(0f, 0f, .14f);
        if (look != null) look.AddShotRecoil(gun != null ? gun.shotsFired : 0);
        if (avatarMotion != null) avatarMotion.Fire();
    }

    void BeginRoll(Vector3 direction)
    {
        nextRoll = Time.time + rollCooldown;
        rollRemaining = rollDuration;
        rollElapsed = 0f;
        rollHits.Clear();
        controller.height = 1.35f;
        controller.center = new Vector3(0f, .675f, 0f);
        if (direction.sqrMagnitude < .02f) direction = transform.forward;
        rollHeading = direction.normalized;
        planarVelocity = rollHeading * rollSpeed;
        if (sounds != null) sounds.PlayRollStart();
        if (rollVfx != null) rollVfx.SetRolling(true);
        ArenaEffects.SpawnImpactBurst(transform.position + Vector3.up * .18f,
            Vector3.up, ArenaVisuals.Cyan);
    }

    void EndRoll()
    {
        controller.height = 2.12f;
        controller.center = new Vector3(0f, 1.06f, 0f);
        if (rollVfx != null) rollVfx.SetRolling(false);
        if (sounds != null) sounds.PlayRollEnd();
        ArenaEffects.SpawnImpactBurst(transform.position + Vector3.up * .18f,
            Vector3.up, ArenaVisuals.Cyan);
    }

    void CheckRollContacts()
    {
        int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * .68f,
            1.05f, rollContacts, ~(1 << 2), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hitbox = rollContacts[i].GetComponent<ArenaHitbox>();
            if (hitbox != null) ApplyRollHit(hitbox, rollContacts[i].ClosestPoint(transform.position));
        }
    }

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (!IsRolling) return;
        var hitbox = hit.collider.GetComponent<ArenaHitbox>();
        if (hitbox != null) ApplyRollHit(hitbox, hit.point);
    }

    void ApplyRollHit(ArenaHitbox hitbox, Vector3 point)
    {
        if (hitbox.dummy == null || !hitbox.dummy.alive || !rollHits.Add(hitbox.dummy)) return;
        hitbox.dummy.TakeHit(ArenaHitZone.Body, point, rollContactDamage, sounds, false);
        if (sounds != null) sounds.PlayRollHit();
    }

    public void ReceiveDamage(int amount)
    {
        if (Time.time < nextHurt) return;
        nextHurt = Time.time + .22f;
        health = Mathf.Max(0, health - amount);
        damageUntil = Time.time + 1.25f;
        sounds.PlayHit();
        if (health <= 0) Invoke(nameof(TeleportHome), 1.2f);
    }

    void TeleportHome()
    {
        controller.enabled = false;
        transform.position = initialPosition;
        controller.enabled = true;
        health = 100;
        verticalSpeed = 0;
        planarVelocity = Vector3.zero;
        if (IsRolling) EndRoll();
        rollRemaining = 0f;
    }
}
