using UnityEngine;

public enum ArenaHitZone { Head, Body, Legs }

/// <summary>Zona de daño serializable en escena y prefab.</summary>
public sealed class ArenaHitbox : MonoBehaviour
{
    public ArenaDummy dummy;
    public ArenaHitZone zone;
}
