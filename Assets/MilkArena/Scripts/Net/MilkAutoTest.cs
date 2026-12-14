using System;
using System.Collections;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Prueba sin manos para verificar el multijugador con dos ejecutables en la misma PC.
    /// Solo se activa con argumentos de línea de comandos; en un juego normal no hace nada:
    ///   MilkArena.exe -milkhost -milkname Ana
    ///   MilkArena.exe -milkjoin 127.0.0.1 -milkname Beto -milkbot
    /// </summary>
    public class MilkAutoTest : MonoBehaviour
    {
        static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (args[i] == name) return i + 1 < args.Length ? args[i + 1] : "";
            return null;
        }

        void Start()
        {
            string host = Arg("-milkhost");
            string join = Arg("-milkjoin");
            if (Arg("-milkpractice") == null && Arg("-milkrelayhost") == null && Arg("-milkrelayjoin") == null && Arg("-milkpublicjoin") == null && host == null && join == null) return;
            MilkInput.TestMode = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            StartCoroutine(Run(host, join));
        }

        IEnumerator Run(string host, string join)
        {
            yield return null;
            yield return null;
            string playerName = Arg("-milkname") ?? "Test";
            // Las pruebas no piden cuenta: todo desbloqueado y nada se guarda
            if (!MilkAccount.TestUnlockAll) MilkAccount.StartTest(playerName);
            // Mapa, héroe y arma de la prueba: -milkmap 1 -milkhero 1 -milkweapon 2
            if (int.TryParse(Arg("-milkmap"), out int map)) MilkLoadout.SetTestMap(map);
            if (int.TryParse(Arg("-milkhero"), out int hero)) MilkLoadout.Hero = (HeroId)hero;
            if (int.TryParse(Arg("-milkweapon"), out int weapon)) MilkLoadout.Primary = (WeaponId)weapon;

            // Sala pública: -milkpublic hace pública la sala que crea -milkrelayhost; -milkpublicjoin busca en la lista y entra a la primera
            if (Arg("-milkpublic") != null) MilkRooms.TestPublic = true;
            else if (Arg("-milkrelayhost") != null) MilkRooms.TestPublic = false;

            if (Arg("-milkpublicjoin") != null)
            {
                string code = null;
                for (int attempt = 0; attempt < 10 && code == null; attempt++)
                {
                    var query = MilkRooms.I.Query();
                    while (!query.IsCompleted) yield return null;
                    if (query.IsFaulted) Debug.Log("[PRUEBA] " + playerName + " error al buscar salas: " + query.Exception.GetBaseException().Message);
                    else
                    {
                        Debug.Log("[PRUEBA] " + playerName + " salas públicas=" + query.Result.Count + (query.Result.Count > 0 ? " primera=" + query.Result[0].name + " " + query.Result[0].players + "/" + query.Result[0].max + " mapa=" + query.Result[0].map : ""));
                        if (query.Result.Count > 0) code = query.Result[0].code;
                    }
                    if (code == null) yield return new WaitForSecondsRealtime(5f);
                }
                if (code == null) yield break;
                MilkNetwork.I.StartRelayClient(playerName, code);
            }
            else if (Arg("-milkpractice") != null) MilkNetwork.I.StartPractice(playerName);
            else if (Arg("-milkrelayhost") != null) MilkNetwork.I.StartRelayHost(playerName);
            else if (Arg("-milkrelayjoin") != null) MilkNetwork.I.StartRelayClient(playerName, Arg("-milkrelayjoin"));
            else if (host != null) MilkNetwork.I.StartIpHost(playerName);
            else MilkNetwork.I.StartIpClient(playerName, join);

            float waited = 0f;
            while (MilkGame.Player == null && waited < 20f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            Debug.Log("[PRUEBA] " + playerName + " conectado=" + (MilkGame.Player != null) + " tras " + waited.ToString("0.0") + "s codigo=" + MilkNetwork.I.JoinCode);
            if (MilkGame.Player == null) yield break;

            MilkInput.TestMode = true;
            bool drive = Arg("-milkbot") != null;
            float leaveAt = float.TryParse(Arg("-milkleaveat"), out float seconds) ? seconds : -1f;

            bool call = Arg("-milkcall") != null;
            float t = 0f;
            while (MilkGame.Player != null)
            {
                t += Time.deltaTime;
                if (leaveAt > 0f && t >= leaveAt)
                {
                    Debug.Log("[PRUEBA] " + playerName + " sale al menú");
                    MilkGame.Instance.LeaveMatch();
                    yield break;
                }
                if (drive && !MilkGame.Player.Combatant.Dead) StayNearEnemy();
                if (drive) Drive(t);
                if (call && t > 6f) { call = false; MilkGame.Player.Combatant.CallForHelp(); }
                if (Mathf.FloorToInt(t) != Mathf.FloorToInt(t - Time.deltaTime) && Mathf.FloorToInt(t) % 2 == 0) Report(playerName);
                yield return null;
            }
        }

        // Para probar el daño por red: si el rival está lejos, aparece a unos metros de él
        void StayNearEnemy()
        {
            var me = MilkGame.Player;
            foreach (var c in Combatant.All)
            {
                if (c.team == me.Combatant.team || c.Dead) continue;
                if ((c.transform.position - me.transform.position).sqrMagnitude > 18f * 18f)
                    me.TeleportTo(c.transform.position + new Vector3(0f, 0.1f, 8f), 180f);
                return;
            }
        }

        // Camina hacia el rival más cercano, le apunta y dispara
        void Drive(float t)
        {
            var me = MilkGame.Player;
            var frame = new InputFrame();
            Combatant enemy = null;
            float best = float.MaxValue;
            foreach (var c in Combatant.All)
            {
                if (c.team == me.Combatant.team || c.Dead) continue;
                float d = (c.transform.position - me.transform.position).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    enemy = c;
                }
            }
            if (enemy != null)
            {
                Vector3 to = enemy.Center - (me.transform.position + Vector3.up * me.cam.Height);
                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                me.Yaw = Mathf.MoveTowardsAngle(me.Yaw, yaw, 300f * Time.deltaTime);
                me.Pitch = Mathf.MoveTowards(me.Pitch, pitch, 200f * Time.deltaTime);
                frame.move = Mathf.Sin(t * 1.6f) > 0f ? Vector2.right * 0.5f : Vector2.left * 0.5f;
                frame.fire = Mathf.Sin(t * 1.3f) > -0.2f;
            }
            MilkInput.TestFrame = frame;
        }

        void Report(string playerName)
        {
            var me = MilkGame.Player;
            if (me == null) return;
            string others = "";
            foreach (var c in Combatant.All)
            {
                if (c == me.Combatant) continue;
                others += " | " + c.displayName + " eq" + (int)c.team + " vida=" + c.Hp.ToString("0") + " pos=" + c.transform.position.ToString("F1");
            }
            var match = MilkMatch.I;
            string score = match != null ? " marcador=" + match.milkScore.Value + "-" + match.chocoScore.Value + " tiempo=" + match.timeLeft.Value.ToString("0") : " sin partida";
            string mode = match != null ? " mapa=" + MilkGame.LoadedMap + " modo=" + match.Mode : "";
            Debug.Log("[PRUEBA] " + playerName + " " + me.Combatant.Hero + "/" + me.Weapons.Primary + " eq" + (int)me.Combatant.team + " vida=" + me.Combatant.Hp.ToString("0") + " pos=" + me.transform.position.ToString("F1") + " balas=" + me.Weapons.Ammo(0) + mode + score + " latas=" + MilkCan.All.Count + " caracoles=" + MilkSnail.All.Count + others + " fps=" + (1f / Time.smoothDeltaTime).ToString("0") + " calidad=" + MilkQuality.Level);
        }
    }
}
