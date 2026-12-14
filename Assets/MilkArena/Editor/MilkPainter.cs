using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MilkArena.EditorTools
{
    /// <summary>Pinta el atlas de efectos y el arte 2D del HUD usando campos de distancia. Todo sale de aquí, sin imágenes externas.</summary>
    public static class MilkPainter
    {
        // ------------------------------------------------------------ lienzo y primitivas

        class Raster
        {
            public readonly int W, H;
            public readonly Color[] Px;
            public readonly float Scale; // píxeles por unidad; la unidad va de -1 a 1 en el eje menor

            public Raster(int w, int h)
            {
                W = w;
                H = h;
                Px = new Color[w * h];
                for (int i = 0; i < Px.Length; i++) Px[i] = new Color(1f, 1f, 1f, 0f);
                Scale = Mathf.Min(w, h) * 0.5f;
            }

            public Vector2 ToUnit(int x, int y)
            {
                return new Vector2((x + 0.5f - W * 0.5f) / Scale, (y + 0.5f - H * 0.5f) / Scale);
            }

            public void Blend(int i, Color c, float a)
            {
                if (a <= 0f) return;
                Color d = Px[i];
                float outA = a + d.a * (1f - a);
                if (outA <= 0f) return;
                Color o = (c * a + d * d.a * (1f - a)) / outA;
                o.a = outA;
                Px[i] = o;
            }

            /// <summary>Rellena una figura con borde suave.</summary>
            public void Fill(Func<Vector2, float> sdf, Color c, float aa = 1.2f)
            {
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float d = sdf(ToUnit(x, y)) * Scale;
                        float cov = Mathf.Clamp01(0.5f - d / aa);
                        if (cov > 0f) Blend(y * W + x, c, cov * c.a);
                    }
            }

            public void Shade(Func<Vector2, Color> f)
            {
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        Color c = f(ToUnit(x, y));
                        Blend(y * W + x, c, c.a);
                    }
            }
        }

        static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        static float Ellipse(Vector2 p, Vector2 c, float rx, float ry)
        {
            Vector2 q = new Vector2((p.x - c.x) / rx, (p.y - c.y) / ry);
            return (q.magnitude - 1f) * Mathf.Min(rx, ry);
        }

        static float Box(Vector2 p, Vector2 c, Vector2 half, float r)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - c.x) - half.x + r, Mathf.Abs(p.y - c.y) - half.y + r);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(ba.sqrMagnitude, 1e-6f));
            return (pa - ba * h).magnitude - r;
        }

        static float Poly(Vector2 p, Vector2[] v)
        {
            float d = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
            {
                Vector2 e = v[j] - v[i];
                Vector2 w = p - v[i];
                float h = Mathf.Clamp01(Vector2.Dot(w, e) / e.sqrMagnitude);
                d = Mathf.Min(d, (w - e * h).sqrMagnitude);
                if ((v[i].y > p.y) != (v[j].y > p.y) && p.x < e.x * (p.y - v[i].y) / e.y + v[i].x) inside = !inside;
            }
            return Mathf.Sqrt(d) * (inside ? -1f : 1f);
        }

        static float SMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString("#" + h, out Color c);
            return c;
        }

        /// <summary>Mancha líquida: núcleo, lóbulos que salen y gotas sueltas.</summary>
        static Func<Vector2, float> Splat(int seed, float core, int lobes, float reach, int drops, float k = 0.07f)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var caps = new List<(Vector2 a, float r)>();
            var ends = new List<(Vector2 b, float r0, float r1)>();
            for (int i = 0; i < lobes; i++)
            {
                float ang = (i + R() * 0.7f) / lobes * Mathf.PI * 2f;
                float len = core + (reach - core) * Mathf.Lerp(0.25f, 1f, R());
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                ends.Add((dir * len, Mathf.Lerp(0.05f, 0.1f, R()), Mathf.Lerp(0.05f, 0.11f, R())));
            }
            for (int i = 0; i < drops; i++)
            {
                float ang = R() * Mathf.PI * 2f;
                float dist = Mathf.Lerp(reach * 0.85f, 0.97f, R());
                caps.Add((new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist, Mathf.Lerp(0.012f, 0.05f, R())));
            }
            return p =>
            {
                float d = p.magnitude - core;
                foreach (var e in ends)
                {
                    float c = Capsule(p, Vector2.zero, e.b, e.r0 * 0.55f);
                    c = Mathf.Min(c, Circle(p, e.b, e.r1));
                    d = SMin(d, c, k);
                }
                foreach (var c in caps) d = Mathf.Min(d, Circle(p, c.a, c.r));
                return d;
            };
        }

        static float Lump(Vector2 p, float r, int seed, float amount)
        {
            float a = Mathf.Atan2(p.y, p.x);
            float s = seed * 1.37f;
            float rr = r * (1f + amount * (Mathf.Sin(a * 3f + s) * 0.5f + Mathf.Sin(a * 5f + s * 1.7f) * 0.3f + Mathf.Sin(a * 9f + s * 2.3f) * 0.2f));
            return p.magnitude - rr;
        }

        // ------------------------------------------------------------ atlas de efectos

        public const int AtlasSize = 2048;
        const int AtlasGrid = 8;

        public static void PaintFxAtlas(string path)
        {
            int cell = AtlasSize / AtlasGrid;
            var atlas = new Color[AtlasSize * AtlasSize];
            for (int i = 0; i < atlas.Length; i++) atlas[i] = new Color(1f, 1f, 1f, 0f);

            var painters = new Action<Raster>[]
            {
                PaintStar8, PaintStar4, PaintSoft, PaintPuff, r => PaintInk(r, 11), r => PaintInk(r, 23), r => PaintFloorSplat(r, 31), r => PaintFloorSplat(r, 47),
                PaintDrop, PaintHole, PaintChalk, PaintRing, PaintTail, PaintSpark, PaintArrow, PaintTarget,
                PaintGhost, PaintFire, PaintSmoke, PaintCyanBall, PaintCrescent, PaintCyanBurst, PaintOrangeRing, PaintScorch,
            };

            for (int i = 0; i < painters.Length; i++)
            {
                var r = new Raster(cell, cell);
                painters[i](r);
                int ox = (i % AtlasGrid) * cell;
                int oy = AtlasSize - cell - (i / AtlasGrid) * cell;
                for (int y = 0; y < cell; y++)
                    Array.Copy(r.Px, y * cell, atlas, (oy + y) * AtlasSize + ox, cell);
            }
            Save(atlas, AtlasSize, AtlasSize, path);
        }

        static Func<Vector2, Color> Radial(Func<float, float, Color> f) => p => f(p.magnitude, Mathf.Atan2(p.y, p.x));

        static void PaintStar8(Raster r)
        {
            r.Shade(Radial((d, a) =>
            {
                // Puntas rectas y afiladas, dos ejes largos y dos cortos
                float t8 = Mathf.Abs(Mathf.Repeat(a / (Mathf.PI / 4f), 1f) * 2f - 1f);
                float spike = 1f - t8;
                float longAxis = Mathf.Abs(Mathf.Cos(a * 2f)) > 0.7f ? 1f : 0.62f;
                float R = Mathf.Lerp(0.2f, 0.98f * longAxis, Mathf.Pow(t8, 1.3f));
                float cov = Mathf.Clamp01((R - d) * r.Scale / 1.5f);
                float k = d / Mathf.Max(R, 0.01f);
                Color c = Color.Lerp(new Color(1f, 1f, 0.86f), new Color(1f, 0.93f, 0.28f), Mathf.SmoothStep(0.1f, 0.5f, k));
                c = Color.Lerp(c, new Color(1f, 0.72f, 0.08f), Mathf.SmoothStep(0.65f, 1f, k));
                c.a = cov;
                return c;
            }));
        }

        static void PaintStar4(Raster r)
        {
            r.Shade(Radial((d, a) =>
            {
                float k = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2f)), 24f);
                float R = Mathf.Lerp(0.1f, 0.98f, k);
                float cov = Mathf.Clamp01((R - d) * r.Scale / 1.5f);
                Color c = Color.Lerp(Color.white, new Color(1f, 0.82f, 0.28f), d);
                c.a = cov;
                return c;
            }));
        }

        static void PaintSoft(Raster r)
        {
            r.Shade(p =>
            {
                float a = Mathf.Clamp01(1f - p.magnitude);
                return new Color(1f, 1f, 1f, a * a);
            });
        }

        static void PaintPuff(Raster r)
        {
            r.Shade(p =>
            {
                float d = Lump(p, 0.74f, 3, 0.14f);
                float cov = Mathf.Clamp01(-d * r.Scale / 7f);
                float light = 0.84f + 0.16f * Mathf.Clamp01(p.y + 0.3f - p.x * 0.3f);
                return new Color(light, light, light, cov);
            });
        }

        static void PaintInk(Raster r, int seed)
        {
            r.Fill(Splat(seed, 0.5f, 11, 0.8f, 9), Color.white);
        }

        static void PaintFloorSplat(Raster r, int seed)
        {
            r.Fill(Splat(seed, 0.32f, 13, 0.74f, 16, 0.05f), Color.white);
        }

        static void PaintDrop(Raster r)
        {
            r.Fill(p => Ellipse(p, Vector2.zero, 0.92f, 0.5f), Color.white, 2f);
        }

        static void PaintHole(Raster r)
        {
            r.Shade(Radial((d, a) =>
            {
                float k = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 3.5f + 0.4f)), 3f);
                float R = Mathf.Lerp(0.3f, 0.9f, k);
                float cov = Mathf.Clamp01((R - d) * r.Scale / 1.5f);
                Color c = Color.Lerp(new Color(0.25f, 0.22f, 0.2f), new Color(0.96f, 0.95f, 0.92f), Mathf.SmoothStep(0.12f, 0.42f, d));
                c.a = cov;
                return c;
            }));
        }

        static void PaintChalk(Raster r)
        {
            Func<Vector2, float> figure = p =>
            {
                float d = Circle(p, new Vector2(0f, 0.42f), 0.25f);
                d = SMin(d, Capsule(p, new Vector2(0f, 0.12f), new Vector2(0f, -0.2f), 0.16f), 0.05f);
                d = SMin(d, Capsule(p, new Vector2(-0.1f, 0.08f), new Vector2(-0.52f, 0.28f), 0.055f), 0.04f);
                d = SMin(d, Capsule(p, new Vector2(0.1f, 0.08f), new Vector2(0.54f, -0.08f), 0.055f), 0.04f);
                d = SMin(d, Capsule(p, new Vector2(-0.06f, -0.26f), new Vector2(-0.34f, -0.68f), 0.06f), 0.04f);
                d = SMin(d, Capsule(p, new Vector2(0.06f, -0.26f), new Vector2(0.28f, -0.72f), 0.06f), 0.04f);
                return d;
            };
            Color ink = new Color(0.27f, 0.09f, 0.09f, 0.86f);
            r.Fill(p => Mathf.Abs(figure(p)) - 0.016f, ink);
            r.Fill(p => Circle(p, new Vector2(-0.09f, 0.45f), 0.025f), ink);
            r.Fill(p => Circle(p, new Vector2(0.09f, 0.45f), 0.025f), ink);
            r.Fill(Splat(61, 0.09f, 7, 0.34f, 7, 0.03f), new Color(0.34f, 0.08f, 0.08f, 0.7f));
        }

        static void PaintRing(Raster r)
        {
            r.Fill(p => Mathf.Abs(p.magnitude - 0.88f) - 0.11f, Color.white, 2f);
        }

        static void PaintTail(Raster r)
        {
            r.Shade(p =>
            {
                // punta arriba (dirección de vuelo): ancho arriba, se afina hacia abajo
                float t = Mathf.Clamp01((p.y + 1f) * 0.5f);
                float half = Mathf.Lerp(0.02f, 0.82f, t * t);
                float top = Mathf.Clamp01((1f - p.y) * 10f);
                float cov = Mathf.Clamp01((half - Mathf.Abs(p.x)) * r.Scale / 2f) * top;
                float inner = Mathf.Clamp01(1f - Mathf.Abs(p.x) / Mathf.Max(half, 0.01f));
                Color c = Color.Lerp(new Color(0.98f, 0.5f, 0.05f), new Color(1f, 0.92f, 0.3f), inner);
                c = Color.Lerp(c, Color.white, Mathf.SmoothStep(0.75f, 1f, inner) * t);
                c.a = cov * Mathf.Lerp(0.05f, 1f, t);
                return c;
            });
        }

        static void PaintSpark(Raster r)
        {
            r.Shade(p =>
            {
                float t = Mathf.Clamp01((p.y + 1f) * 0.5f);
                float half = Mathf.Lerp(0.1f, 0.85f, t);
                float cov = Mathf.Clamp01((half - Mathf.Abs(p.x)) * r.Scale / 2f);
                return new Color(1f, 1f, 1f, cov * t);
            });
        }

        static void PaintArrow(Raster r)
        {
            var shape = new[]
            {
                new Vector2(0f, 0.96f), new Vector2(0.74f, 0.2f), new Vector2(0.62f, -0.05f), new Vector2(0.18f, 0.32f),
                new Vector2(0.44f, -0.9f), new Vector2(0.0f, -0.48f), new Vector2(-0.44f, -0.9f), new Vector2(-0.18f, 0.32f),
                new Vector2(-0.62f, -0.05f), new Vector2(-0.74f, 0.2f),
            };
            r.Fill(p => Poly(p, shape) - 0.045f, Hex("2A1606"), 2f);
            r.Shade(p =>
            {
                float d = Poly(p, shape);
                float cov = Mathf.Clamp01(-d * r.Scale / 2f);
                Color c = Color.Lerp(Hex("FF9A14"), Hex("FFE23E"), Mathf.Clamp01((p.y + 0.8f) * 0.65f));
                c = Color.Lerp(c, new Color(1f, 1f, 0.82f), Mathf.Clamp01(1f - Mathf.Abs(p.x + 0.2f) * 7f) * Mathf.Clamp01((p.y - 0.05f) * 3f));
                c.a = cov;
                return c;
            });
        }

        static void PaintTarget(Raster r)
        {
            r.Shade(p =>
            {
                float d = p.magnitude;
                float cov = Mathf.Clamp01((0.985f - d) * r.Scale / 2f);
                Color c;
                if (d < 0.19f) c = Hex("D6C33A");
                else if (d < 0.4f) c = Hex("C9303C");
                else if (d < 0.62f) c = Hex("3CA6BC");
                else if (d < 0.82f) c = Hex("37302E");
                else c = Hex("F2EEE6");
                c.a = cov * (d < 0.82f ? 0.82f : 0.72f);
                return c;
            });
        }

        static void PaintGhost(Raster r)
        {
            Color body = Hex("3A2D38");
            Func<Vector2, float> shape = p =>
            {
                float d = Circle(p, new Vector2(0f, 0.3f), 0.34f);
                d = SMin(d, Capsule(p, new Vector2(0.02f, 0.05f), new Vector2(-0.1f, -0.25f), 0.17f), 0.1f);
                d = SMin(d, Capsule(p, new Vector2(-0.1f, -0.25f), new Vector2(0.09f, -0.56f), 0.08f), 0.1f);
                d = SMin(d, Capsule(p, new Vector2(0.09f, -0.56f), new Vector2(-0.02f, -0.85f), 0.024f), 0.06f);
                return d;
            };
            r.Fill(p => shape(p) - 0.02f, Hex("120C10"));
            r.Fill(shape, body);
            // Aureola
            r.Fill(p => Mathf.Abs(Ellipse(p, new Vector2(0f, 0.73f), 0.3f, 0.075f)) - 0.018f, Hex("F2CF3E"));
            // Ojos en cruz
            Color eye = Hex("F4EBDD");
            foreach (float s in new[] { -0.14f, 0.14f })
            {
                Vector2 c = new Vector2(s, 0.32f);
                r.Fill(p => Capsule(p, c + new Vector2(-0.065f, -0.065f), c + new Vector2(0.065f, 0.065f), 0.02f), eye);
                r.Fill(p => Capsule(p, c + new Vector2(-0.065f, 0.065f), c + new Vector2(0.065f, -0.065f), 0.02f), eye);
            }
            r.Fill(p => Ellipse(p, new Vector2(0f, 0.09f), 0.055f, 0.08f), eye);
        }

        static void PaintFire(Raster r)
        {
            r.Shade(p =>
            {
                float d = Lump(p, 0.7f, 7, 0.2f);
                float outline = Mathf.Clamp01(-d * r.Scale / 2f);
                float depth = -d;
                Color c;
                if (depth < 0.035f) c = Hex("3A1206");
                else if (depth < 0.16f) c = Hex("E23A16");
                else if (depth < 0.34f) c = Hex("FF9A18");
                else c = Hex("FFEE62");
                c.a = outline;
                return c;
            });
        }

        static void PaintSmoke(Raster r)
        {
            r.Shade(p =>
            {
                float d = Lump(p, 0.72f, 13, 0.18f);
                float cov = Mathf.Clamp01(-d * r.Scale / 2f);
                float depth = -d;
                Color c;
                if (depth < 0.028f) c = Hex("2A2624");
                else if (p.y + p.x * 0.3f > 0.12f + Mathf.Sin(p.x * 7f) * 0.05f) c = Hex("807A76");
                else c = Hex("5E5855");
                c.a = cov;
                return c;
            });
        }

        static void PaintCyanBall(Raster r)
        {
            r.Shade(p =>
            {
                float d = p.magnitude;
                // Lenguas cian finas que entran por arriba y por abajo; el centro es blanco
                float wave = Mathf.Sin(p.x * 11f + Mathf.Abs(p.y) * 2f);
                float reach = Mathf.Lerp(0.72f, 0.34f, Mathf.Clamp01(wave)) ;
                float tongue = Mathf.Clamp01((Mathf.Abs(p.y) - reach) * 11f);
                float rim = Mathf.Clamp01((d - 0.76f) * 12f);
                Color c = Color.Lerp(Color.white, Hex("24CFEC"), Mathf.Max(tongue, rim * 0.8f));
                float cov = Mathf.Clamp01((0.88f - d) * r.Scale / 2f);
                float glow = Mathf.Clamp01(1f - d) * 2.2f;
                c.a = Mathf.Max(cov, glow * 0.3f);
                return c;
            });
        }

        static void PaintCrescent(Raster r)
        {
            r.Shade(p =>
            {
                // Arco fino arriba con puntas afiladas
                float outer = Circle(p, new Vector2(0f, -0.35f), 0.92f);
                float inner = Circle(p, new Vector2(0f, -0.56f), 0.96f);
                float d = Mathf.Max(outer, -inner);
                float cov = Mathf.Clamp01(-d * r.Scale / 2f);
                Color c = Color.Lerp(Hex("20D6F0"), Color.white, Mathf.Clamp01(-outer * 10f));
                c.a = cov;
                return c;
            });
        }

        static void PaintCyanBurst(Raster r)
        {
            var rnd = new System.Random(5);
            var spikes = new float[18];
            for (int i = 0; i < spikes.Length; i++) spikes[i] = Mathf.Lerp(0.42f, 1f, (float)rnd.NextDouble());
            r.Shade(Radial((d, a) =>
            {
                float pos = (a + Mathf.PI) / (Mathf.PI * 2f) * spikes.Length;
                int i = Mathf.FloorToInt(pos) % spikes.Length;
                float f = pos - Mathf.Floor(pos);
                float up = Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(Mathf.Sin(a) * 0.5f + 0.75f));
                float R = Mathf.Lerp(0.1f, spikes[i] * up, Mathf.Pow(1f - Mathf.Abs(f * 2f - 1f), 1.6f));
                float cov = Mathf.Clamp01((R - d) * r.Scale / 1.5f);
                Color c = Color.Lerp(Color.white, Hex("24D8F2"), Mathf.SmoothStep(0.2f, 0.75f, d / Mathf.Max(R, 0.01f)));
                c.a = cov;
                return c;
            }));
        }

        static void PaintOrangeRing(Raster r)
        {
            r.Shade(p =>
            {
                float d = p.magnitude;
                float cov = Mathf.Clamp01((0.97f - d) * r.Scale / 2f) * Mathf.Clamp01((d - 0.76f) * r.Scale / 2f);
                Color c = Color.Lerp(Hex("FFD24A"), Hex("F2701C"), Mathf.InverseLerp(0.76f, 0.97f, d));
                c.a = cov;
                return c;
            });
        }

        static void PaintScorch(Raster r)
        {
            r.Shade(p =>
            {
                float d = Lump(p, 0.68f, 19, 0.22f);
                float a = Mathf.Clamp01(-d * 3.2f);
                return new Color(1f, 1f, 1f, a);
            });
            r.Fill(Splat(71, 0.05f, 9, 0.9f, 22, 0.03f), new Color(1f, 1f, 1f, 0.6f));
        }

        // ------------------------------------------------------------ HUD

        public static void PaintHud(string folder)
        {
            Directory.CreateDirectory(folder);
            PaintPanel(Path.Combine(folder, "panel.png"));
            PaintCircle(Path.Combine(folder, "circle.png"));
            PaintRingSprite(Path.Combine(folder, "ring.png"));
            PaintLine(Path.Combine(folder, "line.png"));
            PaintPin(Path.Combine(folder, "pin_light.png"), Hex("F4EFD8"));
            PaintPin(Path.Combine(folder, "pin_dark.png"), Hex("7E6E62"));
            PaintCanIcon(Path.Combine(folder, "can_white.png"), Hex("FBF6E6"), Hex("3B1F14"), false);
            PaintCanIcon(Path.Combine(folder, "can_brown.png"), Hex("6A3A2A"), Hex("1E100B"), false);
            PaintCanIcon(Path.Combine(folder, "cart_milk.png"), Hex("FBF3D2"), Hex("3B1F14"), true);
            PaintCanIcon(Path.Combine(folder, "cart_choco.png"), Hex("6A3A2A"), Hex("1E100B"), true);
            PaintMessageBar(Path.Combine(folder, "message_bar.png"));
            PaintJar(Path.Combine(folder, "jar_glass.png"), Path.Combine(folder, "jar_fill.png"));
            PaintFace(Path.Combine(folder, "face_normal.png"), 0);
            PaintFace(Path.Combine(folder, "face_hurt.png"), 1);
            PaintFace(Path.Combine(folder, "face_dead.png"), 2);
            PaintDoor(Path.Combine(folder, "door.png"));
            PaintSkull(Path.Combine(folder, "skull.png"));
            PaintHitX(Path.Combine(folder, "hit_x.png"));
            PaintDiamond(Path.Combine(folder, "class_diamond.png"));
            PaintTag(Path.Combine(folder, "tag.png"));
            PaintRoll(Path.Combine(folder, "roll.png"));
            PaintHeal(Path.Combine(folder, "heal.png"));
            PaintBodyAlly(Path.Combine(folder, "body_ally.png"));
            PaintBodyEnemy(Path.Combine(folder, "body_enemy.png"));
            PaintScreenSplat(Path.Combine(folder, "splat_cream.png"), 7, Hex("F7F1DF"), true);
            PaintScreenSplat(Path.Combine(folder, "splat_dark.png"), 19, Hex("4A3530"), false);
        }

        static void PaintPanel(string path)
        {
            var r = new Raster(64, 64);
            r.Fill(p => Box(p, Vector2.zero, new Vector2(0.97f, 0.97f), 0.34f), Color.white);
            Save(r, path);
        }

        static void PaintCircle(string path)
        {
            var r = new Raster(256, 256);
            r.Fill(p => p.magnitude - 0.985f, Color.white, 2f);
            Save(r, path);
        }

        static void PaintRingSprite(string path)
        {
            var r = new Raster(256, 256);
            r.Fill(p => Mathf.Abs(p.magnitude - 0.93f) - 0.055f, Color.white, 2f);
            Save(r, path);
        }

        static void PaintPin(string path, Color color)
        {
            // Gota invertida: círculo grande arriba y punta abajo
            var r = new Raster(256, 340);
            float scale = 340f / 256f;
            Func<Vector2, float> shape = p =>
            {
                float d = Circle(p, new Vector2(0f, 0.36f), 0.92f);
                var tri = new[] { new Vector2(-0.72f, 0.0f), new Vector2(0.72f, 0.0f), new Vector2(0f, -1.3f) };
                return SMin(d, Poly(p, tri), 0.08f);
            };
            r.Fill(shape, new Color(color.r, color.g, color.b, 0.92f), 2f);
            Save(r, path);
        }

        static void PaintCanIcon(string path, Color body, Color ink, bool cart)
        {
            const int Size = 256;
            var r = new Raster(Size, Size);
            Vector2 o = cart ? new Vector2(0.14f, 0.2f) : new Vector2(0f, 0f);
            float k = cart ? 0.66f : 1f;
            float a = cart ? -0.28f : 0f;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            Vector2 Local(Vector2 p)
            {
                Vector2 q = (p - o) / k;
                return new Vector2(q.x * ca - q.y * sa, q.x * sa + q.y * ca);
            }
            Func<Vector2, float> can = p =>
            {
                Vector2 q = Local(p);
                float d = Box(q, new Vector2(0f, -0.28f), new Vector2(0.56f, 0.56f), 0.09f);
                d = SMin(d, Box(q, new Vector2(0f, 0.4f), new Vector2(0.28f, 0.2f), 0.04f), 0.1f);
                d = Mathf.Min(d, Box(q, new Vector2(0f, 0.67f), new Vector2(0.42f, 0.12f), 0.05f));
                return d * k;
            };
            Func<Vector2, float> handles = p =>
            {
                Vector2 q = Local(p);
                float d = Mathf.Abs(Ellipse(q, new Vector2(-0.46f, 0.3f), 0.26f, 0.2f)) - 0.05f;
                d = Mathf.Min(d, Mathf.Abs(Ellipse(q, new Vector2(0.46f, 0.3f), 0.26f, 0.2f)) - 0.05f);
                return d * k;
            };

            if (cart)
            {
                // Carretilla: mango diagonal, base y dos ruedas
                Color metal = Hex("3A2A24");
                r.Fill(p => Capsule(p, new Vector2(-0.78f, 0.72f), new Vector2(-0.28f, -0.66f), 0.05f), metal, 2f);
                r.Fill(p => Capsule(p, new Vector2(-0.3f, -0.66f), new Vector2(0.72f, -0.32f), 0.05f), metal, 2f);
                foreach (var w in new[] { new Vector2(-0.36f, -0.76f), new Vector2(0.1f, -0.6f) })
                {
                    r.Fill(p => Circle(p, w, 0.17f), metal, 2f);
                    r.Fill(p => Circle(p, w, 0.07f), Hex("D8D0C4"), 2f);
                }
            }

            r.Fill(p => handles(p) - 0.03f, ink, 2f);
            r.Fill(handles, body, 2f);
            r.Fill(p => can(p) - 0.05f, ink, 2f);
            r.Fill(can, body, 2f);
            r.Fill(p => Box(Local(p), new Vector2(0f, 0.32f), new Vector2(0.38f, 0.035f), 0.01f) * k, ink, 2f);
            Save(r, path);
        }

        static void PaintMessageBar(string path)
        {
            var r = new Raster(256, 32);
            for (int y = 0; y < r.H; y++)
                for (int x = 0; x < r.W; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / r.W * 2f - 1f);
                    float a = Mathf.Clamp01((1f - u) * 5f);
                    r.Px[y * r.W + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
                }
            Save(r, path);
        }

        static void PaintLine(string path)
        {
            // Línea con borde transparente: el filtrado la suaviza y no se ve dentada
            var r = new Raster(32, 128);
            r.Fill(p => Box(p, Vector2.zero, new Vector2(0.45f, 3.6f), 0.12f), Color.white);
            Save(r, path);
        }

        static void PaintJar(string glassPath, string fillPath)
        {
            const int W = 256, H = 376;
            Color outline = Hex("3B2B28");
            Func<Vector2, float> body = p => SMin(Box(p, new Vector2(0f, -0.22f), new Vector2(0.86f, 1.12f), 0.3f), Box(p, new Vector2(0f, 1.0f), new Vector2(0.6f, 0.16f), 0.04f), 0.16f);
            Func<Vector2, float> lid = p => Box(p, new Vector2(0f, 1.27f), new Vector2(0.7f, 0.2f), 0.07f);

            var g = new Raster(W, H);
            g.Fill(p => Mathf.Abs(body(p) + 0.03f) - 0.042f, outline, 2f);
            g.Fill(p => Capsule(p, new Vector2(-0.63f, 0.62f), new Vector2(-0.63f, 0.18f), 0.045f), new Color(1f, 1f, 1f, 0.75f), 2f);
            g.Fill(p => lid(p) - 0.04f, outline, 2f);
            g.Fill(lid, Hex("A5A09A"), 2f);
            g.Fill(p => Box(p, new Vector2(0f, 1.33f), new Vector2(0.68f, 0.07f), 0.03f), Hex("D5D0C9"), 2f);
            g.Fill(p => Box(p, new Vector2(0f, 1.15f), new Vector2(0.68f, 0.022f), 0.01f), Hex("6E6965"), 2f);
            Save(g, glassPath);

            var f = new Raster(W, H);
            f.Fill(p => body(p) + 0.05f, Color.white, 2f);
            Save(f, fillPath);
        }

        static void PaintFace(string path, int mood)
        {
            var r = new Raster(384, 384);
            Color outline = Hex("3B2424");
            Color skin = mood == 0 ? Hex("F9E2A4") : mood == 1 ? Hex("F26A44") : Hex("5F3A8E");
            Color shade = mood == 0 ? Hex("EBC989") : mood == 1 ? Hex("D44E30") : Hex("4A2C72");

            if (mood == 1)
            {
                // Pelos de punta del golpe, como en el video
                for (int i = 0; i < 7; i++)
                {
                    float a = Mathf.Lerp(0.38f, 2.76f, i / 6f);
                    Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Vector2 t = new Vector2(-d.y, d.x);
                    var tri = new[] { d * 0.74f + t * 0.13f, d * 0.74f - t * 0.13f, d * 0.99f };
                    r.Fill(p => Poly(p, tri), Hex("E23A22"), 2f);
                }
            }

            r.Fill(p => p.magnitude - 0.84f, outline, 2f);
            r.Fill(p => p.magnitude - 0.75f, skin, 2f);
            // Sombra en media luna abajo a la derecha
            r.Fill(p => Mathf.Max(p.magnitude - 0.75f, -((p - new Vector2(-0.1f, 0.12f)).magnitude - 0.71f)), shade, 2f);

            Color ink = Hex("1C1414");
            if (mood == 0)
            {
                r.Fill(p => Ellipse(p, new Vector2(-0.27f, 0.13f), 0.075f, 0.09f), ink, 2f);
                r.Fill(p => Ellipse(p, new Vector2(0.27f, 0.13f), 0.075f, 0.09f), ink, 2f);
                r.Fill(p => Circle(p, new Vector2(-0.25f, 0.16f), 0.022f), Color.white, 2f);
                r.Fill(p => Circle(p, new Vector2(0.29f, 0.16f), 0.022f), Color.white, 2f);
                r.Fill(p => Ellipse(p, new Vector2(-0.5f, -0.1f), 0.16f, 0.09f), Hex("F0727E"), 2f);
                r.Fill(p => Ellipse(p, new Vector2(0.5f, -0.1f), 0.16f, 0.09f), Hex("F0727E"), 2f);
            }
            else
            {
                foreach (float s in new[] { -0.3f, 0.3f })
                {
                    Vector2 c = new Vector2(s, 0.1f);
                    Color eye = mood == 1 ? ink : Hex("F2EAF6");
                    r.Fill(p => Capsule(p, c + new Vector2(-0.1f, -0.1f), c + new Vector2(0.1f, 0.1f), 0.034f), eye, 2f);
                    r.Fill(p => Capsule(p, c + new Vector2(-0.1f, 0.1f), c + new Vector2(0.1f, -0.1f), 0.034f), eye, 2f);
                }
                r.Fill(p => Ellipse(p, new Vector2(0f, -0.36f), 0.17f, 0.16f), mood == 1 ? Hex("5A1212") : Hex("2E1A44"), 2f);
            }
            Save(r, path);
        }

        static void PaintDoor(string path)
        {
            var r = new Raster(192, 192);
            r.Fill(p => Box(p, Vector2.zero, new Vector2(0.96f, 0.96f), 0.14f), new Color(0.96f, 0.94f, 0.9f, 0.92f), 2f);
            // Letrero verde de salida
            r.Fill(p => Box(p, new Vector2(0f, 0.6f), new Vector2(0.56f, 0.2f), 0.04f) - 0.03f, Hex("2A1E1A"), 2f);
            r.Fill(p => Box(p, new Vector2(0f, 0.6f), new Vector2(0.56f, 0.2f), 0.04f), Hex("2FA84A"), 2f);
            r.Fill(p => Box(p, new Vector2(0f, 0.6f), new Vector2(0.38f, 0.055f), 0.02f), new Color(1f, 1f, 1f, 0.92f), 2f);
            // Puerta
            r.Fill(p => Box(p, new Vector2(0.1f, -0.28f), new Vector2(0.5f, 0.56f), 0.03f) - 0.03f, Hex("2A1E1A"), 2f);
            r.Fill(p => Box(p, new Vector2(0.1f, -0.28f), new Vector2(0.5f, 0.56f), 0.03f), Hex("D9B27C"), 2f);
            // Carita de chocolate que se asoma
            r.Fill(p => Circle(p, new Vector2(-0.3f, -0.34f), 0.36f) - 0.025f, Hex("1E1412"), 2f);
            r.Fill(p => Circle(p, new Vector2(-0.3f, -0.34f), 0.36f), Hex("5E3528"), 2f);
            r.Fill(p => Circle(p, new Vector2(-0.42f, -0.3f), 0.045f), Hex("F2E0B6"), 2f);
            r.Fill(p => Circle(p, new Vector2(-0.18f, -0.3f), 0.045f), Hex("F2E0B6"), 2f);
            Save(r, path);
        }

        static void PaintSkull(string path)
        {
            var r = new Raster(128, 128);
            Color outline = Hex("2A1A18");
            r.Fill(p => Capsule(p, new Vector2(-0.62f, 0.34f), new Vector2(-0.14f, 0.34f), 0.2f) - 0.04f, outline);
            r.Fill(p => Capsule(p, new Vector2(-0.62f, 0.34f), new Vector2(-0.14f, 0.34f), 0.2f), Hex("EFB32A"));
            r.Fill(p => Circle(p, new Vector2(0.18f, 0.06f), 0.62f) - 0.05f, outline);
            r.Fill(p => Circle(p, new Vector2(0.18f, 0.06f), 0.62f), Hex("F4E7DC"));
            r.Fill(p => Box(p, new Vector2(0.18f, -0.56f), new Vector2(0.3f, 0.24f), 0.08f) - 0.05f, outline);
            r.Fill(p => Box(p, new Vector2(0.18f, -0.56f), new Vector2(0.3f, 0.24f), 0.08f), Hex("F4E7DC"));
            r.Fill(p => Circle(p, new Vector2(-0.04f, 0.0f), 0.17f), Hex("C9202A"));
            r.Fill(p => Circle(p, new Vector2(0.4f, 0.0f), 0.17f), Hex("C9202A"));
            Save(r, path);
        }

        /// <summary>Copia un ícono renderizado agregándole un borde oscuro, como los del juego.</summary>
        public static void OutlineIcon(string source, string destination, int radius, Color outline)
        {
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            src.LoadImage(File.ReadAllBytes(source));
            int w = src.width, h = src.height;
            Color[] px = src.GetPixels();
            var result = new Color[w * h];
            var offsets = new List<(int x, int y, float d)>();
            for (int oy = -radius - 1; oy <= radius + 1; oy++)
                for (int ox = -radius - 1; ox <= radius + 1; ox++)
                {
                    float d = Mathf.Sqrt(ox * ox + oy * oy);
                    if (d <= radius + 1f) offsets.Add((ox, oy, d));
                }

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float cover = 0f;
                    foreach (var o in offsets)
                    {
                        int nx = x + o.x, ny = y + o.y;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        float a = px[ny * w + nx].a * Mathf.Clamp01(radius + 1f - o.d);
                        if (a > cover) cover = a;
                    }
                    Color top = px[y * w + x];
                    float outA = top.a + cover * (1f - top.a);
                    Color c = outA > 0f ? (top * top.a + outline * cover * (1f - top.a)) / outA : outline;
                    c.a = outA;
                    result[y * w + x] = c;
                }
            UnityEngine.Object.DestroyImmediate(src);
            Save(result, w, h, destination);
        }

        static void PaintHitX(string path)
        {
            var r = new Raster(128, 128);
            foreach (var d in new[] { new Vector2(1f, 1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) })
            {
                Vector2 a = d * 0.26f, b = d * 0.66f;
                r.Fill(p => Capsule(p, a, b, 0.055f) - 0.03f, new Color(0f, 0f, 0f, 0.6f));
                r.Fill(p => Capsule(p, a, b, 0.055f), Color.white);
            }
            Save(r, path);
        }

        static void PaintDiamond(string path)
        {
            var r = new Raster(64, 64);
            var outer = new[] { new Vector2(0f, -0.95f), new Vector2(0.92f, 0.1f), new Vector2(0.55f, 0.72f), new Vector2(-0.55f, 0.72f), new Vector2(-0.92f, 0.1f) };
            r.Fill(p => Poly(p, outer) - 0.03f, Hex("10353F"));
            r.Fill(p => Poly(p, outer), Hex("3CC6DA"));
            r.Fill(p => Capsule(p, new Vector2(-0.24f, 0.28f), new Vector2(0.24f, 0.28f), 0.09f), Color.white);
            r.Fill(p => Capsule(p, new Vector2(-0.24f, 0.28f), new Vector2(0.24f, -0.22f), 0.09f), Color.white);
            r.Fill(p => Capsule(p, new Vector2(0.24f, -0.22f), new Vector2(-0.24f, -0.22f), 0.09f), Color.white);
            Save(r, path);
        }

        static void PaintTag(string path)
        {
            var r = new Raster(128, 128);
            var shape = new[] { new Vector2(-0.82f, 0.05f), new Vector2(-0.05f, 0.82f), new Vector2(0.72f, 0.72f), new Vector2(0.82f, -0.05f), new Vector2(0.05f, -0.82f) };
            r.Fill(p => Poly(p, shape), Color.white);
            Save(r, path);
        }

        /// <summary>Cruz de curación del Medic: blanca, con un corazón verde al centro.</summary>
        static void PaintHeal(string path)
        {
            var r = new Raster(128, 128);
            r.Fill(p => Mathf.Min(Box(p, Vector2.zero, new Vector2(0.26f, 0.8f), 0.12f), Box(p, Vector2.zero, new Vector2(0.8f, 0.26f), 0.12f)), new Color(0.97f, 1f, 0.98f));
            r.Fill(p =>
            {
                Vector2 q = new Vector2(Mathf.Abs(p.x), p.y + 0.06f);
                float lobe = Circle(q, new Vector2(0.1f, 0.06f), 0.11f);
                float tip = Poly(p, new[] { new Vector2(-0.2f, 0.02f), new Vector2(0.2f, 0.02f), new Vector2(0f, -0.24f) });
                return Mathf.Min(lobe, tip);
            }, Hex("3FC46A"));
            Save(r, path);
        }

        /// <summary>Cuerpo de un aliado: fantasmita blanco con una cruz verde (el médico lo puede revivir).</summary>
        static void PaintBodyAlly(string path)
        {
            var r = new Raster(128, 128);
            System.Func<Vector2, float> ghost = p =>
            {
                float d = Circle(p, new Vector2(-0.12f, 0.22f), 0.42f);
                d = SMin(d, Box(p, new Vector2(-0.12f, -0.22f), new Vector2(0.42f, 0.42f), 0.02f), 0.05f);
                // Borde de abajo ondulado
                float wave = Circle(p, new Vector2(-0.4f, -0.66f), 0.16f);
                wave = Mathf.Min(wave, Circle(p, new Vector2(-0.12f, -0.66f), 0.16f));
                wave = Mathf.Min(wave, Circle(p, new Vector2(0.16f, -0.66f), 0.16f));
                return Mathf.Max(d, -wave);
            };
            r.Fill(p => ghost(p) - 0.05f, Hex("2A2226"));
            r.Fill(ghost, Hex("FBFAF6"));
            foreach (float s in new[] { -0.26f, 0.02f })
                r.Fill(p => Ellipse(p, new Vector2(s, 0.26f), 0.065f, 0.1f), Hex("2A2226"));
            Vector2 c = new Vector2(0.5f, -0.48f);
            r.Fill(p => Circle(p, c, 0.36f), Hex("2A2226"));
            r.Fill(p => Circle(p, c, 0.3f), Hex("F2C230"));
            r.Fill(p => Mathf.Min(Box(p, c, new Vector2(0.07f, 0.2f), 0.02f), Box(p, c, new Vector2(0.2f, 0.07f), 0.02f)), Hex("2FA84A"));
            Save(r, path);
        }

        /// <summary>Cuerpo de un rival: diana roja. Si le disparas se destruye y su médico ya no lo puede revivir.</summary>
        static void PaintBodyEnemy(string path)
        {
            var r = new Raster(128, 128);
            r.Fill(p => p.magnitude - 0.9f, Hex("FBF6EE"));
            r.Fill(p => Mathf.Abs(p.magnitude - 0.62f) - 0.11f, Hex("D2353B"));
            r.Fill(p => p.magnitude - 0.27f, Hex("D2353B"));
            r.Fill(p => Mathf.Abs(p.magnitude - 0.9f) - 0.04f, Hex("4A2A2A"));
            Save(r, path);
        }

        static void PaintRoll(string path)
        {
            var r = new Raster(128, 128);
            r.Fill(p => p.magnitude - 0.62f, new Color(0.96f, 0.98f, 1f));
            r.Fill(p => Mathf.Max(Mathf.Abs(p.magnitude - 0.8f) - 0.07f, -(p.y + p.x * 0.2f)), new Color(0.55f, 0.95f, 1f));
            r.Fill(p => Ellipse(p, new Vector2(0.16f, 0.1f), 0.1f, 0.2f), Hex("48BFD8"));
            Save(r, path);
        }

        /// <summary>Salpicadura de pantalla: charcos en esquinas y bordes, y chorros que bajan desde arriba.</summary>
        static void PaintScreenSplat(string path, int seed, Color color, bool drips)
        {
            const int W = 1280, H = 720;
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            float aspect = W / (float)H;

            var blobs = new List<(Vector2 c, float r)>();
            void Edge(Vector2 c, float size, int count)
            {
                blobs.Add((c, size));
                for (int i = 0; i < count; i++)
                {
                    float a = R() * Mathf.PI * 2f;
                    float d = size * Mathf.Lerp(0.7f, 1.7f, R());
                    blobs.Add((c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d, size * Mathf.Lerp(0.1f, 0.34f, R())));
                }
            }

            Edge(new Vector2(-aspect, -1f), 0.5f, 10);
            Edge(new Vector2(aspect, -1f), 0.46f, 10);
            Edge(new Vector2(-aspect, 0.15f), 0.2f, 7);
            Edge(new Vector2(aspect, 0.25f), 0.17f, 7);
            Edge(new Vector2(-aspect * 0.32f, -1.04f), 0.2f, 7);
            Edge(new Vector2(aspect * 0.42f, -1.04f), 0.18f, 7);
            Edge(new Vector2(aspect * 0.7f, 1.02f), 0.2f, 6);
            Edge(new Vector2(-aspect * 0.72f, 1.04f), 0.14f, 6);

            var drops = new List<(Vector2 a, Vector2 b, float r)>();
            if (drips)
            {
                for (int i = 0; i < 9; i++)
                {
                    float x = Mathf.Lerp(-aspect * 0.95f, aspect * 0.95f, (i + R() * 0.8f) / 9f);
                    if (Mathf.Abs(x) < 0.35f) continue;
                    float len = Mathf.Lerp(0.2f, 0.72f, R());
                    drops.Add((new Vector2(x, 1.05f), new Vector2(x, 1.05f - len), Mathf.Lerp(0.009f, 0.016f, R())));
                }
            }

            var px = new Color[W * H];
            float scale = H * 0.5f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f - W * 0.5f) / scale, (y + 0.5f - H * 0.5f) / scale);
                    float d = 10f;
                    foreach (var b in blobs) d = SMin(d, Circle(p, b.c, b.r), 0.035f);
                    foreach (var dr in drops)
                    {
                        d = SMin(d, Capsule(p, dr.a, dr.b, dr.r), 0.02f);
                        d = Mathf.Min(d, Circle(p, dr.b, dr.r * 2.1f));
                    }
                    float cov = Mathf.Clamp01(0.5f - d * scale / 1.3f);
                    Color c = color;
                    // Sombreado leve para que parezca líquido y no una mancha plana
                    c = Color.Lerp(c, c * 0.84f, Mathf.Clamp01(1f + d * 18f) * 0.5f);
                    c.a = cov;
                    px[y * W + x] = c;
                }
            Save(px, W, H, path);
        }

        // ------------------------------------------------------------ guardar

        static void Save(Raster r, string path) => Save(r.Px, r.W, r.H, path);

        static void Save(Color[] px, int w, int h, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // Evita halos oscuros al filtrar: los píxeles transparentes conservan color claro
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply(false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
