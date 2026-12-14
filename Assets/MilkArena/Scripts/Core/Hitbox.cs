using UnityEngine;

namespace MilkArena
{
    /// <summary>Zona de impacto. El colisionador es un trigger para no molestar al movimiento.</summary>
    public class Hitbox : MonoBehaviour
    {
        public Combatant owner;
        public HitZone zone;
    }
}
