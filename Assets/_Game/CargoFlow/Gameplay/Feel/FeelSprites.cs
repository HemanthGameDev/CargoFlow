using UnityEngine;

namespace CargoFlow.Gameplay.Feel
{
    /// <summary>Small UI sprites drawn in code at start-up, so the HUD needs no image assets: a star and a speaker.</summary>
    public static class FeelSprites
    {
        private static Sprite _star, _circle;

        /// <summary>A five-pointed star, white (tint it with Image.color), anti-aliased.</summary>
        public static Sprite Star
        {
            get
            {
                if (_star == null) _star = Make("CF_Star", 128, StarCoverage);
                return _star;
            }
        }

        /// <summary>A filled circle, for round buttons.</summary>
        public static Sprite Circle
        {
            get
            {
                if (_circle == null) _circle = Make("CF_Circle", 96, (x, y) => x * x + y * y <= 0.92f * 0.92f);
                return _circle;
            }
        }

        private static bool StarCoverage(float x, float y)
        {
            // point in a star polygon with 10 vertices, outer radius 0.95, inner 0.42, a point straight up
            const int points = 5;
            bool inside = false;
            Vector2 p = new Vector2(x, y + 0.06f);
            Vector2 prev = Vertex(2 * points - 1, points);
            for (int i = 0; i < 2 * points; i++)
            {
                Vector2 v = Vertex(i, points);
                if ((v.y > p.y) != (prev.y > p.y) && p.x < (prev.x - v.x) * (p.y - v.y) / (prev.y - v.y) + v.x) inside = !inside;
                prev = v;
            }
            return inside;
        }

        private static Vector2 Vertex(int i, int points)
        {
            float r = i % 2 == 0 ? 0.95f : 0.42f;
            float a = Mathf.PI * 0.5f + i * Mathf.PI / points;
            return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
        }

        private static Sprite Make(string name, int size, System.Func<float, float, bool> covered)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            const int samples = 4; // 4x4 supersampling for smooth edges
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < samples; sy++)
                        for (int sx = 0; sx < samples; sx++)
                        {
                            float x = ((px + (sx + 0.5f) / samples) / size) * 2f - 1f;
                            float y = ((py + (sy + 0.5f) / samples) / size) * 2f - 1f;
                            if (covered(x, y)) hits++;
                        }
                    byte a = (byte)(255 * hits / (samples * samples));
                    pixels[py * size + px] = new Color32(255, 255, 255, a);
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
