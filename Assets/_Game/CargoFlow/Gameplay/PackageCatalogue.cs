using System;
using System.Collections.Generic;
using UnityEngine;

namespace CargoFlow.Gameplay
{
    /// <summary>The shape that stands for a package type beside its letter, so that no type is told by colour alone.</summary>
    public enum PackageGlyph
    {
        Circle = 0,
        Triangle = 1,
        Square = 2
    }

    /// <summary>How one package type is shown and named. The ID is what the simulation carries; the rest is presentation.</summary>
    public sealed class PackageType
    {
        public string Id { get; }
        public string Label { get; }
        /// <summary>The capital drawn on the parcel. PackageTag can draw A, B and C.</summary>
        public char Letter { get; }
        public PackageGlyph Glyph { get; }
        public Color Colour { get; }

        public PackageType(string id, string label, char letter, PackageGlyph glyph, Color colour)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A package type needs an ID.", nameof(id));
            if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("A package type needs a label.", nameof(label));
            Id = id;
            Label = label;
            Letter = letter;
            Glyph = glyph;
            Colour = colour;
        }
    }

    /// <summary>
    /// The package types there are, looked up by ID. Data only: which dock takes which type is the level's DockConfig,
    /// and the simulation never reads this. Hard-coded until levels are data assets.
    /// </summary>
    public sealed class PackageCatalogue
    {
        public const string A = "A", B = "B", C = "C";

        public static readonly PackageCatalogue Standard = new PackageCatalogue(
            new PackageType(A, "Type A", 'A', PackageGlyph.Circle, new Color32(0x2F, 0x6F, 0xB5, 0xFF)),
            new PackageType(B, "Type B", 'B', PackageGlyph.Triangle, new Color32(0x2F, 0x85, 0x4A, 0xFF)),
            new PackageType(C, "Type C", 'C', PackageGlyph.Square, new Color32(0x7E, 0x4F, 0xA8, 0xFF)));

        private readonly List<PackageType> _types;

        public IReadOnlyList<PackageType> Types { get; }

        public PackageCatalogue(params PackageType[] types)
        {
            if (types == null) throw new ArgumentNullException(nameof(types));
            _types = new List<PackageType>();
            foreach (PackageType type in types)
            {
                if (type == null) throw new ArgumentException("types contains a null element.", nameof(types));
                if (Find(type.Id) != null) throw new ArgumentException("Duplicate package type '" + type.Id + "'.", nameof(types));
                _types.Add(type);
            }
            Types = _types.AsReadOnly();
        }

        /// <summary>The type with this ID, or null.</summary>
        public PackageType Find(string id)
        {
            foreach (PackageType type in _types)
                if (type.Id == id) return type;
            return null;
        }
    }
}
