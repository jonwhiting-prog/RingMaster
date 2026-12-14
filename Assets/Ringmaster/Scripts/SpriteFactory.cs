using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ringmaster
{
    /// Draws all placeholder art in code, so the project needs no image files.
    /// Shapes are described in "logical pixels" (the game is 600 tall), y pointing down.
    /// Swap these for real sprites later.
    public static class SpriteFactory
    {
        const int S = 3; // texture pixels per logical pixel (keeps edges sharp on phones)
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static Material material;

        public static Material Material
        {
            get
            {
                if (material == null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                    if (shader == null) shader = Shader.Find("Sprites/Default");
                    material = new Material(shader);
                }
                return material;
            }
        }

        public static SpriteRenderer Make(Transform parent, Sprite sprite, Color color, int order, string name = "sprite")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            sr.sharedMaterial = Material;
            return sr;
        }

        static Sprite Cached(string key, Func<Sprite> build)
        {
            if (!cache.TryGetValue(key, out var s))
            {
                s = build();
                cache[key] = s;
            }
            return s;
        }

        static float Cover(float sd) => Mathf.Clamp01(0.5f - sd * S);

        static Sprite Raster(float w, float h, Func<Vector2, float> alphaAt)
        {
            int tw = Mathf.CeilToInt(w * S), th = Mathf.CeilToInt(h * S);
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[tw * th];
            for (int j = 0; j < th; j++)
            {
                float y = h / 2f - (j + 0.5f) / S;
                for (int i = 0; i < tw; i++)
                {
                    float x = (i + 0.5f) / S - w / 2f;
                    float a = alphaAt(new Vector2(x, y));
                    px[j * tw + i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, tw, th), new Vector2(0.5f, 0.5f), 100f * S);
        }

        // ---------- geometry ----------

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 e = b - a, w = p - a;
            float t = Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(1e-6f, Vector2.Dot(e, e)));
            return (w - e * t).magnitude;
        }

        static float PolySD(Vector2 p, Vector2[] poly)
        {
            float d = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                d = Mathf.Min(d, SegDist(p, a, b));
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside ? -d : d;
        }

        static float LineDist(Vector2 p, List<Vector2> pts)
        {
            float d = float.MaxValue;
            for (int i = 1; i < pts.Count; i++) d = Mathf.Min(d, SegDist(p, pts[i - 1], pts[i]));
            return d;
        }

        static float ArcDist(Vector2 p, Vector2 c, float r, float a0, float a1)
        {
            Vector2 q = p - c;
            float ang = Mathf.Atan2(q.y, q.x);
            if (ang < 0f) ang += Mathf.PI * 2f;
            if (ang >= a0 && ang <= a1) return Mathf.Abs(q.magnitude - r);
            Vector2 e0 = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r;
            Vector2 e1 = c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r;
            return Mathf.Min((p - e0).magnitude, (p - e1).magnitude);
        }

        static Vector2[] CirclePoly(float r, int n = 64)
        {
            var pts = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * 2f * i / n;
                pts[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            return pts;
        }

        static Vector2 Cubic(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }

        public static Vector2[] StarPoly(float s)
        {
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float rr = i % 2 == 1 ? s * 0.45f : s;
                float a = -Mathf.PI / 2f + i * Mathf.PI / 5f;
                pts[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
            }
            return pts;
        }

        static Vector2[] ShapePoly(string kind)
        {
            switch (kind)
            {
                case "square":
                    return new[] { new Vector2(-21.6f, -21.6f), new Vector2(21.6f, -21.6f), new Vector2(21.6f, 21.6f), new Vector2(-21.6f, 21.6f) };
                case "triangle":
                    return new[] { new Vector2(27.6f, 0f), new Vector2(-20.4f, -24f), new Vector2(-20.4f, 24f) };
                default:
                    return CirclePoly(24f);
            }
        }

        // ---------- sprites ----------

        /// White disc, radius 32 logical px. Scale it for other sizes.
        public static Sprite Disc => Cached("disc", () => Raster(68, 68, p => Cover(p.magnitude - 32f)));

        /// White circle outline, radius 50, 6 wide.
        public static Sprite RingCircle => Cached("ringc", () => Raster(116, 116, p => Cover(Mathf.Abs(p.magnitude - 50f) - 3f)));

        /// 4 x 4 logical pixel white square. Scale it to make rectangles.
        public static Sprite Pixel => Cached("pixel", () => Raster(4, 4, p => 1f));

        /// Vertical gradient strip: opaque at the top, clear at the bottom.
        public static Sprite Gradient => Cached("grad", () =>
        {
            var tex = new Texture2D(1, 64, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[64];
            for (int j = 0; j < 64; j++) px[j] = new Color32(255, 255, 255, (byte)(255f * j / 63f));
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 1, 64), new Vector2(0.5f, 0.5f), 64f);
        });

        public static Sprite Star => Cached("star", () => { var poly = StarPoly(10f); return Raster(24, 24, p => Cover(PolySD(p, poly))); });

        public static Sprite HoopOutline => Cached("hoopo", () => HoopRaster(13f));
        public static Sprite HoopRing => Cached("hoopr", () => HoopRaster(9f));

        static Sprite HoopRaster(float width)
        {
            float a = 17f, b = GameData.HoopRadius;
            return Raster(2f * (a + 10f), 2f * (b + 10f), p =>
            {
                float f = (p.x * p.x) / (a * a) + (p.y * p.y) / (b * b) - 1f;
                float gx = 2f * p.x / (a * a), gy = 2f * p.y / (b * b);
                float g = Mathf.Max(1e-4f, Mathf.Sqrt(gx * gx + gy * gy));
                return Cover(Mathf.Abs(f / g) - width / 2f);
            });
        }

        /// Hoop icon drawn white at size 10; tint and scale it.
        public static Sprite Icon(string type) => Cached("icon-" + type, () =>
        {
            const float s = 10f;
            switch (type)
            {
                case "fire":
                {
                    var pts = new List<Vector2>();
                    Vector2 top = new Vector2(0, -s), bottom = new Vector2(0, s);
                    for (int i = 0; i <= 12; i++) pts.Add(Cubic(top, new Vector2(s * 0.95f, -s * 0.1f), new Vector2(s * 0.75f, s), bottom, i / 12f));
                    for (int i = 1; i < 12; i++) pts.Add(Cubic(bottom, new Vector2(-s * 0.75f, s), new Vector2(-s * 0.95f, -s * 0.1f), top, i / 12f));
                    var poly = pts.ToArray();
                    return Raster(24, 24, p => Cover(PolySD(p, poly)));
                }
                case "water":
                {
                    var pts = new List<Vector2> { new Vector2(0, -s) };
                    Vector2 c = new Vector2(0, s * 0.32f);
                    for (int i = 0; i <= 14; i++)
                    {
                        float a = -0.3f + (Mathf.PI + 0.6f) * i / 14f;
                        pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s * 0.62f);
                    }
                    var poly = pts.ToArray();
                    return Raster(24, 24, p => Cover(PolySD(p, poly)));
                }
                case "wind":
                {
                    var pts = new List<Vector2>();
                    for (float a = 0f; a <= Mathf.PI * 3.2f; a += 0.15f)
                    {
                        float rr = s * (1f - a / (Mathf.PI * 3.6f));
                        pts.Add(new Vector2(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr * 0.9f));
                    }
                    return Raster(24, 24, p => Cover(LineDist(p, pts) - s * 0.14f));
                }
                default:
                {
                    var poly = StarPoly(s);
                    return Raster(24, 24, p => Cover(PolySD(p, poly)));
                }
            }
        });

        public static Sprite Body(string kind) => Cached("body-" + kind, () =>
        {
            var poly = ShapePoly(kind);
            return Raster(64, 64, p => Cover(PolySD(p, poly)));
        });

        public static Sprite Border(string kind) => Cached("border-" + kind, () =>
        {
            var poly = ShapePoly(kind);
            return Raster(64, 64, p => Cover(Mathf.Abs(PolySD(p, poly)) - 1.5f));
        });

        public static Sprite Face(string kind, bool oops) => Cached("face-" + kind + oops, () =>
        {
            float ex = kind == "triangle" ? -2f : 4f;
            Vector2 e1 = new Vector2(ex, -6f), e2 = new Vector2(ex + 11f, -6f);
            return Raster(64, 64, p =>
            {
                float eyes = Mathf.Max(Cover((p - e1).magnitude - 3.5f), Cover((p - e2).magnitude - 3.5f));
                float mouth = oops
                    ? Cover(ArcDist(p, new Vector2(ex + 5.5f, 9f), 4f, Mathf.PI, Mathf.PI * 2f) - 1.25f)
                    : Cover(ArcDist(p, new Vector2(ex + 5.5f, 3f), 6f, 0.2f, Mathf.PI - 0.2f) - 1.25f);
                return Mathf.Max(eyes, mouth);
            });
        });
    }
}
