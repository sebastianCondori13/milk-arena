using UnityEngine;

/// <summary>Arma automática manual, munición 30/120, recarga y raycast desde la mira central.</summary>
public class ArenaGun : MonoBehaviour
{
    public ArenaLook look;
    public ArenaPlayer player;
    public ArenaSounds sounds;
    public Transform muzzle;
    public int magazineSize = 30;
    public int rounds = 30;
    public int reserve = 120;
    public int baseDamage = 22;
    public float shotsPerSecond = 9f;
    public float reloadSeconds = 1.55f;
    public float range = 130f;
    public bool autoFire;
    public int shotsFired;
    public bool reloading;
    float nextShot;
    float endReload;
    float visualSpread;
    public float VisualSpread => visualSpread;
    public float ReloadProgress => reloading ? Mathf.Clamp01(1f - (endReload - Time.time) / reloadSeconds) : 0f;
    public string EventText { get; private set; } = "PRACTICA DE TIRO";
    public float EventUntil { get; private set; }

    void Update()
    {
        visualSpread = Mathf.MoveTowards(visualSpread, 0f, Time.deltaTime * 8f);
        if (look == null || !look.locked) return;
        if (Input.GetKeyDown(KeyCode.T))
        {
            autoFire = !autoFire;
            Signal(autoFire ? "DISPARO ALINEADO ACTIVADO" : "DISPARO MANUAL ACTIVADO", 1.8f);
        }
        if (reloading && Time.time >= endReload) FinishReload();
        if (Input.GetKeyDown(KeyCode.R)) StartReload();
        bool wantShoot = (player == null || !player.IsRolling) &&
            (Input.GetMouseButton(0) || (autoFire && HasEnemyInCrosshair()));
        if (wantShoot && Time.time >= nextShot && !reloading)
        {
            if (rounds > 0) Shoot();
            else
            {
                sounds.PlayEmpty();
                nextShot = Time.time + .3f;
            }
        }
        if (rounds == 0 && reserve > 0 && !reloading) StartReload();
    }

    bool HasEnemyInCrosshair()
    {
        if (Physics.Raycast(look.viewCamera.ViewportPointToRay(new Vector3(.5f,.5f)), out RaycastHit hit, range, ~(1 << 2), QueryTriggerInteraction.Ignore))
        {
            ArenaHitbox box = hit.collider.GetComponent<ArenaHitbox>();
            return box != null && box.dummy != null && box.dummy.alive;
        }
        return false;
    }

    public bool CrosshairEnemy => HasEnemyInCrosshair();

    void Shoot()
    {
        rounds--;
        shotsFired++;
        visualSpread = Mathf.Min(visualSpread + 2.3f, 7f);
        nextShot = Time.time + 1f / shotsPerSecond;
        sounds.PlayGun();
        Ray ray = look.viewCamera.ViewportPointToRay(new Vector3(.5f,.5f,0f));
        Vector3 endpoint = ray.GetPoint(range);
        bool didHit = Physics.Raycast(ray, out RaycastHit hit, range, ~(1 << 2), QueryTriggerInteraction.Ignore);
        if (didHit) endpoint = hit.point;

        // La mira elige el objetivo, pero el cañón no puede atravesar una cobertura próxima.
        if (muzzle != null)
        {
            Vector3 toAim = endpoint - muzzle.position;
            float length = toAim.magnitude;
            if (length > .02f && Physics.Raycast(muzzle.position, toAim / length,
                    out RaycastHit muzzleHit, length, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                hit = muzzleHit;
                endpoint = hit.point;
                didHit = true;
            }
        }
        if (didHit)
        {
            ArenaHitbox box = hit.collider.GetComponent<ArenaHitbox>();
            if (box != null && box.dummy != null && box.dummy.alive)
            {
                box.dummy.TakeHit(box.zone, endpoint, baseDamage, sounds);
                Signal(box.zone == ArenaHitZone.Head ? "¡CABEZA!" : "IMPACTO", .38f);
            }
            else
            {
                ArenaEffects.SpawnRing(endpoint, ArenaVisuals.Gold, .16f, .11f);
                ArenaEffects.SpawnImpactBurst(endpoint, hit.normal, ArenaVisuals.Gold);
            }
        }
        if (muzzle != null) ArenaEffects.Tracer(muzzle.position, endpoint, ArenaVisuals.Gold);
        if (muzzle != null)
        {
            ArenaEffects.SpawnFlash(muzzle.position, muzzle.forward);
            ArenaEffects.EjectCasing(muzzle.position, muzzle.forward, muzzle.right);
        }
        if (player != null) player.WeaponKick();
    }

    void StartReload()
    {
        if (rounds >= magazineSize || reserve <= 0 || reloading) return;
        reloading = true;
        endReload = Time.time + reloadSeconds;
        sounds.PlayReload();
        if (player != null && player.avatarMotion != null) player.avatarMotion.Reload();
        Signal("RECARGANDO...", reloadSeconds);
    }

    void FinishReload()
    {
        int take = Mathf.Min(magazineSize - rounds, reserve);
        reserve -= take;
        rounds += take;
        reloading = false;
        Signal("LISTO", .55f);
    }

    void Signal(string s, float duration)
    {
        EventText = s;
        EventUntil = Time.time + duration;
    }
}
