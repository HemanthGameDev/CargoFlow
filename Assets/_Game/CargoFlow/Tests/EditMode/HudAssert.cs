using CargoFlow.Gameplay;
using CargoFlow.Simulation;
using CargoFlow.Simulation.Planning;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CargoFlow.Tests
{
    /// <summary>
    /// Reads the icon-first tool tiles: the word under the picture, the count badge, and which way the drawn piece
    /// points (its drawn input is at the bottom, a merger's drawn output at the top, a corner's drawn exit to the right).
    /// </summary>
    internal static class HudAssert
    {
        public static string Label(PlanHud hud, string button)
        {
            return hud.transform.Find("SafeArea/Tray/PlanRow/" + button + "/Label").GetComponent<Text>().text;
        }

        public static bool Selected(PlanHud hud, string button)
        {
            return hud.transform.Find("SafeArea/Tray/PlanRow/" + button).GetComponent<Outline>().enabled;
        }

        /// <summary>The tile shows the piece's short name and how many are left on its badge.</summary>
        public static void Tile(PlanHud hud, PlanTool tool, string button, string name, int left)
        {
            Assert.AreEqual(name, Label(hud, button), button + " name");
            Assert.AreEqual(PlanHud.CountText(left), hud.ToolCount(tool), button + " count badge");
        }

        /// <summary>The picture is turned so parcels come in from <paramref name="entry"/>.</summary>
        public static void Enters(PlanHud hud, PlanTool tool, Side entry)
        {
            Points(hud, tool, Vector2.down, entry, "input");
        }

        /// <summary>The picture is turned so parcels leave towards <paramref name="exit"/>.</summary>
        public static void Leaves(PlanHud hud, PlanTool tool, Side exit)
        {
            PieceKind kind = PlanSession.KindOf(tool);
            Vector2 drawn = kind == PieceKind.Corner ? Vector2.right : Vector2.up;
            Points(hud, tool, drawn, exit, "output");
        }

        private static void Points(PlanHud hud, PlanTool tool, Vector2 drawn, Side side, string what)
        {
            RectTransform picture = hud.ToolPicture(tool);
            Assert.IsNotNull(picture, tool + " has a picture");
            Vector3 v = picture.localRotation * Vector3.Scale(picture.localScale, drawn);
            Vector2 want = Direction(side);
            Assert.AreEqual(want.x, v.x, 0.01f, tool + " " + what + " faces " + side);
            Assert.AreEqual(want.y, v.y, 0.01f, tool + " " + what + " faces " + side);
        }

        private static Vector2 Direction(Side side)
        {
            switch (side)
            {
                case Side.North: return Vector2.up;
                case Side.East: return Vector2.right;
                case Side.South: return Vector2.down;
                default: return Vector2.left;
            }
        }
    }
}
