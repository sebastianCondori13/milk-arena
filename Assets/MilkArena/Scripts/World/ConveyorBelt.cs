using System.Collections.Generic;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Cinta transportadora: si te paras encima te empuja hacia donde apuntan sus flechas.
    /// Las rayas de arriba se mueven para que se note el sentido.
    /// </summary>
    public class ConveyorBelt : MonoBehaviour
    {
        public static readonly List<ConveyorBelt> All = new List<ConveyorBelt>();

        [Tooltip("Velocidad del empuje, en metros por segundo de este juego, en dirección +Z local")]
        public float speed = 4.5f;
        public Vector3 size = new Vector3(2.2f, 0.3f, 13f);
        public Transform[] stripes;
        float offset;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public Vector3 Push => transform.forward * speed;

        /// <summary>Si los pies están sobre la cinta, cuánto empuja.</summary>
        public static Vector3 PushAt(Vector3 feet)
        {
            for (int i = 0; i < All.Count; i++)
            {
                var b = All[i];
                Vector3 local = b.transform.InverseTransformPoint(feet);
                if (Mathf.Abs(local.x) <= b.size.x * 0.5f && Mathf.Abs(local.z) <= b.size.z * 0.5f && local.y > -0.3f && local.y < b.size.y + 0.4f)
                    return b.Push;
            }
            return Vector3.zero;
        }

        void Update()
        {
            if (stripes == null || stripes.Length == 0) return;
            float step = size.z / stripes.Length;
            offset = (offset + speed * Time.deltaTime) % step;
            for (int i = 0; i < stripes.Length; i++)
            {
                if (stripes[i] == null) continue;
                float z = -size.z * 0.5f + step * (i + 0.5f) + offset;
                if (z > size.z * 0.5f) z -= size.z;
                Vector3 p = stripes[i].localPosition;
                p.z = z;
                stripes[i].localPosition = p;
            }
        }
    }
}
