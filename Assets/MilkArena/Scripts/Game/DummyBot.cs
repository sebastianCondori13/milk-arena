using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.AI;

namespace MilkArena
{
    /// <summary>
    /// Personaje de práctica, controlado por el host. Por defecto se queda quieto.
    /// Con F1 se mueve y con F2 dispara al rival más cercano.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DummyBot : MonoBehaviour
    {
        public static bool Moves;
        public static bool Shoots;

        public Vector3 HomePosition { get; private set; }
        public float HomeYaw { get; private set; }

        readonly RaycastHit[] hits = new RaycastHit[16];
        CharacterController controller;
        NetworkTransform netTransform;
        Combatant self;
        ChibiRig rig;
        CharacterSync sync;
        Vector3 velocity;
        float phase, nextShot, burstLeft, verticalSpeed;

        // ------------------------------------------------------------ bot de partida (Smart)
        /// <summary>Bot que juega de verdad: camina por la malla, persigue el objetivo del modo y pelea.</summary>
        public bool Smart;
        NavMeshPath navPath;
        readonly Vector3[] corners = new Vector3[48];
        int cornerCount, cornerIndex;
        float repathAt, stuckTime, jumpCooldown, seenAt, strafeDir = 1f, strafeSwitch, grenadeAt;
        bool hunter, padFlight, partial;
        Vector3 flight, pathGoal;
        Combatant seen;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            netTransform = GetComponent<NetworkTransform>();
            self = GetComponent<Combatant>();
            rig = GetComponent<ChibiRig>();
            sync = GetComponent<CharacterSync>();
            HomePosition = transform.position;
            HomeYaw = transform.eulerAngles.y;
            phase = Random.value * 10f;
            hunter = false;
            navPath = new NavMeshPath();
            grenadeAt = Time.time + Random.Range(6f, 14f);
        }

        public void PlaceAt(Vector3 position, float yaw)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            controller.enabled = true;
            if (netTransform != null && netTransform.IsSpawned)
                netTransform.Teleport(position, transform.rotation, transform.localScale);
            velocity = flight = Vector3.zero;
            padFlight = wasCarrying = false;
            verticalSpeed = stuckTime = jumpCooldown = lane = 0f;
            cornerCount = 0;
            repathAt = 0f;
        }

        Combatant NearestEnemy(out float distance)
        {
            Combatant best = null;
            distance = float.MaxValue;
            for (int i = 0; i < Combatant.All.Count; i++)
            {
                var c = Combatant.All[i];
                if (c == self || c.Dead || Combatant.Allies(c, self) || c.Cloaked) continue;
                float d = (c.transform.position - transform.position).sqrMagnitude;
                if (d >= distance) continue;
                distance = d;
                best = c;
            }
            distance = Mathf.Sqrt(distance);
            return best;
        }

        void Update()
        {
            if (!self.IsSpawned || self.Dead) return;
            float dt = Time.deltaTime;
            var tuning = MilkTuning.I;
            if (Smart)
            {
                TickSmart(dt);
                return;
            }

            var enemy = NearestEnemy(out float distance);
            if (enemy != null)
            {
                Vector3 to = enemy.transform.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.1f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to.normalized), 240f * dt);
            }

            Vector3 wish = Vector3.zero;
            if (Moves)
            {
                phase += dt * 0.9f;
                Vector3 target = HomePosition + transform.right * Mathf.Sin(phase) * 5f;
                Vector3 to = target - transform.position;
                to.y = 0f;
                wish = Vector3.ClampMagnitude(to, 1f) * tuning.botMoveSpeed;
            }
            velocity = Vector3.MoveTowards(velocity, wish, 30f * dt);
            verticalSpeed = controller.isGrounded ? -2f : verticalSpeed - MapInfo.Gravity * dt;
            controller.Move((velocity + Vector3.up * verticalSpeed) * dt);

            rig.worldVelocity = velocity;
            rig.grounded = controller.isGrounded;
            rig.aimPitch = 0f;

            if (Shoots && enemy != null) TickShooting(enemy, distance);
        }

        // ------------------------------------------------------------ cerebro del bot

        void TickSmart(float dt)
        {
            var tuning = MilkTuning.I;
            var hero = tuning.Hero(self.Hero);
            MilkNav.Ensure();

            var enemy = VisibleEnemy(34f, out float distance);
            if (enemy != seen)
            {
                seen = enemy;
                seenAt = Time.time;
            }
            bool carrying = MilkCan.IsCarrying(self);
            // Siempre queda un corredor. El último bot vivo cubre al equipo;
            // se reasigna al entrar un amigo, sin depender de quién salió primero.
            int ahead = 0, behind = 0;
            foreach (var b in Combatant.All)
            {
                if (!b || b == self || b.team != self.team || !b.smartBot || b.Dead || b.objective) continue;
                if (b.NetworkObjectId < self.NetworkObjectId) ahead++; else behind++;
            }
            runnerSlot = ahead;
            hunter = ahead > 0 && behind == 0 && !carrying;
            var match = MilkMatch.I;
            bool running = match && !hunter && match.Mode != GameMode.Deathmatch;
            if (wasCarrying != carrying)
            {
                wasCarrying = carrying;
                repathAt = lane = 0f;
            }

            Vector3 move;
            bool wantJump = false;
            if (enemy != null && distance < 13f && !carrying && !running)
            {
                // De cerca: se mueve de lado para que no le acierten tan fácil
                if (Time.time > strafeSwitch)
                {
                    strafeDir = -strafeDir;
                    strafeSwitch = Time.time + Random.Range(0.6f, 1.6f);
                    wantJump = Random.value < 0.15f;
                }
                Vector3 to = enemy.transform.position - transform.position;
                to.y = 0f;
                to.Normalize();
                move = Vector3.Cross(Vector3.up, to) * strafeDir + (distance < 6f ? -to * 0.6f : to * 0.2f);
            }
            else
            {
                var goal = Goal();
                if (!FarmRoute(ref goal, out move)) move = Steer(goal, ref wantJump);
            }

            float speed = tuning.botMoveSpeed * hero.speedMultiplier * (carrying ? tuning.carrySpeedMultiplier : 1f);
            Vector3 wish = Vector3.ClampMagnitude(new Vector3(move.x, 0f, move.z), 1f) * speed;
            velocity = Vector3.MoveTowards(velocity, wish, 30f * dt);

            // Mira al rival si lo ve; si no, hacia donde camina
            Vector3 face = enemy != null ? enemy.transform.position - transform.position : velocity;
            face.y = 0f;
            if (face.sqrMagnitude > 0.05f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face.normalized), 420f * dt);

            jumpCooldown -= dt;
            bool grounded = controller.isGrounded;
            if (grounded && padFlight && verticalSpeed < 0f)
            {
                padFlight = false;
                velocity = Vector3.ClampMagnitude(velocity, speed);
                repathAt = 0f;
            }
            if (grounded && !padFlight)
            {
                var pad = JumpPad.Under(transform.position);
                if (pad != null)
                {
                    Vector3 launch = pad.LaunchVelocity(transform.position, MapInfo.Gravity);
                    verticalSpeed = launch.y;
                    flight = new Vector3(launch.x, 0f, launch.z);
                    padFlight = true;
                    grounded = false;
                    repathAt = 0f;
                    Fx.I.PadBurst(transform.position);
                    sync.JumpFxRpc(true);
                }
            }
            if (padFlight) velocity = flight;
            if (grounded)
            {
                verticalSpeed = -2f;
                if ((wantJump || stuckTime > 0.45f) && jumpCooldown <= 0f)
                {
                    verticalSpeed = tuning.jumpSpeed * hero.jumpMultiplier;
                    jumpCooldown = 0.9f;
                    rig.Jump();
                    sync.JumpFxRpc(false);
                }
            }
            else verticalSpeed -= MapInfo.Gravity * dt;

            Vector3 before = transform.position;
            controller.Move((velocity + Vector3.up * verticalSpeed) * dt);
            Vector3 moved = transform.position - before;
            moved.y = 0f;
            // Atascado contra algo: salta y luego busca otro camino
            if (wish.sqrMagnitude > 1f && moved.magnitude < speed * dt * 0.25f) stuckTime += dt;
            else stuckTime = 0f;
            if (stuckTime > 1.2f)
            {
                stuckTime = 0f;
                repathAt = 0f;
                strafeDir = -strafeDir;
            }

            rig.worldVelocity = velocity;
            rig.grounded = grounded;
            rig.aimPitch = 0f;
            if (enemy != null)
            {
                Vector3 d = enemy.Center - self.HeadPoint;
                rig.aimPitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            }

            // Tarda un poco en reaccionar, como una persona
            if (enemy != null && Time.time - seenAt > 0.45f && !carrying && Time.time > blindUntil) TickShooting(enemy, distance);
            if (!carrying && enemy != null && distance > 7f && distance < 22f && Time.time > grenadeAt) ThrowGrenade(enemy);
        }

        void ThrowGrenade(Combatant target)
        {
            grenadeAt = Time.time + Random.Range(10f, 18f);
            var t = MilkTuning.I;
            Vector3 start = transform.position + Vector3.up * 1.15f + transform.forward * 0.3f;
            Vector3 flat = target.transform.position - transform.position;
            flat.y = 0f;
            float dist = flat.magnitude;
            // Tiro a 45° que cae cerca del rival
            float v = Mathf.Sqrt(Mathf.Max(1f, dist) * MapInfo.Gravity) * 0.92f;
            Vector3 throwVelocity = (flat.normalized + Vector3.up).normalized * Mathf.Min(v, t.grenadeThrowSpeed * 1.3f);
            rig.Throw();
            var go = Instantiate(MilkArt.I.grenadePrefab, start, Random.rotation);
            go.AddComponent<GrenadeProjectile>().Launch(throwVelocity, self);
            sync.GrenadeFxRpc(start, throwVelocity, 0);
        }

        /// <summary>Adónde ir según el modo: la lechera, el frasco, el caracol rival o la botella.</summary>
        Vector3 Goal()
        {
            var map = MapInfo.I;
            var match = MilkMatch.I;
            if (match && map && hunter && !wasCarrying && match.Mode == GameMode.CaptureMilk)
            {
                foreach (var c in MilkCan.All)
                    if (c && c.team != self.team && c.Carried) {
                        var rival = Combatant.Find(c.netCarrier.Value);
                        if (rival && !rival.Dead) return rival.transform.position;
                    }
            }
            if (map != null && match != null && (!hunter || wasCarrying))
            {
                switch (match.Mode)
                {
                    case GameMode.CaptureMilk:
                        if (MilkCan.IsCarrying(self) && map.JarOf(self.team, out Vector3 jar)) return jar;
                        int free = 0;
                    MilkCan near = null, first = null;
                    float dist = 14f * 14f;
                    foreach (var can in MilkCan.All)
                    {
                        if (!can || can.team != self.team || can.Carried || can.Hidden) continue;
                        if (free == 0 || free == runnerSlot) first = can;
                        ++free;
                        float sq = (can.netPosition.Value - transform.position).sqrMagnitude;
                        if (sq < dist) { near = can; dist = sq; }
                    }
                    if (near || first) return (near ? near : first).netPosition.Value;
                    foreach (var can in MilkCan.All)
                        if (can && can.Carried && can.team == self.team) {
                            var carrier = Combatant.Find(can.netCarrier.Value);
                            if (carrier) return carrier.transform.position + Vector3.right * (runnerSlot == 0 ? -1.6f : 1.6f);
                        }
                    break;
                    case GameMode.Escort:
                        for (int i = 0; i < MilkSnail.All.Count; i++)
                        {
                            var s = MilkSnail.All[i];
                            if (s == null) continue;
                            var sc = s.GetComponent<Combatant>();
                            if (sc != null && sc.team != self.team && !sc.Dead) return s.transform.position;
                        }
                        break;
                    case GameMode.Pump:
                        if (map.pumpCenter != null)
                    {
                        float angle = runnerSlot * 2.4f + (self.team == Team.Milk ? 0f : Mathf.PI);
                        return map.pumpCenter.position + new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle)) * MilkTuning.I.pumpRadius * .48f;
                    }
                        break;
                }
            }
            var any = NearestEnemy(out _);
            if (any != null) return any.transform.position;
            return map != null ? map.center : transform.position;
        }

        int runnerSlot;
        bool wasCarrying;
        float lane;

        // El NavMesh no une los dos pisos. Subir por la placa de salida,
        // bajar por un costado de la de llegada. Nunca anular el salto.
        bool FarmRoute(ref Vector3 goal, out Vector3 move)
        {
            move = Vector3.zero;
            if (padFlight || !MilkMatch.I || MilkMatch.I.Mode != GameMode.CaptureMilk) return false;
            var pos = transform.position;
            if (Mathf.Abs(goal.z) < 32f || Mathf.Abs(goal.y) > 2f || pos.y < -2f) return false;
            float d = Mathf.Sign(goal.z);
            float along = d * pos.z;
            if (along < -23f && pos.y < 2f)
            {
                foreach (var pad in JumpPad.List)
                    if (pad && pad.target && d * pad.transform.position.z < -23f && pad.target.position.y > 6f)
                    {
                        goal = pad.transform.position;
                        break;
                    }
                return false;
            }
            if (along >= 34f || (along > 21f && Mathf.Abs(pos.x)>10f && pos.y < 2f))
            {
                if (lane != 0f) repathAt = lane = 0f;
                return false;
            }
            if (pos.y<2f && along < 21f) return false;
            if (lane == 0f)
            {
                lane = Mathf.Abs(pos.x) > .8f ? Mathf.Sign(pos.x) : ((self.NetworkObjectId & 1UL)==0 ? -1f:1f);
                repathAt = 0f;
            }
            // Carriles libres medidos entre el trampolín (x ±2.2) y cajas (x ±8).
            float x = lane * 5.1f;
            if (along < 17f && pos.y > 6f)
            {
                goal = new Vector3(x, 8f, d*20f);
                return false;
            }
            if (along < 16f) return false;
            float dx = x-pos.x;
            move = new Vector3(Mathf.Clamp(dx,-1f,1f),0f,d*(Mathf.Abs(pos.x)<3.6f ? .15f : 1f)).normalized;
            repathAt = 0f;
            return true;
        }

        Vector3 Steer(Vector3 goal, ref bool wantJump)
        {
            if (Time.time >= repathAt)
            {
                repathAt = Time.time + 0.7f;
                Vector3 dest = goal;
                cornerCount = MilkNav.Path(transform.position, dest, navPath, corners);
                partial = cornerCount == 0 || navPath.status == NavMeshPathStatus.PathPartial;
                // El objetivo está arriba y no hay camino: busca la placa de salto que más lo acerque
                if (partial && goal.y > transform.position.y + 1.5f)
                {
                    var pad = BestPad(goal);
                    if (pad != null)
                    {
                        dest = pad.transform.position;
                        cornerCount = MilkNav.Path(transform.position, dest, navPath, corners);
                        partial = false;
                    }
                }
                cornerIndex = 1;
                pathGoal = dest;
            }
            goal = pathGoal;
            Vector3 pos = transform.position;
            while (cornerIndex < cornerCount)
            {
                Vector3 c = corners[cornerIndex] - pos;
                c.y = 0f;
                if (c.magnitude > 0.7f) break;
                cornerIndex++;
            }
            Vector3 target = cornerIndex < cornerCount ? corners[cornerIndex] : goal;
            if (target.y > pos.y + 0.7f && new Vector2(target.x - pos.x, target.z - pos.z).magnitude < 2.5f) wantJump = true;
            Vector3 dir = target - pos;
            dir.y = 0f;
            if (dir.magnitude < 0.6f) return Vector3.zero;
            return dir.normalized;
        }

        /// <summary>La placa (alcanzable a pie) cuyo aterrizaje queda más cerca del objetivo.</summary>
        JumpPad BestPad(Vector3 goal)
        {
            JumpPad best = null;
            float bestScore = float.MaxValue;
            float here = (goal - transform.position).sqrMagnitude;
            var pads = JumpPad.List;
            for (int i = 0; i < pads.Count; i++)
            {
                var p = pads[i];
                if (p == null || p.target == null) continue;
                float land = (goal - p.target.position).sqrMagnitude;
                if (land >= here) continue;
                if (Mathf.Abs(p.transform.position.y - transform.position.y) > 1.5f) continue;
                float score = land + (p.transform.position - transform.position).sqrMagnitude;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        Combatant VisibleEnemy(float range, out float distance)
        {
            Combatant best = null;
            distance = range;
            Vector3 eye = self.HeadPoint;
            for (int i = 0; i < Combatant.All.Count; i++)
            {
                var c = Combatant.All[i];
                if (c == self || c.Dead || Combatant.Allies(c, self)) continue;
                float d = Vector3.Distance(c.transform.position, transform.position);
                // Prefiere a los jugadores; el caracol cuenta como si estuviera un poco más lejos
                if (c.objective) d += 6f;
                if (d >= distance) continue;
                if (Physics.Linecast(eye, c.Center, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                if (SmokeCloud.Blocks(eye, c.Center)) continue;
                distance = d;
                best = c;
            }
            return best;
        }


        float blindUntil = -10f;

        /// <summary>Un destello lo deja sin disparar unos segundos.</summary>
        public void Blind(float seconds) { blindUntil = Mathf.Max(blindUntil, Time.time + seconds); }

        void TickShooting(Combatant target, float distance)
        {
            if (distance > 45f || Time.time < nextShot) return;
            var tuning = MilkTuning.I;
            if (Physics.Linecast(self.HeadPoint, target.Center, MilkLayers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                nextShot = Time.time + 0.3f;
                return;
            }

            if (burstLeft <= 0f)
            {
                burstLeft = Random.Range(4, 8);
                nextShot = Time.time + Random.Range(0.8f, 1.5f);
                return;
            }
            burstLeft--;
            nextShot = Time.time + tuning.botShotInterval;

            Vector3 origin = self.HeadPoint;
            Vector3 dir = (target.Center - origin).normalized;
            dir = Quaternion.Euler(Random.Range(-tuning.botSpread, tuning.botSpread), Random.Range(-tuning.botSpread, tuning.botSpread), 0f) * dir;
            Vector3 end = origin + dir * 60f;

            int count = Physics.RaycastNonAlloc(origin, dir, hits, 60f, MilkLayers.ShotMask, QueryTriggerInteraction.Collide);
            float closest = float.MaxValue;
            int best = -1;
            Hitbox bestBox = null;
            for (int i = 0; i < count; i++)
            {
                Hitbox box = null;
                if (hits[i].collider.gameObject.layer == MilkLayers.HitboxLayer)
                {
                    box = hits[i].collider.GetComponent<Hitbox>();
                    if (box == null || box.owner == self || Combatant.Allies(box.owner, self)) continue;
                }
                else if (hits[i].collider.isTrigger) continue;
                if (hits[i].distance >= closest) continue;
                closest = hits[i].distance;
                best = i;
                bestBox = box;
            }

            if (best >= 0)
            {
                end = hits[best].point;
                if (bestBox != null)
                {
                    bestBox.owner.TakeDamage(new DamageInfo
                    {
                        amount = tuning.botDamage,
                        attacker = self,
                        point = end,
                        direction = dir,
                        zone = HitZone.Body,
                        kind = DamageKind.Bullet,
                        weaponIndex = (int)WeaponId.AT43,
                    });
                }
                else
                {
                    Fx.I.ImpactWorld(end, hits[best].normal);
                    sync.ImpactFxRpc(end, hits[best].normal);
                }
            }

            Transform muzzle = rig.Muzzle;
            Fx.I.MuzzleFlash(muzzle.position, muzzle.forward, 0.95f);
            Fx.I.Tracer(muzzle.position, end);
            Transform eject = rig.Eject;
            Fx.I.Casing(eject.position, eject.up * 2f + eject.right * Random.Range(0.5f, 1.3f));
            rig.Fire(1f);
            Sfx.PlayGun(WeaponId.AT43, muzzle.position, 0.8f);
            sync.ShotFxRpc(end, 0, (byte)WeaponId.AT43);
        }
    }
}
