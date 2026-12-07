using System;
using UnityEngine;
using UnityEngine.UI;

namespace CargoFlow.Gameplay.UI
{
    /// <summary>
    /// The cozy-workshop look of every Cargo Flow screen: the palette (warm wood, kraft cardboard, teal steel, safety
    /// yellow), the Nunito type, and shapes drawn in code at start-up: painted wooden plank buttons with grain, bolts and a
    /// darker lip; kraft cardboard cards with tape on the corners; riveted steel plates; hazard-stripe trim; small icons.
    /// Most shapes are grey and white so one sprite serves every colour through Image.color, and need no image files.
    /// </summary>
    public static partial class CozySkin
    {
        // ---------- Palette ----------

        public static readonly Color Cream = new Color32(0xF2, 0xE8, 0xD5, 0xFF);
        public static readonly Color Paper = new Color32(0xFB, 0xF5, 0xE8, 0xFF);
        public static readonly Color Sage = new Color32(0x8F, 0xA6, 0x7A, 0xFF);
        public static readonly Color Teal = new Color32(0x3F, 0x6F, 0x73, 0xFF);
        public static readonly Color DeepTeal = new Color32(0x2B, 0x4D, 0x50, 0xFF);
        public static readonly Color Terracotta = new Color32(0xC8, 0x6F, 0x4A, 0xFF);
        public static readonly Color Gold = new Color32(0xF2, 0xB8, 0x3A, 0xFF);
        public static readonly Color Kraft = new Color32(0xD9, 0xB9, 0x8C, 0xFF);
        public static readonly Color Ink = new Color32(0x23, 0x39, 0x3B, 0xFF);
        public static readonly Color Wood = new Color32(0xC9, 0x8E, 0x55, 0xFF);
        public static readonly Color WoodDark = new Color32(0x8A, 0x5A, 0x34, 0xFF);
        public static readonly Color KraftLight = new Color32(0xEC, 0xD7, 0xB2, 0xFF);
        public static readonly Color Steel = new Color32(0x3E, 0x5E, 0x62, 0xFF);
        public static readonly Color SteelDark = new Color32(0x26, 0x3A, 0x3D, 0xFF);
        public static readonly Color Safety = new Color32(0xF2, 0xC2, 0x30, 0xFF);
        public static readonly Color Go = new Color32(0x6E, 0x9E, 0x4F, 0xFF);
        public static readonly Color Marker = new Color32(0x3B, 0x2B, 0x1F, 0xFF);

        // ---------- Type ----------

        public const string FontPath = "CargoFlowUI/Fonts/Nunito-ExtraBold";
        public const string HeavyFontPath = "CargoFlowUI/Fonts/Nunito-Black";

        private static Font _font, _heavy, _builtin;

        /// <summary>Nunito ExtraBold: body text and button labels. The built-in font if it is missing.</summary>
        public static Font Font => _font != null ? _font : (_font = Resources.Load<Font>(FontPath) ?? Builtin);

        /// <summary>Nunito Black: titles and the words on the big buttons.</summary>
        public static Font HeavyFont => _heavy != null ? _heavy : (_heavy = Resources.Load<Font>(HeavyFontPath) ?? Font);

        private static Font Builtin => _builtin != null ? _builtin : (_builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        /// <summary>Gives a label the cozy type. Bold asks for the heavy cut rather than a synthesised bold.</summary>
        public static void StyleText(Text text, bool heavy)
        {
            if (text == null) return;
            text.font = heavy ? HeavyFont : Font;
            text.fontStyle = FontStyle.Normal;
            text.lineSpacing = 0.9f;
        }

        // ---------- Shapes ----------

        /// <summary>Button shape metrics, in sprite pixels (one canvas unit each at the reference resolution).</summary>
        public const int Lip = 12, PressedLip = 3, Rim = 3, LabelPadding = 10;
        private const int ButtonWidth = 96, ButtonHeight = 112, ButtonRadius = 28;

        private static Sprite _button, _buttonPressed, _round, _roundPressed, _panel, _stitch, _ribbon, _glow, _rays,
            _play, _home, _lock, _box, _cloud, _hills, _dot, _plate, _hazard, _back, _soundOn, _soundOff;

        /// <summary>A riveted steel plate with a light top bevel. Sliced; tint it Steel.</summary>
        public static Sprite Plate => _plate != null ? _plate : (_plate = MakePlate());

        /// <summary>Yellow and black hazard stripes in their own colours. Tiled: set Image.type = Tiled.</summary>
        public static Sprite Hazard => _hazard != null ? _hazard : (_hazard = Make("CF_Hazard", 32, 32, (x, y) =>
        {
            float band = ((x + y) % 32f + 32f) % 32f;
            return band < 16f ? Safety : (Color)new Color32(0x2B, 0x26, 0x20, 0xFF);
        }, TextureWrapMode.Repeat));

        /// <summary>A chunky arrow pointing left: back.</summary>
        public static Sprite Back => _back != null ? _back : (_back = MakeCoverage("CF_IconBack", 96, (x, y) =>
            PointInPolygon(x, y, new[] { new Vector2(14f, 48f), new Vector2(50f, 82f), new Vector2(50f, 62f), new Vector2(84f, 62f),
                new Vector2(84f, 34f), new Vector2(50f, 34f), new Vector2(50f, 14f) }, 4f)));

        /// <summary>A speaker with sound waves.</summary>
        public static Sprite SoundOn => _soundOn != null ? _soundOn : (_soundOn = MakeCoverage("CF_IconSoundOn", 96, (x, y) =>
            Speaker(x, y) || Wave(x, y, 16f) || Wave(x, y, 30f)));

        /// <summary>A speaker with a cross: muted.</summary>
        public static Sprite SoundOff => _soundOff != null ? _soundOff : (_soundOff = MakeCoverage("CF_IconSoundOff", 96, (x, y) =>
        {
            float a = Mathf.Abs((x - 70f) - (y - 48f)), b = Mathf.Abs((x - 70f) + (y - 48f));
            bool cross = Mathf.Abs(x - 70f) < 14f && Mathf.Abs(y - 48f) < 14f && (a < 6f || b < 6f);
            return Speaker(x, y) || cross;
        }));

        private static bool Speaker(float x, float y)
        {
            return RoundRect(x, y, 10f, 36f, 30f, 60f, 4f) <= 0f ||
                   PointInPolygon(x, y, new[] { new Vector2(26f, 36f), new Vector2(48f, 18f), new Vector2(48f, 78f), new Vector2(26f, 60f) }, 2f);
        }

        private static bool Wave(float x, float y, float r)
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(50f, 48f));
            return x > 56f && Mathf.Abs(d - r) < 4.5f && Mathf.Abs(y - 48f) < r * 0.8f;
        }

        /// <summary>A rounded button with a darker lip under it, a thin darker rim and a gloss line. Sliced.</summary>
        public static Sprite Button => _button != null ? _button : (_button = MakeButton("CF_Button", false));

        /// <summary>The same button pushed down: the lip almost gone, the face lower.</summary>
        public static Sprite ButtonPressed => _buttonPressed != null ? _buttonPressed : (_buttonPressed = MakeButton("CF_ButtonPressed", true));

        /// <summary>A round button with a lip, for icon buttons and level nodes. Simple; keep its aspect.</summary>
        public static Sprite RoundButton => _round != null ? _round : (_round = MakeRound("CF_RoundButton", false));

        public static Sprite RoundButtonPressed => _roundPressed != null ? _roundPressed : (_roundPressed = MakeRound("CF_RoundButtonPressed", true));

        /// <summary>A rounded card with a soft darker rim. Sliced.</summary>
        public static Sprite Panel => _panel != null ? _panel : (_panel = MakePanel());

        /// <summary>A dashed rounded outline, like stitching on fabric. Tiled, so the dashes keep their length.</summary>
        public static Sprite Stitch => _stitch != null ? _stitch : (_stitch = MakeStitch());

        /// <summary>A banner with notched ends and a shaded lower fold. Sliced across its width.</summary>
        public static Sprite Ribbon => _ribbon != null ? _ribbon : (_ribbon = MakeRibbon());

        /// <summary>A soft round glow that fades to nothing.</summary>
        public static Sprite Glow => _glow != null ? _glow : (_glow = Make("CF_Glow", 128, 128, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(64f, 64f)) / 64f;
            float a = Mathf.Clamp01(1f - d);
            return new Color(1f, 1f, 1f, a * a);
        }));

        /// <summary>Twelve soft sun rays, for behind a reward.</summary>
        public static Sprite Rays => _rays != null ? _rays : (_rays = Make("CF_Rays", 256, 256, (x, y) =>
        {
            Vector2 p = new Vector2(x - 128f, y - 128f);
            float r = p.magnitude / 128f;
            float angle = Mathf.Atan2(p.y, p.x) * 12f / (2f * Mathf.PI);
            float ray = Mathf.Abs(angle - Mathf.Round(angle)) * 2f; // 0 on a ray's centre line, 1 between rays
            float wedge = Mathf.Clamp01((0.55f - ray) * 4f);
            float fade = Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 6f);
            return new Color(1f, 1f, 1f, wedge * fade);
        }));

        /// <summary>A rounded play triangle.</summary>
        public static Sprite Play => _play != null ? _play : (_play = MakeCoverage("CF_IconPlay", 96, (x, y) =>
            PointInPolygon(x, y, new[] { new Vector2(28f, 14f), new Vector2(84f, 48f), new Vector2(28f, 82f) }, 6f)));

        /// <summary>A little house: back to the levels.</summary>
        public static Sprite Home => _home != null ? _home : (_home = MakeCoverage("CF_IconHome", 96, (x, y) =>
        {
            bool roof = PointInPolygon(x, y, new[] { new Vector2(10f, 50f), new Vector2(48f, 86f), new Vector2(86f, 50f) }, 4f);
            bool body = RoundRect(x, y, 20f, 12f, 76f, 56f, 6f) <= 0f;
            bool door = RoundRect(x, y, 40f, 12f, 56f, 36f, 4f) <= 0f;
            return (roof || body) && !door;
        }));

        /// <summary>A padlock: a level not open yet.</summary>
        public static Sprite Lock => _lock != null ? _lock : (_lock = MakeCoverage("CF_IconLock", 96, (x, y) =>
        {
            bool body = RoundRect(x, y, 18f, 8f, 78f, 54f, 10f) <= 0f;
            float ring = Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(48f, 58f)) - 19f);
            bool shackle = ring <= 6f && y >= 50f;
            bool hole = Vector2.Distance(new Vector2(x, y), new Vector2(48f, 34f)) <= 7f || RoundRect(x, y, 45f, 18f, 51f, 32f, 2f) <= 0f;
            return (body || shackle) && !hole;
        }));

        /// <summary>A small white dot, for path dashes and motes.</summary>
        public static Sprite Dot => _dot != null ? _dot : (_dot = MakeCoverage("CF_Dot", 32, (x, y) =>
            Vector2.Distance(new Vector2(x, y), new Vector2(16f, 16f)) <= 14f));

        /// <summary>A soft cloud: four overlapping circles.</summary>
        public static Sprite Cloud => _cloud != null ? _cloud : (_cloud = Make("CF_Cloud", 256, 128, (x, y) =>
        {
            float d = Mathf.Min(Mathf.Min(Circle(x, y, 70f, 52f, 44f), Circle(x, y, 122f, 70f, 56f)),
                Mathf.Min(Circle(x, y, 178f, 54f, 42f), RoundRect(x, y, 30f, 10f, 226f, 60f, 26f)));
            float a = Mathf.Clamp01(0.5f - d / 2.5f);
            float shade = y < 30f ? Mathf.Lerp(0.9f, 1f, y / 30f) : 1f; // a slightly darker belly
            return new Color(shade, shade, shade, a);
        }));

        /// <summary>Rolling hills along the bottom edge; tint and stretch it across a screen.</summary>
        public static Sprite Hills => _hills != null ? _hills : (_hills = Make("CF_Hills", 512, 128, (x, y) =>
        {
            float u = x / 512f * Mathf.PI * 2f;
            float top = 70f + 22f * Mathf.Sin(u * 1.0f + 0.6f) + 12f * Mathf.Sin(u * 2.3f + 1.7f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(top - y + 0.5f));
        }));

        /// <summary>A kraft parcel with tape and a teal label, in its own colours (leave Image.color white).</summary>
        public static Sprite Box => _box != null ? _box : (_box = Make("CF_IconBox", 128, 128, (x, y) =>
        {
            float body = RoundRect(x, y, 10f, 10f, 118f, 110f, 18f);
            if (body > 1f) return Color.clear;
            Color c = Kraft;
            if (RoundRect(x, y, 15f, 15f, 113f, 105f, 14f) > 0f) c = new Color32(0xA9, 0x86, 0x5A, 0xFF);  // rim
            else if (y > 86f) c = new Color32(0xE6, 0xCB, 0xA1, 0xFF);                                    // lid
            if (Mathf.Abs(x - 64f) < 11f && RoundRect(x, y, 15f, 15f, 113f, 105f, 14f) <= 0f) c = new Color32(0xF4, 0xE6, 0xC4, 0xFF); // tape
            if (RoundRect(x, y, 76f, 26f, 104f, 46f, 4f) <= 0f) c = Teal;                                   // label
            c.a = Mathf.Clamp01(0.5f - body);
            return c;
        }));

        /// <summary>A vertical gradient, for a sky. Made per call: keep the result.</summary>
        public static Sprite Gradient(Color top, Color bottom)
        {
            return Make("CF_Gradient", 4, 128, (x, y) => Color.Lerp(bottom, top, y / 128f));
        }

        // ---------- Applying the look ----------

        /// <summary>
        /// Turns a plain Image + Text button into a cozy one: the lip sprite, the face colour as the tint, the label on
        /// the face (above the lip) in the cozy type, and a push-down when pressed.
        /// </summary>
        public static void StyleButton(Image image, Text label, bool heavy = true)
        {
            if (image == null) return;
            image.sprite = Button;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
            if (label != null)
            {
                StyleText(label, heavy);
                // a little air at the sides, so a long word shrinks before it touches the rim
                label.rectTransform.offsetMin = new Vector2(LabelPadding, label.rectTransform.offsetMin.y);
                label.rectTransform.offsetMax = new Vector2(-LabelPadding, label.rectTransform.offsetMax.y);
                var shadow = label.gameObject.GetComponent<Shadow>();
                if (shadow == null) shadow = label.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.16f);
                shadow.effectDistance = new Vector2(0f, -2f);
            }
            var press = image.gameObject.GetComponent<PressDepth>();
            if (press == null) press = image.gameObject.AddComponent<PressDepth>();
            press.Init(image, label != null ? label.rectTransform : null, Button, ButtonPressed, Lip, PressedLip);
            var button = image.GetComponent<Selectable>();
            if (button != null)
            {
                ColorBlock colors = button.colors;
                colors.pressedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
                colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
                colors.selectedColor = Color.white;
                colors.disabledColor = new Color(0.82f, 0.82f, 0.82f, 0.55f);
                colors.fadeDuration = 0.08f;
                button.colors = colors;
            }
        }

        /// <summary>The same for a round icon button.</summary>
        public static void StyleRoundButton(Image image, RectTransform content)
        {
            if (image == null) return;
            image.sprite = RoundButton;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            var press = image.gameObject.GetComponent<PressDepth>();
            if (press == null) press = image.gameObject.AddComponent<PressDepth>();
            press.Init(image, content, RoundButton, RoundButtonPressed, RoundLip, RoundPressedLip);
        }

        public const int RoundLip = 10, RoundPressedLip = 3;

        /// <summary>
        /// Draws a card behind everything a panel holds: the panel's own image turns invisible (it still blocks taps) and a
        /// rounded, shadowed card inset by the margin takes its place, with optional stitching just inside its edge.
        /// Returns the card.
        /// </summary>
        public static Image Card(RectTransform host, Color face, float margin, Color? stitch = null, float shadow = 10f)
        {
            var own = host.GetComponent<Image>();
            if (own != null) own.color = new Color(1f, 1f, 1f, 0f);
            var rect = NewRect("Card", host);
            rect.SetAsFirstSibling();
            Inset(rect, margin);
            var card = rect.gameObject.AddComponent<Image>();
            card.sprite = Panel;
            card.type = Image.Type.Sliced;
            card.color = face;
            card.raycastTarget = false;
            if (shadow > 0f)
            {
                var drop = rect.gameObject.AddComponent<Shadow>();
                drop.effectColor = new Color(Ink.r, Ink.g, Ink.b, 0.28f);
                drop.effectDistance = new Vector2(0f, -shadow);
            }
            if (stitch.HasValue) AddStitch(rect, stitch.Value, 10f);
            return card;
        }

        /// <summary>A dashed line just inside a rectangle's edge.</summary>
        public static Image AddStitch(RectTransform parent, Color colour, float inset)
        {
            var rect = NewRect("Stitch", parent);
            Inset(rect, inset);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Stitch;
            image.type = Image.Type.Tiled;
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static void Inset(RectTransform rect, float margin)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(margin, margin);
            rect.offsetMax = new Vector2(-margin, -margin);
        }

        public static Image AddImage(RectTransform parent, string name, Sprite sprite, Color colour, Vector2 anchorMin, Vector2 anchorMax)
        {
            var rect = NewRect(name, parent);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = colour;
            image.raycastTarget = false;
            image.preserveAspect = true;
            return image;
        }

        // ---------- Drawing ----------

        private static Sprite MakeButton(string name, bool pressed)
        {
            int drop = pressed ? Lip - PressedLip : 0;
            int lip = pressed ? PressedLip : Lip;
            float top = ButtonHeight - drop;
            const float w = ButtonWidth, r = ButtonRadius;
            Sprite sprite = Make(name, ButtonWidth, ButtonHeight, (x, y) =>
            {
                float body = RoundRect(x, y, 0f, 0f, w, top, r);
                if (body > 1f) return Color.clear;
                float inner = RoundRect(x, y, Rim, Rim, w - Rim, top - Rim, r - Rim);
                float face = RoundRect(x, y, Rim, Rim + lip, w - Rim, top - Rim, r - Rim);
                float gloss = RoundRect(x, y, r * 0.75f, top - Rim - 12f, w - r * 0.75f, top - Rim - 7f, 2.5f);
                float v = Mathf.Lerp(0.56f, 0.74f, Cover(inner));       // rim, then the lip
                v = Mathf.Lerp(v, 0.96f * Grain(y), Cover(face));       // the painted plank, its grain running lengthways
                v = Mathf.Lerp(v, 1f, Cover(gloss) * 0.6f);              // a soft sheen near the top
                v = Bolts(x, y, v, 12f, lip + 12f, w - 12f, top - 12f); // a bolt in each corner
                return new Color(v, v, v, Cover(body));
            }, TextureWrapMode.Clamp, new Vector4(r + 1f, r + Lip + 1f, r + 1f, r + 1f + drop));
            return sprite;
        }

        private static Sprite MakeRound(string name, bool pressed)
        {
            const int size = 128, radius = 60;
            int lip = pressed ? RoundPressedLip : RoundLip;
            int drop = RoundLip - lip;
            float cx = size * 0.5f, bottomY = radius + 2f, topY = bottomY + lip;
            return Make(name, size, size + RoundLip, (x, y) =>
            {
                float yy = y + drop;                           // pressed: everything lower by the lost lip
                float body = Capsule(x, yy, cx, bottomY, topY, radius);
                if (body > 1f) return Color.clear;
                float inner = Capsule(x, yy, cx, bottomY, topY, radius - Rim);
                float face = Circle(x, yy, cx, topY, radius - Rim);
                float gloss = Ellipse(x, yy, cx - 18f, topY + 34f, 20f, 9f);
                float v = Mathf.Lerp(0.56f, 0.74f, Cover(inner));
                v = Mathf.Lerp(v, 0.96f, Cover(face));
                v = Mathf.Lerp(v, 1f, Cover(gloss) * 0.85f);
                return new Color(v, v, v, Cover(body));
            });
        }

        // Kraft cardboard: a soft rounded card with fibre speckle, a darker cut edge and a strip of tape over the two top
        // corners (inside the borders, so the tape keeps its size however the card is stretched).
        private static Sprite MakePanel()
        {
            const int size = 96;
            const float r = 34f, rim = 3f;
            return Make("CF_Panel", size, size, (x, y) =>
            {
                float body = RoundRect(x, y, 0f, 0f, size, size, r);
                if (body > 1f) return Color.clear;
                float face = RoundRect(x, y, rim, rim, size - rim, size - rim, r - rim);
                float v = Mathf.Lerp(0.82f, 1f - 0.035f * Hash(Mathf.Floor(x / 2f), Mathf.Floor(y / 2f)), Cover(face));
                // tape across the top-left and top-right corners, at 45 degrees
                float tl = Mathf.Abs((x - 14f) + (y - (size - 14f))) / 1.414f, tr = Mathf.Abs((x - (size - 14f)) - (y - (size - 14f))) / 1.414f;
                bool nearTl = x < 34f && y > size - 34f, nearTr = x > size - 34f && y > size - 34f;
                if ((nearTl && tl < 7f) || (nearTr && tr < 7f)) v = Mathf.Lerp(v, 1.08f, 0.55f);
                return new Color(Mathf.Min(v, 1f), Mathf.Min(v, 1f), Mathf.Min(v * 0.98f, 1f), Cover(body));
            }, TextureWrapMode.Clamp, new Vector4(r + 2f, r + 2f, r + 2f, r + 2f));
        }

        private static Sprite MakePlate()
        {
            const int size = 96;
            const float r = 16f, rim = 3f;
            return Make("CF_Plate", size, size, (x, y) =>
            {
                float body = RoundRect(x, y, 0f, 0f, size, size, r);
                if (body > 1f) return Color.clear;
                float face = RoundRect(x, y, rim, rim, size - rim, size - rim, r - rim);
                float v = Mathf.Lerp(0.6f, 0.92f + 0.03f * Hash(Mathf.Floor(x), Mathf.Floor(y / 6f)), Cover(face)); // brushed
                if (y > size - rim - 5f && face < 0f) v = Mathf.Lerp(v, 1f, 0.6f);                                  // top bevel
                v = Bolts(x, y, v, 12f, 12f, size - 12f, size - 12f);
                return new Color(v, v, v, Cover(body));
            }, TextureWrapMode.Clamp, new Vector4(r + 12f, r + 12f, r + 12f, r + 12f));
        }

        // Darker lines along a plank, a little irregular: wood grain.
        private static float Grain(float y)
        {
            float line = Mathf.Abs(Mathf.Sin(y * 0.55f + Mathf.Sin(y * 0.13f) * 2f));
            return 1f - 0.05f * Mathf.Clamp01((line - 0.82f) * 6f);
        }

        // A small domed bolt head at each of four points: a dark ring, a light cap.
        private static float Bolts(float x, float y, float v, float x0, float y0, float x1, float y1)
        {
            foreach (var c in new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x0, y1), new Vector2(x1, y1) })
            {
                float d = Vector2.Distance(new Vector2(x, y), c);
                if (d < 4.6f) return Mathf.Lerp(v * 0.55f, d < 2.8f ? (y > c.y ? 1f : 0.85f) : v * 0.55f, Mathf.Clamp01(4.6f - d));
            }
            return v;
        }

        private static float Hash(float x, float y)
        {
            float h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        private const int StitchSize = 64, StitchBorder = 24, StitchPeriod = 16;

        private static Sprite MakeStitch()
        {
            const float r = 18f, line = 1.9f, inset = 3f;
            return Make("CF_Stitch", StitchSize, StitchSize, (x, y) =>
            {
                float ring = Mathf.Abs(RoundRect(x, y, inset, inset, StitchSize - inset, StitchSize - inset, r)) - line;
                float a = Cover(ring);
                if (a <= 0f) return Color.clear;
                bool alongX = x > StitchBorder && x < StitchSize - StitchBorder;
                bool alongY = y > StitchBorder && y < StitchSize - StitchBorder;
                if (alongX || alongY)
                {
                    float s = ((alongX ? x : y) - StitchBorder) % StitchPeriod;  // 0..16 along the repeating edge
                    float dash = Mathf.Min(s - 3.5f, 12.5f - s);                  // inside the dash where positive
                    a *= Mathf.Clamp01(dash + 0.5f);
                }
                return new Color(1f, 1f, 1f, a);
            }, TextureWrapMode.Clamp, new Vector4(StitchBorder, StitchBorder, StitchBorder, StitchBorder));
        }

        private static Sprite MakeRibbon()
        {
            const int w = 160, h = 64;
            const float notch = 18f;
            var shape = new[]
            {
                new Vector2(0f, 0f), new Vector2(w, 0f), new Vector2(w - notch, h * 0.5f), new Vector2(w, h),
                new Vector2(0f, h), new Vector2(notch, h * 0.5f)
            };
            return Make("CF_Ribbon", w, h, (x, y) =>
            {
                float a = Coverage(x, y, (sx, sy) => PointInPolygon(sx, sy, shape, 0f));
                if (a <= 0f) return Color.clear;
                float v = y < 9f ? 0.8f : y > h - 6f ? 1f : 0.95f; // a shaded lower fold, a light top edge
                return new Color(v, v, v, a);
            }, TextureWrapMode.Clamp, new Vector4(40f, 0f, 40f, 0f));
        }

        private static Sprite MakeCoverage(string name, int size, Func<float, float, bool> inside)
        {
            return Make(name, size, size, (x, y) => new Color(1f, 1f, 1f, Coverage(x, y, inside)));
        }

        // 4x4 supersampled coverage of a pixel whose centre is (x, y).
        private static float Coverage(float x, float y, Func<float, float, bool> inside)
        {
            const int n = 4;
            int hits = 0;
            for (int sy = 0; sy < n; sy++)
                for (int sx = 0; sx < n; sx++)
                    if (inside(x - 0.5f + (sx + 0.5f) / n, y - 0.5f + (sy + 0.5f) / n)) hits++;
            return hits / (float)(n * n);
        }

        /// <summary>Signed distance to a rounded rectangle; negative inside.</summary>
        public static float RoundRect(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
            float qx = Mathf.Abs(x - cx) - ((x1 - x0) * 0.5f - r);
            float qy = Mathf.Abs(y - cy) - ((y1 - y0) * 0.5f - r);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static float Circle(float x, float y, float cx, float cy, float r)
        {
            return Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) - r;
        }

        private static float Capsule(float x, float y, float cx, float y0, float y1, float r)
        {
            float cy = Mathf.Clamp(y, y0, y1);
            return Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) - r;
        }

        private static float Ellipse(float x, float y, float cx, float cy, float rx, float ry)
        {
            float k = new Vector2((x - cx) / rx, (y - cy) / ry).magnitude;
            return (k - 1f) * Mathf.Min(rx, ry);
        }

        private static float Cover(float distance) { return Mathf.Clamp01(0.5f - distance); }

        // Inside the polygon, or within `round` pixels of it (which rounds its corners a little).
        private static bool PointInPolygon(float x, float y, Vector2[] poly, float round)
        {
            bool inside = false;
            var p = new Vector2(x, y);
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            if (inside || round <= 0f) return inside;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                Vector2 a = poly[j], b = poly[i];
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                if (Vector2.Distance(p, a + ab * t) <= round) return true;
            }
            return false;
        }

        private static Sprite Make(string name, int width, int height, Func<float, float, Color> shade,
            TextureWrapMode wrap = TextureWrapMode.Clamp, Vector4 border = default)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = wrap,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = shade(x + 0.5f, y + 0.5f);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
