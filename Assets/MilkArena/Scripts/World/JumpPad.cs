using System.Collections.Generic;
using UnityEngine;

namespace MilkArena
{
    /// <summary>Placa amarilla de salto: lanza al personaje en un arco hasta un punto del mapa.</summary>
    public class JumpPad : MonoBehaviour
    {
        static readonly List<JumpPad> All = new List<JumpPad>();
        public static IReadOnlyList<JumpPad> List => All;

        public Transform target;
        public float apexAbove = 3.2f;
        public Vector2 halfSize = new Vector2(2.2f, 1.7f);

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public static JumpPad Under(Vector3 feet)
        {
            for (int i = 0; i < All.Count; i++)
            {
                var pad = All[i];
                Vector3 local = pad.transform.InverseTransformPoint(feet);
                if (Mathf.Abs(local.x) <= pad.halfSize.x && Mathf.Abs(local.z) <= pad.halfSize.y && local.y > -0.4f && local.y < 0.8f)
                    return pad;
            }
            return null;
        }

        public Vector3 LaunchVelocity(Vector3 from, float gravity)
        {
            Vector3 to = target != null ? target.position : from + transform.forward * 12f;
            float apex = Mathf.Max(from.y, to.y) + apexAbove;
            float vy = Mathf.Sqrt(2f * gravity * (apex - from.y));
            float timeUp = vy / gravity;
            float timeDown = Mathf.Sqrt(2f * (apex - to.y) / gravity);
            float total = timeUp + timeDown;
            Vector3 flat = to - from;
            flat.y = 0f;
            Vector3 v = flat / total;
            v.y = vy;
            return v;
        }
    }
}
