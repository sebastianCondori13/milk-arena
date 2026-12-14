using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// La botella gigante de La Lechería en cada PC: la leche sube y cambia de color según quién bombea,
    /// el anillo del piso se pinta del color del equipo (rojo si están los dos) y los que bombean se mueven al ritmo.
    /// </summary>
    public class PumpBottleView : MonoBehaviour
    {
        static readonly Color MilkLiquid = new Color(0.98f, 0.96f, 0.9f);
        static readonly Color ChocoLiquid = new Color(0.45f, 0.27f, 0.17f);
        static readonly Color RingIdle = new Color(1f, 0.85f, 0.3f, 0.75f);
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        float shownFill;
        Color shownColor = MilkLiquid;
        MaterialPropertyBlock block;

        void Update()
        {
            var map = MapInfo.I;
            var match = MilkMatch.I;
            if (map == null || map.pumpCenter == null) return;
            float dt = Time.deltaTime;

            float fill = match != null ? match.pumpFill.Value : 0f;
            byte team = match != null ? match.pumpTeam.Value : MilkMatch.NoTeam;
            byte state = match != null ? match.pumpState.Value : MilkMatch.PumpIdle;

            // Nivel de la leche, suave
            shownFill = Mathf.MoveTowards(shownFill, fill, dt * 0.8f);
            if (map.pumpLiquid != null)
            {
                Vector3 s = map.pumpLiquid.localScale;
                s.y = Mathf.Lerp(0.02f, 1f, shownFill);
                map.pumpLiquid.localScale = s;
                map.pumpLiquid.gameObject.SetActive(shownFill > 0.01f);
            }
            Color want = team == (byte)Team.Choco ? ChocoLiquid : MilkLiquid;
            shownColor = Color.Lerp(shownColor, want, 1f - Mathf.Exp(-dt * 6f));
            if (map.pumpLiquidRenderer != null)
            {
                if (block == null) block = new MaterialPropertyBlock();
                map.pumpLiquidRenderer.GetPropertyBlock(block);
                block.SetColor(BaseColorId, shownColor);
                map.pumpLiquidRenderer.SetPropertyBlock(block);
            }

            // Anillo de la zona de bombeo
            if (Fx.I != null)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.03f;
                Color ring = state == MilkMatch.PumpContested ? new Color(1f, 0.3f, 0.25f, 0.6f + 0.3f * Mathf.Sin(Time.time * 12f))
                    : state == MilkMatch.PumpMilk ? new Color(1f, 0.98f, 0.92f, 0.85f)
                    : state == MilkMatch.PumpChoco ? new Color(0.55f, 0.33f, 0.2f, 0.85f)
                    : RingIdle;
                Fx.I.Ground(map.pumpCenter.position + Vector3.up * 0.02f, Vector3.up, MilkTuning.I.pumpRadius * 2f * pulse, Fx.Cell.Ring, ring);
            }

            // Los que están en la zona "bombean": se mueven al ritmo
            float r2 = MilkTuning.I.pumpRadius * MilkTuning.I.pumpRadius;
            Vector3 c = map.pumpCenter.position;
            foreach (var who in Combatant.All)
            {
                if (who.rig == null) continue;
                Vector3 d = who.transform.position - c;
                bool inside = !who.Dead && !who.objective && Mathf.Abs(d.y) < 3f && new Vector2(d.x, d.z).sqrMagnitude <= r2;
                who.rig.pumping = inside && state != MilkMatch.PumpContested && state != MilkMatch.PumpIdle;
            }
        }
    }
}
