using TMPro;
using UnityEngine;

namespace MilkArena
{
    /// <summary>Referencias a todo el arte. Lo llena el constructor del Editor (menú Milk Arena).</summary>
    public class MilkArt : ScriptableObject
    {
        static MilkArt instance;
        public static MilkArt I
        {
            get
            {
                if (instance == null) instance = Resources.Load<MilkArt>("MilkArt");
                return instance;
            }
        }

        [Header("Red")]
        public GameObject playerPrefab;
        public GameObject botPrefab;
        public GameObject canPrefab;
        public GameObject matchPrefab;
        public GameObject snailPrefab;

        [Header("Equipos")]
        public Material[] milkSkin;
        public Material[] chocoSkin;
        public Material canMilkMaterial;
        public Material canChocoMaterial;
        [Tooltip("Concha y caja del caracol: m_shell, m_shell_dark, m_cargo, m_cargo_dark")]
        public Material[] snailMilk;
        public Material[] snailChoco;

        [Header("Efectos")]
        public Material fxMaterial;
        public Mesh casingMesh;
        public Material[] casingMaterials;
        public Mesh bulletMesh;
        public Material[] bulletMaterials;
        public Mesh rifleMagMesh;
        public Material[] rifleMagMaterials;
        public Mesh shellMesh;
        public Material[] shellMaterials;
        public GameObject grenadePrefab;

        [Header("Ropa v2 (Rodin): W_<parte>_<pieza> de Wear.fbx, ya puesta en su lugar sobre el osito")]
        public string[] wearNames;
        public Mesh[] wearMeshes;
        public Material[] wearMaterials;
        public Sprite[] wearIcons;
        public Mesh planetMesh;
        public Material planetMaterial;

        [Header("Fuentes")]
        public TMP_FontAsset fontBold;
        public TMP_FontAsset fontPlain;
        public Material fontBoldOutline;
        public Material fontPlainOutline;

        [Header("HUD")]
        public Sprite panel;
        public Sprite circle;
        public Sprite ring;
        public Sprite line;
        public Sprite jarGlass;
        public Sprite jarFill;
        public Sprite faceNormal;
        public Sprite faceHurt;
        public Sprite faceDead;
        public Sprite door;
        public Sprite skull;
        public Sprite splatCream;
        public Sprite splatDark;
        public Sprite hitX;
        public Sprite classDiamond;
        public Sprite tagIcon;
        public Sprite rollIcon;
        public Sprite iconRifle;
        public Sprite iconRevolver;
        public Sprite iconShotgun;
        [Tooltip("Íconos de las armas nuevas, en el orden de WeaponId desde M4")]
        public Sprite[] iconExtraGuns;

        [Tooltip("Íconos de las secundarias con modelo propio: Gotero, Chispa, Mantequera, Cucharón")]
        public Sprite[] iconSecondaries;
        [Tooltip("Ícono de cada granada, en el orden de GrenadeKind (vacío = la normal)")]
        public Sprite[] iconGrenades;

        /// <summary>Ícono de cada granada (si no tiene uno propio, la normal).</summary>
        public Sprite GrenadeIcon(GrenadeKind k)
        {
            int i = (int)k;
            return iconGrenades != null && i < iconGrenades.Length && iconGrenades[i] != null ? iconGrenades[i] : iconGrenade;
        }

        /// <summary>¿La granada tiene dibujo propio? (si no, se pinta la normal del color del tipo)</summary>
        public bool GrenadeHasIcon(GrenadeKind k) => k != GrenadeKind.Normal && GrenadeIcon(k) != iconGrenade;

        /// <summary>Ícono de cualquier arma.</summary>
        public Sprite GunIcon(WeaponId id)
        {
            if (id == WeaponId.SB18) return iconShotgun;
            int si = (int)id - (int)WeaponId.Gotero;
            if (si >= 0 && si < 4 && iconSecondaries != null && si < iconSecondaries.Length && iconSecondaries[si] != null) return iconSecondaries[si];
            if (id == WeaponId.Revolver || MilkCatalog.IsSecondary(id)) return iconRevolver;
            int i = MilkCatalog.ExtraIndex(id);
            if (i >= 0 && iconExtraGuns != null && i < iconExtraGuns.Length && iconExtraGuns[i] != null) return iconExtraGuns[i];
            return iconRifle;
        }
        public Sprite iconHeal;
        public Sprite iconBodyAlly;
        public Sprite iconBodyEnemy;
        public Sprite iconSnail;
        [Tooltip("Retrato de cada héroe, en el orden de HeroId")]
        public Sprite[] heroIcons;

        [System.NonSerialized] Sprite[] portraits, cocoa;
        public Sprite[] Portraits => LoadPortraits(ref portraits, "");
        public Sprite[] CocoaPortraits => LoadPortraits(ref cocoa, "Choco_");
        Sprite[] LoadPortraits(ref Sprite[] set, string prefix)
        {
            if (set != null && set.Length>0 && set[0]) return set;
            var next = new Sprite[MilkCatalog.Heroes.Length];
            for (int i=0;i<next.Length;i++)
            {
                string key = prefix + MilkCatalog.Heroes[i];
                var tex = Resources.Load<Texture2D>("BearPortraits/" + key);
                if (!tex)
                {
                    if (prefix.Length > 0) return Portraits;
                    if (heroIcons!=null && i<heroIcons.Length) next[i] = heroIcons[i];
                    continue;
                }
                next[i] = Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
                next[i].name = "Osito " + key;
            }
            return set=next;
        }
        [Tooltip("Foto de cada mapa, en el orden de MilkCatalog.Maps")]
        public Sprite[] mapThumbs;
        public Sprite iconGrenade;
        public Sprite iconMortar;
        public Sprite iconBullet;
        public Sprite iconJump;
        public Sprite pinLight;
        public Sprite pinDark;
        public Sprite canWhite;
        public Sprite canBrown;
        public Sprite cartMilk;
        public Sprite cartChoco;
        public Sprite messageBar;
    }
}
