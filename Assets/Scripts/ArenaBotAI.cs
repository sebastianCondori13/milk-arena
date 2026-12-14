using UnityEngine;

/// <summary>Rival local sencillo para que la arena de referencia tenga combate en movimiento.</summary>
[RequireComponent(typeof(ArenaDummy))]
public class ArenaBotAI : MonoBehaviour
{
    public float strafeRadius = 1.25f;
    public float strafeSpeed = 1.65f;
    public float shotsPerSecond = .72f;
    public int damagePerHit = 8;
    public float accuracy = .36f;

    ArenaDummy dummy;
    ArenaPlayer player;
    ArenaSounds sounds;
    Animator animator;
    Transform muzzle;
    Vector3 anchor;
    float phase;
    float nextShot;

    void Awake()
    {
        dummy = GetComponent<ArenaDummy>();
        sounds = GetComponent<ArenaSounds>();
        animator = GetComponentInChildren<Animator>();
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == "Muzzle") { muzzle = t; break; }
        anchor = transform.position;
        phase = Mathf.Abs(anchor.x) * .46f + Mathf.Abs(anchor.z) * .11f;
    }

    void Update()
    {
        if (player == null) player = FindFirstObjectByType<ArenaPlayer>();
        if (player == null || dummy == null || !dummy.alive) return;

        Vector3 previous = transform.position;
        Vector3 wanted = anchor + Vector3.right * Mathf.Sin(Time.time * .85f + phase) * strafeRadius;
        transform.position = Vector3.MoveTowards(previous, wanted, strafeSpeed * Time.deltaTime);
        Vector3 towardPlayer = player.transform.position - transform.position;
        towardPlayer.y = 0f;
        if (towardPlayer.sqrMagnitude > .1f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(towardPlayer), Time.deltaTime * 220f);
        if (animator != null)
        {
            float lateral = (transform.position.x - previous.x) / Mathf.Max(.001f, Time.deltaTime);
            animator.SetFloat("MoveX", Mathf.Clamp(lateral / 2f, -1f, 1f), .12f, Time.deltaTime);
            animator.SetFloat("MoveY", 0f, .12f, Time.deltaTime);
        }

        if (Time.time < nextShot || towardPlayer.sqrMagnitude > 23f * 23f) return;
        nextShot = Time.time + 1f / shotsPerSecond + Random.Range(-.13f,.16f);
        Vector3 origin = muzzle != null ? muzzle.position : transform.position + Vector3.up * 1.4f;
        Vector3 target = player.transform.position + Vector3.up * 1.1f;
        Vector3 aim = target - origin;
        // El CharacterController del jugador está en Ignore Raycast para no bloquear su propio rifle.
        // La línea de visión del bot incluye esa capa y descarta sus propios colliders explícitamente.
        var hits = Physics.RaycastAll(origin, aim.normalized, aim.magnitude, ~0, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        Collider first = null;
        foreach (var hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.distance < nearest) { nearest = hit.distance; first = hit.collider; }
        }
        if (first == null || first.GetComponentInParent<ArenaPlayer>() != player) return;

        Vector3 miss = Random.insideUnitSphere * .72f;
        miss.y *= .5f;
        ArenaEffects.Tracer(origin, target + miss, new Color(1f,.72f,.33f));
        ArenaEffects.SpawnFlash(origin, aim.normalized);
        ArenaEffects.EjectCasing(origin, aim.normalized, transform.right);
        if (sounds != null) sounds.PlayGun();
        if (animator != null) animator.SetTrigger("Fire");
        if (Random.value < accuracy && !player.IsRolling) player.ReceiveDamage(damagePerHit);
    }
}
