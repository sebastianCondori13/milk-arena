using System.Collections.Generic;
using UnityEngine;

/// <summary>Rival con hitboxes: daño a la cabeza x1.55, reaparece tras eliminación; ArenaBotAI controla su movimiento.</summary>
public class ArenaDummy : MonoBehaviour
{
    static readonly List<ArenaDummy> all = new List<ArenaDummy>();
    public Transform model;
    public int maxHealth = 100;
    public int health = 100;
    public int eliminations;
    public bool alive = true;
    float respawnAt;
    Vector3 initialScale = Vector3.one;
    Quaternion initialRotation = Quaternion.identity;
    public static int Hits;
    public static int HeadHits;
    public static int ShotsLanded;
    public static int TotalEliminations;

    void Awake()
    {
        all.Add(this);
        if (model != null)
        {
            initialScale = model.localScale;
            initialRotation = model.localRotation;
        }
        var animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.SetBool("Grounded", true);
    }

    void OnDestroy() { all.Remove(this); }

    public void Initialize(Transform art)
    {
        model = art;
        initialScale = art.localScale;
        initialRotation = art.localRotation;
    }

    public void TakeHit(ArenaHitZone zone, Vector3 impact, int baseDamage, ArenaSounds sounds, bool countAsShot = true)
    {
        if (!alive) return;
        int damage = Mathf.RoundToInt(baseDamage * (zone == ArenaHitZone.Head ? 1.55f : zone == ArenaHitZone.Legs ? .8f : 1f));
        health = Mathf.Max(0, health - damage);
        Hits++;
        if (countAsShot) ShotsLanded++;
        if (zone == ArenaHitZone.Head) HeadHits++;
        ArenaEffects.PopNumber(impact + Vector3.up * .15f, damage, zone == ArenaHitZone.Head, Camera.main);
        ArenaEffects.SpawnRing(impact, zone == ArenaHitZone.Head ? ArenaVisuals.Gold : ArenaVisuals.Red, .35f, .24f);
        Camera impactCamera = Camera.main;
        ArenaEffects.SpawnImpactBurst(impact, impactCamera != null ? -impactCamera.transform.forward : Vector3.up,
            zone == ArenaHitZone.Head ? ArenaVisuals.Gold : ArenaVisuals.Red,
            zone == ArenaHitZone.Head);
        sounds.PlayImpact(zone == ArenaHitZone.Head);
        if (model != null) model.localScale = initialScale * (zone == ArenaHitZone.Head ? 1.17f : 1.09f);
        if (model != null)
        {
            float side = Mathf.Clamp(transform.InverseTransformPoint(impact).x * 12f, -9f, 9f);
            model.localRotation = initialRotation * Quaternion.Euler(zone == ArenaHitZone.Head ? -12f : -7f, 0f, -side);
        }
        if (health <= 0)
        {
            alive = false;
            respawnAt = Time.time + 2.15f;
            TotalEliminations++;
            sounds.PlayKnockout();
        }
    }

    void Update()
    {
        if (model == null) return;
        Quaternion resting = initialRotation * Quaternion.Euler(0f,
            Mathf.Sin(Time.time * 1.7f) * 2f, Mathf.Sin(Time.time * 1.2f) * 1.2f);
        model.localRotation = Quaternion.Slerp(model.localRotation, resting,
            1f - Mathf.Exp(-13f * Time.deltaTime));
        if (!alive)
        {
            model.localScale = Vector3.Lerp(model.localScale, new Vector3(1.35f,.2f,1.35f), 1f - Mathf.Exp(-11f * Time.deltaTime));
            if (Time.time >= respawnAt) ResetDummy();
        }
        else
        {
            model.localScale = Vector3.Lerp(model.localScale, initialScale, 1f - Mathf.Exp(-10f * Time.deltaTime));
        }
    }

    public void ResetDummy()
    {
        health = maxHealth;
        alive = true;
        if (model != null) model.localScale = initialScale;
        if (model != null) model.localRotation = initialRotation;
    }

    public static void ResetAll()
    {
        foreach (var d in all) if (d != null) d.ResetDummy();
    }
}
