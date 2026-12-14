using System.Collections.Generic;
using UnityEngine;

namespace MilkArena
{
    public enum WearSlot : byte { Face, Body, Back, Hat, Hair }

    /// <summary>
    /// Ropa y adornos (como el casillero del original: cara, cuerpo, espalda, casco y peluca).
    /// Ropa v2: casi todas las piezas son modelos de Rodin ya ajustados al héroe (Wear.fbx, Tools/blender/wear_parts.py).
    /// Las que no tienen modelo se arman con formas simples. El osito mira hacia +z y la cabeza termina en y = 1,32.
    /// </summary>
    public static class MilkWear
    {
        public const int Slots = 5;
        const int Bits = 5;

        public struct Item
        {
            public string name;
            public string description;
            public int gold;
            public int gems;
        }

        public static readonly string[] SlotNames = { "Cara", "Cuerpo", "Espalda", "Casco", "Peluca" };
        public static readonly string[] SlotIcons = { "eye", "shield", "rocket", "crown", "star" };

        static Item I(string name, string description, int gold, int gems = 0) => new Item { name = name, description = description, gold = gold, gems = gems };

        /// <summary>El 0 de cada parte es "nada puesto".</summary>
        public static readonly Item[][] Items =
        {
            new[]
            {
                I("Nada", "Sin nada en la cara.", 0),
                I("Lentes redondos", "Para el oso que lee las etiquetas de la leche.", 300),
                I("Lentes de aviador", "Siempre con estilo, aunque sea de noche en la Luna.", 500),
                I("Antifaz", "Nadie sabrá quién se tomó la última leche.", 600),
                I("Bigote", "Un bigote de manubrio muy elegante.", 400),
                I("Parche pirata", "Un ojo para apuntar, otro para soñar.", 700),
                I("Lentes de corazón", "Para mirar la leche con amor.", 0, 25),
                I("Gafas espaciales", "Celestes y brillantes, para la Base Lunar.", 0, 40),
            },
            new[]
            {
                I("Nada", "Sin nada en el cuerpo.", 0),
                I("Bufanda", "Tejida a mano, calientita para el Bosque nocturno.", 400),
                I("Corbatín", "Rojo con lunares, para ir a la batalla bien vestido.", 350),
                I("Collar de perlas", "Perlas de leche condensada.", 0, 30),
                I("Pañuelo", "Pañuelo de vaquero lechero.", 450),
                I("Medalla de oro", "Con su estrella, por ser el mejor repartidor de leche.", 0, 50),
                I("Cinturón", "Con una hebilla dorada enorme.", 600),
            },
            new[]
            {
                I("Nada", "Sin nada en la espalda.", 0),
                I("Mochila", "Para llevar galletas de reserva.", 500),
                I("Capa", "Una capa roja de héroe de verdad.", 900),
                I("Alas de ángel", "Livianas como la espuma de la leche.", 0, 60),
                I("Mochila cohete", "Dos cohetes de juguete. No vuela, pero impresiona.", 1200),
                I("Tortuga", "Una tortuga amiga que viaja en tu espalda.", 800),
                I("Bandera", "Una bandera para que te sigan.", 700),
            },
            new[]
            {
                I("Nada", "Solo el casco de tu héroe.", 0),
                I("Corona", "Para el rey o la reina de la arena.", 0, 80),
                I("Gorro de chef", "El chef de los batidos.", 600),
                I("Sombrero de copa", "Muy elegante, con cinta roja.", 900),
                I("Antenas", "Para escuchar a los rivales desde lejos.", 500),
                I("Aureola", "Un anillo dorado que flota sobre tu cabeza.", 0, 60),
                I("Gorro de fiesta", "Toda partida es una fiesta.", 400),
                I("Cuernos", "Cuernos de vikingo lechero.", 800),
                I("Flor", "Una margarita al costado, muy tierna.", 300),
                I("Sombrero vaquero", "Con su estrella de sheriff de la granja.", 1000),
                I("Gorro con hélice", "De colores y con hélice. No vuela (todavía).", 0, 45),
            },
            new[]
            {
                I("Nada", "Sin peluca.", 0),
                I("Mechón", "Un mechón rebelde que se mueve solo.", 250),
                I("Coletas", "Dos coletas rubias con moños rosados.", 450),
                I("Cresta punk", "Cresta rosada, bien parada.", 700),
                I("Trenza", "Una trenza dorada que cuelga atrás.", 600),
                I("Afro", "Un afro de chocolate enorme.", 0, 35),
            },
        };

        public static int Pick(uint wear, WearSlot slot)
        {
            int item = Mathf.Clamp((int)((wear >> ((int)slot * Bits)) & 31u), 0, Items[(int)slot].Length - 1);
            return Retired(slot, item) ? 0 : item;
        }

        /// <summary>
        /// v3.7: prendas retiradas con el osito nuevo (la bufanda se cruzaba con el arma y las manos, las coletas
        /// le envolvían la cabeza). No se venden ni se ponen; quien las tenía puestas queda sin esa parte.
        /// </summary>
        public static bool Retired(WearSlot slot, int item) => (slot == WearSlot.Body && item == 1) || (slot == WearSlot.Hair && item == 2);

        public static uint With(uint wear, WearSlot slot, int item)
        {
            int shift = (int)slot * Bits;
            wear &= ~(31u << shift);
            return wear | ((uint)Mathf.Clamp(item, 0, 31) << shift);
        }

        /// <summary>Código guardado en el perfil: parte × 32 + pieza.</summary>
        public static int Code(WearSlot slot, int item) => (int)slot * 32 + item;

        /// <summary>Ropa al azar para los bots (a veces nada).</summary>
        public static uint Random(int seed)
        {
            var rnd = new System.Random(seed);
            uint w = 0;
            for (int s = 0; s < Slots; s++)
                if (rnd.NextDouble() < 0.45)
                {
                    int item = rnd.Next(1, Items[s].Length);
                    if (!Retired((WearSlot)s, item)) w = With(w, (WearSlot)s, item);
                }
            return w;
        }

        // ------------------------------------------------------------ armar la ropa sobre el osito

        static readonly Dictionary<Color32, Material> materials = new Dictionary<Color32, Material>();

        public static Material Material(Color c) => Mat(c);

        static Material Mat(Color c)
        {
            Color32 key = c;
            if (materials.TryGetValue(key, out var m) && m != null) return m;
            var art = MilkArt.I;
            Material template = art != null && art.milkSkin != null && art.milkSkin.Length > 0 ? art.milkSkin[0] : null;
            m = template != null ? new Material(template) : new Material(Shader.Find("MilkArena/Toon"));
            m.name = "Ropa " + ColorUtility.ToHtmlStringRGB(c);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Texture2D.whiteTexture);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Pattern")) m.SetFloat("_Pattern", 0f);
            if (m.HasProperty("_Alpha")) m.SetFloat("_Alpha", 1f);
            materials[key] = m;
            return m;
        }

        static Color H(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out Color c) ? c : Color.magenta;

        static Transform root;
        static int layer;

        static Transform P(PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            var col = go.GetComponent<Collider>();
            if (col != null) { if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col); }
            go.layer = layer;
            var t = go.transform;
            t.SetParent(root, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(euler);
            t.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Mat(color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return t;
        }

        static Transform S(Vector3 pos, Vector3 scale, Color c, Vector3 euler = default) => P(PrimitiveType.Sphere, pos, scale, euler, c);
        static Transform C(Vector3 pos, Vector3 scale, Color c, Vector3 euler = default) => P(PrimitiveType.Cube, pos, scale, euler, c);
        static Transform Y(Vector3 pos, Vector3 scale, Color c, Vector3 euler = default) => P(PrimitiveType.Cylinder, pos, scale, euler, c);

        static readonly Vector3[] PrimitiveShift =
        {
            new Vector3(0f, -0.065f, -0.03f), new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0f, 0f), new Vector3(0f, -0.28f, 0f), new Vector3(0f, -0.2f, 0f),
        };

        /// <summary>Viste al osito con la ropa empaquetada. Va colgada del cuerpo, así se estira y se aplasta con él.</summary>
        public static void Apply(ChibiRig rig, uint wear)
        {
            if (rig == null || rig.body == null) return;
            foreach (var holder in Holders(rig))
            {
                var old = holder.Find("Ropa");
                if (old == null) continue;
                old.gameObject.SetActive(false);
                if (Application.isPlaying) Object.Destroy(old.gameObject); else Object.DestroyImmediate(old.gameObject);
                old.name = "Ropa vieja";
            }
            rig.SetHeadCovered(Pick(wear, WearSlot.Hat) > 0 || Pick(wear, WearSlot.Hair) > 0);
            if (wear == 0u) { rig.RefreshRenderers(); return; }
            root = new GameObject("Ropa").transform;
            layer = rig.gameObject.layer;
            root.gameObject.layer = layer;
            root.SetParent(rig.body, false);
            root.localPosition = -rig.BodyHome;
            var ropa = root;
            for (int s = 0; s < Slots; s++)
            {
                int item = Pick(wear, (WearSlot)s);
                if (item <= 0) continue;
                // Cada parte cuelga de su propio punto, así se acomoda a la cabeza y al cuerpo de cada héroe
                root = new GameObject("Parte " + SlotNames[s]).transform;
                root.gameObject.layer = layer;
                root.SetParent(rig.headAnchor != null ? Container(rig, s) : ropa, false);
                if (rig.Tailor(root,(WearSlot)s,item)) continue;
                if (!BuildModel((WearSlot)s, item))
                {
                    Build((WearSlot)s, item);
                    // Las prendas de formas simples se hicieron para el osito viejo (ojos a 0.93, cabeza a 1.4):
                    // se mueven al osito clásico v3.6 (ojos a 0.865, coronilla a 1.12, cuello a 0.72)
                    foreach (Transform c in root) c.localPosition += PrimitiveShift[s];
                }
            }
            root = null;
            Refit(rig);
            rig.RefreshRenderers();
        }

        /// <summary>
        /// Acomoda la ropa puesta al héroe del osito: la ropa se ajustó sobre el Asalto y cada parte se corre y
        /// se escala desde su punto de apoyo (ojos, pecho, espalda o tope del casco) al mismo punto del héroe.
        /// </summary>
        /// <summary>Puntos de apoyo en el osito v3.7 (cara, cuello, espalda, coronilla, coronilla), medidos en el modelo.</summary>
        public static Vector3[] BearAnchor =
        {
            new Vector3(0f, 0.85f, 0.31f), new Vector3(0f, 0.585f, 0.235f), new Vector3(0f, 0.44f, -0.275f), new Vector3(0f, 1.125f, -0.01f), new Vector3(0f, 1.125f, -0.01f),
        };
        public static float[] BearScale = { 0.95f, 0.74f, 0.74f, 0.95f, 0.9f };

        /// <summary>De dónde cuelga la ropa: del cuerpo (osito viejo) o de la cabeza y el pecho del esqueleto (v3.7).</summary>
        static Transform[] Holders(ChibiRig rig) => rig.headAnchor != null ? new[] { rig.headAnchor, rig.chestAnchor, rig.body } : new[] { rig.body };

        static bool OnHead(int slot) => slot == (int)WearSlot.Face || slot == (int)WearSlot.Hat || slot == (int)WearSlot.Hair;

        /// <summary>Caja "Ropa" dentro del ancla de la cabeza o del pecho (se crea la primera vez).</summary>
        static Transform Container(ChibiRig rig, int slot)
        {
            Transform anchor = OnHead(slot) ? rig.headAnchor : rig.chestAnchor;
            var c = anchor.Find("Ropa");
            if (c == null)
            {
                c = new GameObject("Ropa").transform;
                c.gameObject.layer = anchor.gameObject.layer;
                c.SetParent(anchor, false);
            }
            return c;
        }

        public static void Refit(ChibiRig rig)
        {
            if (rig == null || rig.body == null) return;
            int h = Mathf.Clamp((int)rig.Hero, 0, MilkWearFit.Scale.GetLength(0) - 1);
            for (int s = 0; s < Slots; s++)
            {
                Transform part = null;
                foreach (var holder in Holders(rig))
                {
                    var ropa = holder.Find("Ropa");
                    if (ropa != null && (part = ropa.Find("Parte " + SlotNames[s])) != null) break;
                }
                if (part == null || part.Find("Capa ajustada") != null) continue;
                if (rig.HasBear)
                {
                    // Osito v3.7: más angosto y con el cuello más abajo; cada parte se corre a su punto en el modelo nuevo
                    float kb = BearScale[s];
                    part.localScale = Vector3.one * kb;
                    part.localPosition = BearAnchor[s] - MilkWearFit.Anchor[0, s] * kb;
                    continue;
                }
                float k = MilkWearFit.Scale[h, s];
                part.localScale = Vector3.one * k;
                part.localPosition = MilkWearFit.Anchor[h, s] - MilkWearFit.Anchor[0, s] * k;
            }
        }

        /// <summary>¿Esta pieza tiene modelo de Rodin? (para la miniatura de la página de ropa)</summary>
        public static int ModelIndex(WearSlot slot, int item)
        {
            var art = MilkArt.I;
            if (art == null || art.wearNames == null || art.wearMeshes == null) return -1;
            int i = System.Array.IndexOf(art.wearNames, $"W_{(int)slot}_{item}");
            return i >= 0 && i < art.wearMeshes.Length && art.wearMeshes[i] != null ? i : -1;
        }

        /// <summary>Pieza de Rodin: ya viene en su lugar (origen en los pies del osito), solo se cuelga.</summary>
        static bool BuildModel(WearSlot slot, int item)
        {
            int i = ModelIndex(slot, item);
            if (i < 0) return false;
            var art = MilkArt.I;
            var go = new GameObject(art.wearNames[i]);
            go.layer = layer;
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = art.wearMeshes[i];
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = art.wearMaterials[i];
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return true;
        }

        static void Build(WearSlot slot, int item)
        {
            Color dark = H("2B1E1A"), gold = H("F2B43A"), white = H("FBF7EE"), red = H("E0483E"), brown = H("6B3F2A");
            switch (slot)
            {
                case WearSlot.Face:
                    switch (item)
                    {
                        case 1: // lentes redondos
                            for (int sx = -1; sx <= 1; sx += 2)
                            {
                                Y(new Vector3(0.13f * sx, 0.93f, 0.39f), new Vector3(0.19f, 0.012f, 0.19f), dark, new Vector3(90f, 0f, 0f));
                                Y(new Vector3(0.13f * sx, 0.93f, 0.402f), new Vector3(0.15f, 0.006f, 0.15f), H("CFEFF5"), new Vector3(90f, 0f, 0f));
                            }
                            C(new Vector3(0f, 0.95f, 0.4f), new Vector3(0.08f, 0.02f, 0.02f), dark);
                            break;
                        case 2: // lentes de sol
                            for (int sx = -1; sx <= 1; sx += 2) C(new Vector3(0.13f * sx, 0.93f, 0.395f), new Vector3(0.2f, 0.11f, 0.03f), dark, new Vector3(0f, 12f * sx, 0f));
                            C(new Vector3(0f, 0.95f, 0.41f), new Vector3(0.08f, 0.025f, 0.02f), dark);
                            C(new Vector3(0f, 0.97f, 0.398f), new Vector3(0.48f, 0.02f, 0.02f), gold);
                            break;
                        case 3: // antifaz
                            C(new Vector3(0f, 0.93f, 0.385f), new Vector3(0.36f, 0.13f, 0.04f), red);
                            for (int sx = -1; sx <= 1; sx += 2)
                            {
                                C(new Vector3(0.24f * sx, 0.935f, 0.33f), new Vector3(0.18f, 0.12f, 0.04f), red, new Vector3(0f, 40f * sx, 0f));
                                S(new Vector3(0.12f * sx, 0.93f, 0.408f), new Vector3(0.09f, 0.06f, 0.02f), dark);
                            }
                            break;
                        case 4: // bigote
                            for (int sx = -1; sx <= 1; sx += 2) S(new Vector3(0.07f * sx, 0.81f, 0.405f), new Vector3(0.15f, 0.05f, 0.05f), brown, new Vector3(0f, 0f, -14f * sx));
                            break;
                        case 5: // parche
                            Y(new Vector3(0.13f, 0.93f, 0.395f), new Vector3(0.15f, 0.01f, 0.13f), dark, new Vector3(90f, 0f, 0f));
                            C(new Vector3(0f, 1.0f, 0.37f), new Vector3(0.56f, 0.02f, 0.02f), dark, new Vector3(0f, 0f, -18f));
                            break;
                        case 6: // lentes de chicle
                            for (int sx = -1; sx <= 1; sx += 2)
                            {
                                Y(new Vector3(0.13f * sx, 0.93f, 0.39f), new Vector3(0.2f, 0.012f, 0.2f), H("FF6FB5"), new Vector3(90f, 0f, 0f));
                                Y(new Vector3(0.13f * sx, 0.93f, 0.402f), new Vector3(0.15f, 0.006f, 0.15f), H("FFD3EA"), new Vector3(90f, 0f, 0f));
                            }
                            C(new Vector3(0f, 0.95f, 0.4f), new Vector3(0.08f, 0.025f, 0.02f), H("FF6FB5"));
                            break;
                        case 7: // visor espacial
                            C(new Vector3(0f, 0.93f, 0.39f), new Vector3(0.46f, 0.13f, 0.04f), H("4FE3F0"));
                            for (int sx = -1; sx <= 1; sx += 2) C(new Vector3(0.3f * sx, 0.93f, 0.3f), new Vector3(0.05f, 0.1f, 0.2f), H("9AA6B2"));
                            break;
                    }
                    break;

                case WearSlot.Body:
                    switch (item)
                    {
                        case 1: // bufanda
                            Y(new Vector3(0f, 0.69f, 0.01f), new Vector3(0.8f, 0.055f, 0.76f), red);
                            C(new Vector3(0.16f, 0.56f, 0.37f), new Vector3(0.11f, 0.22f, 0.04f), red, new Vector3(0f, 0f, 8f));
                            C(new Vector3(0.16f, 0.46f, 0.38f), new Vector3(0.11f, 0.03f, 0.045f), white);
                            break;
                        case 2: // corbatín
                            for (int sx = -1; sx <= 1; sx += 2) C(new Vector3(0.06f * sx, 0.67f, 0.37f), new Vector3(0.1f, 0.08f, 0.04f), red, new Vector3(0f, 0f, 20f * sx));
                            S(new Vector3(0f, 0.67f, 0.39f), new Vector3(0.05f, 0.05f, 0.05f), H("A52A24"));
                            break;
                        case 3: // collar de perlas
                            for (int i = 0; i < 11; i++)
                            {
                                float a = Mathf.Lerp(-80f, 80f, i / 10f) * Mathf.Deg2Rad;
                                S(new Vector3(Mathf.Sin(a) * 0.43f, 0.66f - Mathf.Cos(a) * 0.05f, Mathf.Cos(a) * 0.40f), Vector3.one * 0.065f, white);
                            }
                            break;
                        case 4: // pañuelo
                            C(new Vector3(0f, 0.62f, 0.34f), new Vector3(0.2f, 0.2f, 0.04f), H("3D7FD1"), new Vector3(0f, 0f, 45f));
                            Y(new Vector3(0f, 0.69f, 0.01f), new Vector3(0.76f, 0.03f, 0.72f), H("3D7FD1"));
                            break;
                        case 5: // medalla
                            C(new Vector3(-0.05f, 0.6f, 0.39f), new Vector3(0.05f, 0.16f, 0.02f), H("3D7FD1"), new Vector3(0f, 0f, -15f));
                            C(new Vector3(0.05f, 0.6f, 0.39f), new Vector3(0.05f, 0.16f, 0.02f), red, new Vector3(0f, 0f, 15f));
                            Y(new Vector3(0f, 0.49f, 0.41f), new Vector3(0.13f, 0.012f, 0.13f), gold, new Vector3(90f, 0f, 0f));
                            break;
                        case 6: // cinturón
                            Y(new Vector3(0f, 0.3f, 0.02f), new Vector3(0.9f, 0.04f, 0.84f), brown);
                            C(new Vector3(0f, 0.3f, 0.43f), new Vector3(0.14f, 0.1f, 0.03f), gold);
                            break;
                    }
                    break;

                case WearSlot.Back:
                    switch (item)
                    {
                        case 1: // mochila
                            C(new Vector3(0f, 0.47f, -0.42f), new Vector3(0.42f, 0.42f, 0.2f), H("E8A33A"));
                            C(new Vector3(0f, 0.63f, -0.43f), new Vector3(0.44f, 0.12f, 0.22f), H("C9822A"));
                            C(new Vector3(0f, 0.4f, -0.53f), new Vector3(0.24f, 0.16f, 0.06f), H("C9822A"));
                            for (int sx = -1; sx <= 1; sx += 2) C(new Vector3(0.16f * sx, 0.5f, -0.05f), new Vector3(0.05f, 0.42f, 0.76f), H("8C5A2B"));
                            break;
                        case 2: // capa
                            C(new Vector3(0f, 0.38f, -0.39f), new Vector3(0.64f, 0.6f, 0.03f), red, new Vector3(-10f, 0f, 0f));
                            Y(new Vector3(0f, 0.69f, 0f), new Vector3(0.78f, 0.035f, 0.74f), H("B8332B"));
                            break;
                        case 3: // alas
                            for (int sx = -1; sx <= 1; sx += 2)
                            {
                                S(new Vector3(0.28f * sx, 0.62f, -0.4f), new Vector3(0.44f, 0.2f, 0.05f), white, new Vector3(0f, 18f * sx, 28f * sx));
                                S(new Vector3(0.24f * sx, 0.5f, -0.4f), new Vector3(0.34f, 0.15f, 0.05f), white, new Vector3(0f, 18f * sx, 12f * sx));
                            }
                            break;
                        case 4: // cohete
                            for (int sx = -1; sx <= 1; sx += 2)
                            {
                                Y(new Vector3(0.12f * sx, 0.48f, -0.44f), new Vector3(0.14f, 0.2f, 0.14f), H("C9D1D9"));
                                S(new Vector3(0.12f * sx, 0.7f, -0.44f), new Vector3(0.14f, 0.16f, 0.14f), red);
                                S(new Vector3(0.12f * sx, 0.26f, -0.44f), new Vector3(0.1f, 0.12f, 0.1f), H("FF9B2F"));
                            }
                            break;
                        case 5: // caparazón
                            S(new Vector3(0f, 0.45f, -0.38f), new Vector3(0.62f, 0.62f, 0.3f), H("5FA84A"));
                            for (int i = 0; i < 5; i++)
                            {
                                float a = i * 72f * Mathf.Deg2Rad;
                                S(new Vector3(Mathf.Sin(a) * 0.15f, 0.45f + Mathf.Cos(a) * 0.15f, -0.51f), new Vector3(0.12f, 0.12f, 0.05f), H("3E7D32"));
                            }
                            S(new Vector3(0f, 0.45f, -0.53f), new Vector3(0.13f, 0.13f, 0.05f), H("3E7D32"));
                            break;
                        case 6: // bandera
                            Y(new Vector3(0.18f, 0.95f, -0.4f), new Vector3(0.03f, 0.7f, 0.03f), brown);
                            C(new Vector3(0.36f, 1.5f, -0.4f), new Vector3(0.34f, 0.24f, 0.015f), white);
                            C(new Vector3(0.36f, 1.5f, -0.408f), new Vector3(0.34f, 0.08f, 0.01f), red);
                            S(new Vector3(0.18f, 1.66f, -0.4f), Vector3.one * 0.06f, gold);
                            break;
                    }
                    break;

                case WearSlot.Hat:
                    switch (item)
                    {
                        case 1: // corona
                            Y(new Vector3(0f, 1.36f, 0f), new Vector3(0.36f, 0.06f, 0.36f), gold);
                            for (int i = 0; i < 5; i++)
                            {
                                float a = i * 72f * Mathf.Deg2Rad;
                                C(new Vector3(Mathf.Sin(a) * 0.16f, 1.45f, Mathf.Cos(a) * 0.16f), new Vector3(0.07f, 0.1f, 0.07f), gold, new Vector3(0f, i * 72f, 45f));
                                S(new Vector3(Mathf.Sin(a) * 0.18f, 1.36f, Mathf.Cos(a) * 0.18f), Vector3.one * 0.045f, i % 2 == 0 ? red : H("3D7FD1"));
                            }
                            break;
                        case 2: // gorro de chef
                            Y(new Vector3(0f, 1.38f, 0f), new Vector3(0.32f, 0.08f, 0.32f), white);
                            S(new Vector3(0f, 1.55f, 0f), new Vector3(0.44f, 0.3f, 0.44f), white);
                            for (int i = 0; i < 4; i++) S(new Vector3(Mathf.Sin(i * 1.57f) * 0.14f, 1.58f, Mathf.Cos(i * 1.57f) * 0.14f), Vector3.one * 0.2f, white);
                            break;
                        case 3: // sombrero de copa
                            Y(new Vector3(0f, 1.34f, 0f), new Vector3(0.5f, 0.012f, 0.5f), dark);
                            Y(new Vector3(0f, 1.5f, 0f), new Vector3(0.3f, 0.16f, 0.3f), dark);
                            Y(new Vector3(0f, 1.39f, 0f), new Vector3(0.31f, 0.03f, 0.31f), red);
                            break;
                        case 4: // antenas
                            for (int sx = -1; sx <= 1; sx += 2)
                            {
                                Y(new Vector3(0.1f * sx, 1.44f, 0f), new Vector3(0.025f, 0.14f, 0.025f), dark, new Vector3(0f, 0f, -18f * sx));
                                S(new Vector3(0.19f * sx, 1.58f, 0f), Vector3.one * 0.08f, H("FF6FB5"));
                            }
                            break;
                        case 5: // aureola
                            for (int i = 0; i < 16; i++)
                            {
                                float a = i * 22.5f * Mathf.Deg2Rad;
                                S(new Vector3(Mathf.Sin(a) * 0.2f, 1.55f, Mathf.Cos(a) * 0.2f), new Vector3(0.07f, 0.04f, 0.07f), H("FFE26B"));
                            }
                            break;
                        case 6: // gorro de fiesta
                            Color[] stripes = { H("4FB8E8"), H("FF6FB5"), H("FFE26B"), H("7FD35A") };
                            for (int i = 0; i < 4; i++)
                                Y(new Vector3(0.04f, 1.36f + i * 0.07f, 0f), new Vector3(0.26f - i * 0.055f, 0.035f, 0.26f - i * 0.055f), stripes[i], new Vector3(0f, 0f, -8f));
                            S(new Vector3(0.09f, 1.66f, 0f), Vector3.one * 0.07f, white);
                            break;
                        case 7: // cuernos
                            for (int sx = -1; sx <= 1; sx += 2)
                            {
                                P(PrimitiveType.Capsule, new Vector3(0.36f * sx, 1.2f, 0f), new Vector3(0.08f, 0.13f, 0.08f), new Vector3(0f, 0f, -48f * sx), H("F3E7C8"));
                                S(new Vector3(0.46f * sx, 1.3f, 0f), Vector3.one * 0.06f, H("F3E7C8"));
                            }
                            break;
                        case 8: // flor
                            Vector3 c = new Vector3(0.26f, 1.26f, 0.12f);
                            S(c, Vector3.one * 0.07f, H("FFE26B"));
                            for (int i = 0; i < 5; i++)
                            {
                                float a = i * 72f * Mathf.Deg2Rad;
                                S(c + new Vector3(0f, Mathf.Cos(a) * 0.07f, Mathf.Sin(a) * 0.07f) + Vector3.right * 0.01f, new Vector3(0.03f, 0.08f, 0.08f), H("FF8CC6"));
                            }
                            break;
                    }
                    break;

                case WearSlot.Hair:
                    Color hair = brown;
                    switch (item)
                    {
                        case 1: // mechón
                            P(PrimitiveType.Capsule, new Vector3(0.02f, 1.38f, 0.05f), new Vector3(0.04f, 0.08f, 0.04f), new Vector3(20f, 0f, -20f), hair);
                            P(PrimitiveType.Capsule, new Vector3(0.07f, 1.44f, 0.08f), new Vector3(0.035f, 0.05f, 0.035f), new Vector3(50f, 0f, -60f), hair);
                            break;
                        case 2: // coletas
                            for (int sx = -1; sx <= 1; sx += 2)
                            {
                                S(new Vector3(0.45f * sx, 1.02f, -0.05f), new Vector3(0.16f, 0.22f, 0.16f), hair, new Vector3(0f, 0f, 25f * sx));
                                S(new Vector3(0.4f * sx, 1.1f, -0.05f), Vector3.one * 0.07f, red);
                            }
                            break;
                        case 3: // cresta punk
                            for (int i = 0; i < 5; i++)
                                C(new Vector3(0f, 1.34f - Mathf.Abs(i - 2) * 0.03f, 0.2f - i * 0.1f), new Vector3(0.05f, 0.12f, 0.12f), H("FF4FA3"), new Vector3(45f, 0f, 0f));
                            break;
                        case 4: // trenza
                            for (int i = 0; i < 5; i++) S(new Vector3(0f, 1.05f - i * 0.11f, -0.38f - i * 0.015f), Vector3.one * (0.13f - i * 0.01f), H("E6B84A"));
                            S(new Vector3(0f, 0.5f, -0.45f), Vector3.one * 0.06f, red);
                            break;
                        case 5: // rizos
                            for (int i = 0; i < 9; i++)
                            {
                                float a = i * 40f * Mathf.Deg2Rad;
                                float r = i == 8 ? 0f : 0.17f;
                                S(new Vector3(Mathf.Sin(a) * r, i == 8 ? 1.42f : 1.33f, Mathf.Cos(a) * r - 0.03f), Vector3.one * 0.17f, H("4A2C1E"));
                            }
                            break;
                    }
                    break;
            }
        }
    }
}
