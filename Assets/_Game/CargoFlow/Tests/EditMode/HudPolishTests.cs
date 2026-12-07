using CargoFlow.Gameplay;
using CargoFlow.Gameplay.UI;
using CargoFlow.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace CargoFlow.Tests
{
    /// <summary>The level card (number only, hint bulb) and the piece pictures sitting in the middle of their buttons.</summary>
    public class HudPolishTests
    {
        [TestCase("LEVEL 07 — SORT IT OUT", "LEVEL 7")]
        [TestCase("LEVEL 01  -  First Delivery", "LEVEL 1")]
        [TestCase("Level 12 — Night Shift", "LEVEL 12")]
        [TestCase("LEVEL 10", "LEVEL 10")]
        [TestCase("Diverter test bench", "Diverter test bench")]
        [TestCase("", "")]
        public void ShortTitle_KeepsOnlyTheLevelNumber(string title, string expected)
        {
            Assert.AreEqual(expected, PlanHud.ShortTitle(title));
        }

        [Test]
        public void ShortTitle_OfNull_IsEmpty()
        {
            Assert.AreEqual(string.Empty, PlanHud.ShortTitle(null));
        }

        [TestCase(PieceKind.Straight)]
        [TestCase(PieceKind.Corner)]
        [TestCase(PieceKind.TJunction)]
        [TestCase(PieceKind.CrossJunction)]
        [TestCase(PieceKind.Diverter)]
        [TestCase(PieceKind.Merger)]
        public void PiecePicture_FillsTheMiddleOfItsTile(PieceKind kind)
        {
            Texture2D texture = CozySkin.Piece(kind).texture;
            Vector2 min, max;
            Bounds(texture, out min, out max);
            Vector2 middle = (min + max) * 0.5f;
            var centre = new Vector2(texture.width * 0.5f, texture.height * 0.5f);
            // the drawn part is centred (to a few pixels), so a turned or mirrored picture stays in the button's middle
            Assert.Less(Vector2.Distance(middle, centre), texture.width * 0.06f, kind + " picture is off centre: " + middle);
        }

        [Test]
        public void HintBulb_IsDrawn()
        {
            Texture2D texture = CozySkin.Bulb.texture;
            Vector2 min, max;
            Bounds(texture, out min, out max);
            Assert.Greater(max.x - min.x, texture.width * 0.5f, "a bulb with rays spans most of its icon");
            Assert.Greater(max.y - min.y, texture.height * 0.6f);
        }

        private static void Bounds(Texture2D texture, out Vector2 min, out Vector2 max)
        {
            Color32[] pixels = Readable(texture).GetPixels32();
            min = new Vector2(float.MaxValue, float.MaxValue);
            max = new Vector2(float.MinValue, float.MinValue);
            for (int y = 0; y < texture.height; y++)
            for (int x = 0; x < texture.width; x++)
            {
                if (pixels[y * texture.width + x].a < 128) continue;
                min = Vector2.Min(min, new Vector2(x, y));
                max = Vector2.Max(max, new Vector2(x + 1, y + 1));
            }
            Assert.Less(min.x, max.x, "nothing drawn");
        }

        // the HUD's sprites are uploaded non-readable to save memory: copy one through a render texture to look at it
        private static Texture2D Readable(Texture2D texture)
        {
            RenderTexture rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(texture, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            return copy;
        }
    }
}
