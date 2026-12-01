using UnityEngine;
using UnityEngine.EventSystems;

namespace MinatoTag
{
    public class UIButtonBounce : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private Vector3 _baseScale = Vector3.one;
        private Vector3 _targetScale = Vector3.one;
        private bool _init;

        private void Awake()
        {
            _baseScale = transform.localScale;
            _targetScale = _baseScale;
            _init = true;
        }

        private void OnDisable()
        {
            if (_init) transform.localScale = _baseScale;
            _targetScale = _baseScale;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _targetScale = _baseScale * 0.90f;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _targetScale = _baseScale;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _targetScale = _baseScale;
        }

        private void Update()
        {
            transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime));
        }
    }

    public static class ProceduralUISprites
    {
        public static Sprite CreateRoundedPill(int width, int height, float cornerRadius, float borderPx = 2.5f, bool glossy = true, float shadowPx = 6f)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[width * height];
            float halfW = width * 0.5f - shadowPx - 1f;
            float halfH = height * 0.5f - shadowPx - 1f;
            float r = Mathf.Min(cornerRadius, Mathf.Min(halfW, halfH));
            Vector2 boxHalf = new Vector2(Mathf.Max(0f, halfW - r), Mathf.Max(0f, halfH - r));

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float px = (x + 0.5f) - width * 0.5f;
                    float py = (y + 0.5f) - height * 0.5f;
                    float d = SdRoundedBox(new Vector2(px, py), boxHalf, r);

                    // Soft drop shadow offset slightly downward
                    float ds = SdRoundedBox(new Vector2(px, py + 2.5f), boxHalf, r);
                    float shadowA = ds > 0f ? Mathf.Clamp01(1f - ds / Mathf.Max(1f, shadowPx)) * 0.34f : 0.34f;

                    float bodyA = Mathf.Clamp01(0.75f - d);
                    float ny = (py + halfH) / Mathf.Max(1f, halfH * 2f); // 0 bottom -> 1 top

                    // Subtle glossy sheen and rim highlight
                    float topGloss = glossy ? Mathf.SmoothStep(0.45f, 0.96f, ny) * 0.14f : 0f;
                    float rim = (d > -borderPx - 0.8f && d < 0.6f)
                        ? Mathf.Clamp01(1f - Mathf.Abs(d + borderPx * 0.5f) / (borderPx * 0.65f))
                        : 0f;

                    float shade = Mathf.Clamp01(0.92f + 0.08f * ny + topGloss + rim * 0.25f);
                    float alpha = Mathf.Max(bodyA, shadowA);
                    if (bodyA < 0.05f)
                    {
                        // Outer soft shadow region
                        pixels[y * width + x] = new Color(0f, 0.04f, 0.12f, shadowA);
                    }
                    else
                    {
                        Color c = new Color(shade, shade, shade, 1f);
                        c = Color.Lerp(c, Color.white, rim * 0.55f);
                        c.a = alpha;
                        pixels[y * width + x] = c;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            float b = Mathf.Min(width * 0.45f, shadowPx + r + 2f);
            float bh = Mathf.Min(height * 0.45f, shadowPx + r + 2f);
            return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, bh, b, bh));
        }

        public static Sprite CreateCircleButton(int size = 144, float borderPx = 3.5f, bool glossy = true)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];
            float pad = 8f;
            float radius = size * 0.5f - pad;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) - size * 0.5f;
                    float py = (y + 0.5f) - size * 0.5f;
                    float dist = Mathf.Sqrt(px * px + py * py) - radius;
                    float distShadow = Mathf.Sqrt(px * px + (py + 3.0f) * (py + 3.0f)) - radius;
                    float shadowA = distShadow > 0f ? Mathf.Clamp01(1f - distShadow / pad) * 0.40f : 0.40f;

                    float bodyA = Mathf.Clamp01(0.75f - dist);
                    if (bodyA < 0.04f)
                    {
                        pixels[y * size + x] = new Color(0f, 0.05f, 0.14f, shadowA);
                    }
                    else
                    {
                        float ny = (py + radius) / (2f * radius);
                        float specular = glossy ? Mathf.SmoothStep(0.55f, 0.95f, ny) * (1f - Mathf.Clamp01(Mathf.Abs(px) / (radius * 0.85f))) * 0.24f : 0f;
                        float rim = (dist > -borderPx - 0.8f && dist < 0.7f)
                            ? Mathf.Clamp01(1f - Mathf.Abs(dist + borderPx * 0.45f) / (borderPx * 0.65f))
                            : 0f;
                        float shade = Mathf.Clamp01(0.88f + 0.12f * ny + specular);
                        Color col = new Color(shade, shade, shade, 1f);
                        col = Color.Lerp(col, Color.white, rim * 0.75f);
                        col.a = Mathf.Max(bodyA, shadowA);
                        pixels[y * size + x] = col;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateRadialRing(int size = 144, float innerRatio = 0.78f, float outerRatio = 0.94f)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];
            float maxR = size * 0.5f;
            float rIn = maxR * innerRatio;
            float rOut = maxR * outerRatio;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) - maxR;
                    float py = (y + 0.5f) - maxR;
                    float d = Mathf.Sqrt(px * px + py * py);
                    float aIn = Mathf.Clamp01((d - rIn) * 0.9f + 0.5f);
                    float aOut = Mathf.Clamp01((rOut - d) * 0.9f + 0.5f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Min(aIn, aOut));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateJoystickBase(int size = 192)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            float rMax = size * 0.46f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) - size * 0.5f;
                    float py = (y + 0.5f) - size * 0.5f;
                    float d = Mathf.Sqrt(px * px + py * py);
                    float discA = Mathf.Clamp01(0.7f - (d - rMax)) * 0.22f;
                    float outerRing = Mathf.Clamp01(1f - Mathf.Abs(d - (rMax - 3f)) * 0.42f) * 0.65f;
                    float innerRing = Mathf.Clamp01(1f - Mathf.Abs(d - rMax * 0.52f) * 0.5f) * 0.22f;

                    float cross = 0f;
                    if (d > rMax * 0.62f && d < rMax * 0.85f)
                    {
                        if (Mathf.Abs(px) < 2.2f || Mathf.Abs(py) < 2.2f) cross = 0.38f;
                    }

                    float a = Mathf.Clamp01(Mathf.Max(discA, Mathf.Max(outerRing, Mathf.Max(innerRing, cross))));
                    pixels[y * size + x] = new Color(0.92f, 0.98f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateJoystickKnob(int size = 96)
        {
            return CreateCircleButton(size, 3.0f, true);
        }

        public static Sprite CreateIconPlay(int size = 72)
        {
            return RenderSDF(size, delegate (Vector2 p)
            {
                // Rounded equilateral triangle pointing right
                float x = p.x - 0.06f;
                float y = Mathf.Abs(p.y);
                return Mathf.Max(-x - 0.42f, (x + 0.42f) * 0.55f + y - 0.50f);
            });
        }

        public static Sprite CreateIconJump(int size = 72)
        {
            return RenderSDF(size, delegate (Vector2 p)
            {
                float head = SdTriangleUp(p - new Vector2(0f, 0.14f), 0.44f, 0.42f);
                float stem = SdRoundedBox(p - new Vector2(0f, -0.22f), new Vector2(0.11f, 0.24f), 0.04f);
                return Mathf.Min(head, stem);
            });
        }

        public static Sprite CreateIconSuperJump(int size = 72)
        {
            return RenderSDF(size, delegate (Vector2 p)
            {
                float top = SdChevron(p - new Vector2(0f, 0.22f), 0.46f, 0.12f);
                float bot = SdChevron(p - new Vector2(0f, -0.14f), 0.46f, 0.12f);
                return Mathf.Min(top, bot);
            });
        }

        public static Sprite CreateIconDash(int size = 72)
        {
            return RenderSDF(size, delegate (Vector2 p)
            {
                // Sleek double-right speed arrows
                float r1 = SdChevronRight(p - new Vector2(0.18f, 0f), 0.36f, 0.11f);
                float r2 = SdChevronRight(p - new Vector2(-0.18f, 0f), 0.36f, 0.11f);
                return Mathf.Min(r1, r2);
            });
        }

        public static Sprite CreateIconFly(int size = 72)
        {
            return RenderSDF(size, delegate (Vector2 p)
            {
                // Twin stylized wings + center crest
                Vector2 q = new Vector2(Mathf.Abs(p.x), p.y);
                float w1 = SdCapsule(q, new Vector2(0.08f, -0.10f), new Vector2(0.62f, 0.34f), 0.085f);
                float w2 = SdCapsule(q, new Vector2(0.08f, -0.20f), new Vector2(0.48f, 0.04f), 0.075f);
                float body = SdCapsule(p, new Vector2(0f, -0.32f), new Vector2(0f, 0.28f), 0.08f);
                return Mathf.Min(body, Mathf.Min(w1, w2));
            });
        }

        public static Sprite CreateIconCar(int size = 72)
        {
            return RenderSDF(size, delegate (Vector2 p)
            {
                float hull = SdRoundedBox(p - new Vector2(0f, -0.08f), new Vector2(0.54f, 0.18f), 0.08f);
                float cabin = SdRoundedBox(p - new Vector2(-0.02f, 0.14f), new Vector2(0.32f, 0.16f), 0.10f);
                float wL = (p - new Vector2(-0.30f, -0.28f)).magnitude - 0.13f;
                float wR = (p - new Vector2(0.30f, -0.28f)).magnitude - 0.13f;
                return Mathf.Min(Mathf.Min(hull, cabin), Mathf.Min(wL, wR));
            });
        }

        public static Sprite CreateIconBike(int size = 72)
        {
            return RenderSDF(size, delegate (Vector2 p)
            {
                float wL = Mathf.Abs((p - new Vector2(-0.36f, -0.18f)).magnitude - 0.20f) - 0.055f;
                float wR = Mathf.Abs((p - new Vector2(0.36f, -0.18f)).magnitude - 0.20f) - 0.055f;
                float f1 = SdCapsule(p, new Vector2(-0.36f, -0.18f), new Vector2(-0.05f, 0.14f), 0.045f);
                float f2 = SdCapsule(p, new Vector2(-0.05f, 0.14f), new Vector2(0.24f, 0.16f), 0.045f);
                float f3 = SdCapsule(p, new Vector2(0.20f, 0.26f), new Vector2(0.36f, -0.18f), 0.045f);
                return Mathf.Min(Mathf.Min(wL, wR), Mathf.Min(f1, Mathf.Min(f2, f3)));
            });
        }

        public static Sprite CreateIconOni(int size = 72)
        {
            return RenderSDF(size, delegate (Vector2 p)
            {
                float head = (p - new Vector2(0f, -0.06f)).magnitude - 0.34f;
                Vector2 q = new Vector2(Mathf.Abs(p.x), p.y);
                float horn = SdCapsule(q, new Vector2(0.18f, 0.18f), new Vector2(0.32f, 0.50f), 0.075f);
                return Mathf.Min(head, horn);
            });
        }

        private static Sprite RenderSDF(int size, System.Func<Vector2, float> sdf)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            float inv = 2f / size;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) * inv - 1f, (y + 0.5f) * inv - 1f);
                    float d = sdf(p);
                    float a = Mathf.Clamp01(0.5f - d * (size * 0.42f));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static float SdRoundedBox(Vector2 p, Vector2 b, float r)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - b;
            Vector2 qMax = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f));
            return qMax.magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        private static float SdCapsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-5f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude - r;
        }

        private static float SdTriangleUp(Vector2 p, float halfW, float h)
        {
            float ax = Mathf.Abs(p.x);
            return Mathf.Max(-p.y - h * 0.35f, p.y * halfW + ax * h - halfW * h * 0.65f);
        }

        private static float SdChevron(Vector2 p, float span, float thick)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x), p.y);
            return SdCapsule(q, new Vector2(0f, 0.16f), new Vector2(span, -0.16f), thick);
        }

        private static float SdChevronRight(Vector2 p, float span, float thick)
        {
            Vector2 q = new Vector2(p.x, Mathf.Abs(p.y));
            return SdCapsule(q, new Vector2(0.14f, 0f), new Vector2(-0.14f, span), thick);
        }
    }
}
