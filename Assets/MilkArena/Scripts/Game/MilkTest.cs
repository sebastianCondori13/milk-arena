#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Solo para el Editor. Conduce al personaje sin teclado y congela el tiempo unos cuadros después,
    /// para poder revisar con capturas efectos que duran centésimas de segundo.
    /// </summary>
    public class MilkTest : MonoBehaviour
    {
        static MilkTest instance;

        static MilkTest I
        {
            get
            {
                if (instance == null) instance = new GameObject("Prueba automática").AddComponent<MilkTest>();
                return instance;
            }
        }

        /// <summary>Pone la ventana Game en 16:9 para que las capturas no salgan deformadas.</summary>
        public static string SetGameViewAspect(string label = "16:9")
        {
            var asm = typeof(Editor).Assembly;
            var gvType = asm.GetType("UnityEditor.GameView");
            var gv = EditorWindow.GetWindow(gvType);
            var sizesType = asm.GetType("UnityEditor.GameViewSizes");
            var single = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var inst = single.GetProperty("instance").GetValue(null);
            var group = sizesType.GetProperty("currentGroup").GetValue(inst);
            var texts = (string[])group.GetType().GetMethod("GetDisplayTexts").Invoke(group, null);
            int index = Array.FindIndex(texts, t => t.StartsWith(label));
            if (index < 0) return "no encontrado: " + string.Join(",", texts);
            gvType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(gv, index);
            gv.Repaint();
            return texts[index];
        }

        static Combatant FirstBot()
        {
            foreach (var c in Combatant.All)
                if (c.GetComponent<DummyBot>() != null) return c;
            return null;
        }

        public static void Resume()
        {
            Time.timeScale = 1f;
            MilkInput.TestFrame = default;
        }

        /// <summary>Mantiene una entrada durante varios cuadros y congela el tiempo.</summary>
        public static void Hold(InputFrame frame, int frames, bool freeze = true)
        {
            Time.timeScale = 1f;
            I.StartCoroutine(I.HoldRoutine(frame, frames, freeze));
        }

        IEnumerator HoldRoutine(InputFrame frame, int frames, bool freeze)
        {
            MilkInput.TestMode = true;
            MilkInput.TestFrame = frame;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                frame.reloadDown = false;
                frame.jumpDown = false;
                frame.abilityDown = false;
                frame.grenadeDown = false;
                frame.swapDown = false;
                frame.weapon1Down = false;
                frame.weapon2Down = false;
                MilkInput.TestFrame = frame;
            }
            if (freeze)
            {
                MilkInput.TestFrame = default;
                Time.timeScale = 0f;
            }
        }

        public static void Fire(int frames) => Hold(new InputFrame { fire = true }, frames);
        public static void Roll(int frames) => Hold(new InputFrame { abilityDown = true, abilityHeld = true, move = Vector2.up }, frames);
        public static void Grenade(int frames) => Hold(new InputFrame { grenadeDown = true }, frames);
        public static void Move(Vector2 dir, int frames) => Hold(new InputFrame { move = dir }, frames);
        public static void Jump(int frames) => Hold(new InputFrame { jumpDown = true, move = Vector2.up }, frames);
        public static void Reload(int frames) => Hold(new InputFrame { reloadDown = true }, frames);
        public static void MortarAim(int frames) => Hold(new InputFrame { abilityHeld = true }, frames);

        /// <summary>Mata al muñeco o lo daña, para ver la muerte sin depender de la puntería.</summary>
        public static void HitDummy(float amount, int freezeAfter)
        {
            Time.timeScale = 1f;
            MilkInput.TestMode = true;
            var c = FirstBot();
            c.TakeDamage(new DamageInfo
            {
                amount = amount,
                attacker = MilkGame.Player.Combatant,
                point = c.Center,
                direction = (c.Center - MilkGame.Player.transform.position).normalized,
                zone = HitZone.Body,
                kind = DamageKind.Bullet,
            });
            Hold(default, freezeAfter);
        }

        /// <summary>Golpea al jugador desde un punto, para ver flecha, salpicaduras y cara de dolor.</summary>
        public static void HurtPlayer(float amount, int freezeAfter)
        {
            Time.timeScale = 1f;
            MilkInput.TestMode = true;
            var c = MilkGame.Player.Combatant;
            var d = FirstBot();
            c.TakeDamage(new DamageInfo
            {
                amount = amount,
                attacker = d,
                point = c.Center,
                direction = (c.Center - d.Center).normalized,
                zone = HitZone.Body,
                kind = DamageKind.Bullet,
            });
            Hold(default, freezeAfter);
        }

        public static void Explode(Vector3 pos, float radius, int freezeAfter)
        {
            Time.timeScale = 1f;
            MilkInput.TestMode = true;
            Fx.I.Explosion(pos, radius);
            Hold(default, freezeAfter);
        }
    }
}
#endif
