using System;
using System.Collections.Generic;

namespace CargoFlow.Simulation
{
    /// <summary>A diverter's two ways out, as a parcel coming in by its entry sees them.</summary>
    public enum SortTurn
    {
        Left = 0,
        Right = 1
    }

    /// <summary>
    /// A diverter's sorting rule, set during Plan: which way out each package type takes. Every parcel is judged on its
    /// own as it reaches the diverter, so parcels of different types can leave by different sides in the same run.
    /// The turns are relative to the diverter's entry, so turning the piece keeps the rule. Immutable; entries are kept
    /// in ordinal type order so that two equal rules look the same however they were built.
    /// </summary>
    public sealed class SortRule
    {
        private readonly string[] _types;
        private readonly SortTurn[] _turns;

        public SortRule(IEnumerable<KeyValuePair<string, SortTurn>> entries)
        {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            var sorted = new SortedDictionary<string, SortTurn>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, SortTurn> entry in entries)
            {
                if (string.IsNullOrEmpty(entry.Key) || entry.Key.Trim().Length == 0)
                    throw new ArgumentException("A sorting rule needs a package type ID.", nameof(entries));
                if (entry.Value != SortTurn.Left && entry.Value != SortTurn.Right)
                    throw new ArgumentOutOfRangeException(nameof(entries), "A rule sends a type LEFT or RIGHT.");
                if (sorted.ContainsKey(entry.Key))
                    throw new ArgumentException("Package type " + entry.Key + " is in the rule twice.", nameof(entries));
                sorted.Add(entry.Key, entry.Value);
            }
            if (sorted.Count == 0) throw new ArgumentException("A sorting rule covers at least one package type.", nameof(entries));
            _types = new string[sorted.Count];
            _turns = new SortTurn[sorted.Count];
            int i = 0;
            foreach (KeyValuePair<string, SortTurn> entry in sorted)
            {
                _types[i] = entry.Key;
                _turns[i] = entry.Value;
                i++;
            }
            Types = Array.AsReadOnly(_types);
        }

        /// <summary>Every one of these types sent the same way: the rule a newly placed diverter starts with.</summary>
        public static SortRule AllTo(IEnumerable<string> types, SortTurn turn)
        {
            if (types == null) throw new ArgumentNullException(nameof(types));
            var entries = new List<KeyValuePair<string, SortTurn>>();
            foreach (string type in types) entries.Add(new KeyValuePair<string, SortTurn>(type, turn));
            return new SortRule(entries);
        }

        /// <summary>The package types the rule covers, in ordinal order.</summary>
        public IReadOnlyList<string> Types { get; }

        public bool Covers(string packageTypeId) { return IndexOf(packageTypeId) >= 0; }

        /// <summary>The way out for this type, or null if the rule does not cover it (an untyped parcel included).</summary>
        public SortTurn? TurnFor(string packageTypeId)
        {
            int i = IndexOf(packageTypeId);
            return i >= 0 ? _turns[i] : (SortTurn?)null;
        }

        /// <summary>The same rule with one covered type sent the other way, or unchanged if it already goes that way.</summary>
        public SortRule With(string packageTypeId, SortTurn turn)
        {
            int i = IndexOf(packageTypeId);
            if (i < 0) throw new ArgumentException("The rule does not cover package type " + packageTypeId + ".", nameof(packageTypeId));
            if (_turns[i] == turn) return this;
            var entries = new List<KeyValuePair<string, SortTurn>>(_types.Length);
            for (int k = 0; k < _types.Length; k++)
                entries.Add(new KeyValuePair<string, SortTurn>(_types[k], k == i ? turn : _turns[k]));
            return new SortRule(entries);
        }

        public bool SameAs(SortRule other)
        {
            if (other == null || other._types.Length != _types.Length) return false;
            for (int i = 0; i < _types.Length; i++)
                if (_types[i] != other._types[i] || _turns[i] != other._turns[i]) return false;
            return true;
        }

        public override string ToString()
        {
            var parts = new string[_types.Length];
            for (int i = 0; i < _types.Length; i++) parts[i] = _types[i] + "->" + (_turns[i] == SortTurn.Left ? "LEFT" : "RIGHT");
            return string.Join(", ", parts);
        }

        private int IndexOf(string packageTypeId)
        {
            if (packageTypeId == null) return -1;
            for (int i = 0; i < _types.Length; i++)
                if (string.Equals(_types[i], packageTypeId, StringComparison.Ordinal)) return i;
            return -1;
        }
    }
}
