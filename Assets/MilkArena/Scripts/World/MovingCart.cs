using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace MilkArena
{
    /// <summary>
    /// Carrito de leche que va y viene por su riel: una cobertura que se mueve.
    /// Su posición sale del reloj compartido de la partida, así está en el mismo lugar en todas las PC sin mandar nada por red.
    /// </summary>
    public class MovingCart : MonoBehaviour
    {
        public static readonly List<MovingCart> All = new List<MovingCart>();

        public Vector3 from;
        public Vector3 to;
        [Tooltip("Metros por segundo de este juego")]
        public float speed = 2.4f;
        [Tooltip("Desfase para que los carritos no vayan iguales")]
        public float phase;
        [Tooltip("Segundos que se queda quieto en cada punta")]
        public float pause = 1.2f;

        Collider body;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Awake()
        {
            body = GetComponentInChildren<Collider>();
        }

        public Collider Body => body;

        static double SharedTime()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening) return nm.ServerTime.Time;
            return Time.timeAsDouble;
        }

        void Update()
        {
            float length = Vector3.Distance(from, to);
            if (length < 0.01f) return;
            float travel = length / Mathf.Max(0.1f, speed);
            float cycle = (travel + pause) * 2f;
            float t = (float)((SharedTime() + phase * cycle) % cycle);
            float k;
            if (t < travel) k = t / travel;
            else if (t < travel + pause) k = 1f;
            else if (t < travel * 2f + pause) k = 1f - (t - travel - pause) / travel;
            else k = 0f;
            // Arranca y frena suave
            k = k * k * (3f - 2f * k);
            transform.position = Vector3.Lerp(from, to, k);
        }

        /// <summary>Si el carrito se le metió encima al jugador, lo empuja hacia afuera.</summary>
        public static Vector3 Depenetrate(CharacterController controller)
        {
            Vector3 total = Vector3.zero;
            for (int i = 0; i < All.Count; i++)
            {
                var cart = All[i];
                if (cart.body == null || !cart.body.enabled) continue;
                if (Physics.ComputePenetration(controller, controller.transform.position, controller.transform.rotation,
                        cart.body, cart.body.transform.position, cart.body.transform.rotation, out Vector3 dir, out float dist))
                {
                    dir.y = 0f;
                    total += dir.normalized * (dist + 0.02f);
                }
            }
            return total;
        }
    }
}
