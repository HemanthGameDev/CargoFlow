using System.Collections.Generic;
using UnityEngine;

namespace CargoFlow.Gameplay.Economy
{
    /// <summary>A look for the parcels: a dye over the cardboard, bought once with coins and then worn on every level.</summary>
    public sealed class CargoSkin
    {
        public CargoSkin(string id, string name, Color dye, int price)
        {
            Id = id;
            Name = name;
            Dye = dye;
            Price = price;
        }

        /// <summary>Stable: what is saved. Never rename one that has shipped.</summary>
        public string Id { get; }
        public string Name { get; }
        /// <summary>Multiplies the cardboard's own colour; white leaves it as modelled.</summary>
        public Color Dye { get; }
        public int Price { get; }
        public bool Free => Price <= 0;
    }

    public enum SkinPurchase
    {
        Bought,
        AlreadyOwned,
        NotEnoughCoins,
        Unknown
    }

    /// <summary>The cargo skins on sale, which the player owns and which one the parcels wear.</summary>
    public static class CargoSkins
    {
        public const string OwnedPrefix = "cf.skin.owned.", EquippedKey = "cf.skin.equipped";
        public const string Classic = "classic";

        public static readonly IReadOnlyList<CargoSkin> All = new[]
        {
            new CargoSkin(Classic, "Classic Kraft", Color.white, 0),
            new CargoSkin("mint", "Mint Fresh", new Color32(0xA8, 0xF0, 0xC8, 0xFF), 120),
            new CargoSkin("sky", "Sky Post", new Color32(0x9C, 0xCC, 0xFF, 0xFF), 120),
            new CargoSkin("berry", "Berry Box", new Color32(0xFF, 0x9C, 0xB8, 0xFF), 200),
            new CargoSkin("sunny", "Sunshine", new Color32(0xFF, 0xE0, 0x70, 0xFF), 200),
            new CargoSkin("lilac", "Lilac Lane", new Color32(0xCC, 0xAA, 0xFF, 0xFF), 300),
            new CargoSkin("night", "Night Freight", new Color32(0x70, 0x7C, 0xA8, 0xFF), 450),
            new CargoSkin("gold", "Gold Express", new Color32(0xFF, 0xC8, 0x40, 0xFF), 800)
        };

        public static event System.Action Changed;

        public static CargoSkin Find(string id)
        {
            foreach (CargoSkin skin in All)
                if (skin.Id == id) return skin;
            return null;
        }

        public static bool Owns(string id)
        {
            CargoSkin skin = Find(id);
            return skin != null && (skin.Free || Wallet.Store.GetInt(OwnedPrefix + id, 0) == 1);
        }

        /// <summary>The skin the parcels wear: the one chosen if it is still owned, else the classic.</summary>
        public static CargoSkin Equipped
        {
            get
            {
                string id = Wallet.Store.GetString(EquippedKey, Classic);
                return Owns(id) ? Find(id) : Find(Classic);
            }
        }

        public static SkinPurchase Buy(string id)
        {
            CargoSkin skin = Find(id);
            if (skin == null) return SkinPurchase.Unknown;
            if (Owns(id)) return SkinPurchase.AlreadyOwned;
            if (!Wallet.TrySpend(skin.Price)) return SkinPurchase.NotEnoughCoins;
            Wallet.Store.SetInt(OwnedPrefix + id, 1);
            Wallet.Store.Save();
            Changed?.Invoke();
            return SkinPurchase.Bought;
        }

        /// <summary>Wears an owned skin; false for one not owned.</summary>
        public static bool Equip(string id)
        {
            if (!Owns(id)) return false;
            Wallet.Store.SetString(EquippedKey, id);
            Wallet.Store.Save();
            Changed?.Invoke();
            return true;
        }
    }

    /// <summary>
    /// Dyes the level's parcels with the worn skin through property blocks: no material or model is changed, so the
    /// owner's parcel art stays exactly as delivered. Only the cardboard body is dyed; the type tag, the shipping label,
    /// the tape and the straps keep their colours, so a parcel's type always reads the same.
    /// </summary>
    public static class SkinPainter
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>Material names that are the box's cardboard (and so take the dye).</summary>
        public static bool IsCardboard(Material material)
        {
            if (material == null) return false;
            string name = material.name.ToLowerInvariant();
            return name.Contains("cardboard") || name.Contains("kraft") || name.Contains("box") || name.Contains("body");
        }

        /// <summary>Dyes every parcel under the board's Level markers. Returns how many material slots were dyed.</summary>
        public static int Paint(Transform board, CargoSkin skin)
        {
            Transform markers = board != null ? board.Find("Level") : null;
            if (markers == null || skin == null || skin.Dye == Color.white) return 0; // the classic: the art exactly as modelled
            int dyed = 0;
            for (int i = 0; i < markers.childCount; i++)
            {
                Transform parcel = markers.GetChild(i);
                if (!parcel.name.StartsWith("Parcel_")) continue;
                dyed += PaintParcel(parcel, skin);
            }
            return dyed;
        }

        /// <summary>
        /// Dyes one parcel model's cardboard (the shop's 3D preview uses this on its own copy). The classic skin clears the
        /// dye, so the art shows exactly as modelled. Returns how many material slots were dyed.
        /// </summary>
        public static int PaintParcel(Transform parcel, CargoSkin skin)
        {
            if (parcel == null || skin == null) return 0;
            bool classic = skin.Dye == Color.white;
            int dyed = 0;
            var block = new MaterialPropertyBlock();
            foreach (Renderer renderer in parcel.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.GetComponentInParent<PackageTag>() != null) continue;
                Material[] materials = renderer.sharedMaterials;
                for (int m = 0; m < materials.Length; m++)
                {
                    if (!IsCardboard(materials[m])) continue;
                    Color own = materials[m].HasProperty(BaseColorId) ? materials[m].GetColor(BaseColorId) : Color.white;
                    renderer.GetPropertyBlock(block, m);
                    block.SetColor(BaseColorId, classic ? own : own * skin.Dye);
                    renderer.SetPropertyBlock(block, m);
                    dyed++;
                }
            }
            return dyed;
        }
    }
}
