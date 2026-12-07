using System;
using System.Collections.Generic;
using UnityEngine;

namespace CargoFlow.Gameplay.Economy
{
    /// <summary>Where the economy keeps what the player has: PlayerPrefs in the game, memory in the tests.</summary>
    public interface ISaveStore
    {
        int GetInt(string key, int fallback);
        void SetInt(string key, int value);
        string GetString(string key, string fallback);
        void SetString(string key, string value);
        void Save();
    }

    /// <summary>The device's PlayerPrefs. A failure to read gives the fallback; a failure to write is logged, not thrown.</summary>
    public sealed class PlayerPrefsStore : ISaveStore
    {
        public int GetInt(string key, int fallback)
        {
            try { return PlayerPrefs.GetInt(key, fallback); }
            catch (Exception) { return fallback; }
        }

        public void SetInt(string key, int value)
        {
            try { PlayerPrefs.SetInt(key, value); }
            catch (Exception e) { Debug.LogWarning("[Cargo Flow] Could not save " + key + ": " + e.Message); }
        }

        public string GetString(string key, string fallback)
        {
            try { return PlayerPrefs.GetString(key, fallback); }
            catch (Exception) { return fallback; }
        }

        public void SetString(string key, string value)
        {
            try { PlayerPrefs.SetString(key, value); }
            catch (Exception e) { Debug.LogWarning("[Cargo Flow] Could not save " + key + ": " + e.Message); }
        }

        public void Save()
        {
            try { PlayerPrefs.Save(); }
            catch (Exception e) { Debug.LogWarning("[Cargo Flow] Could not save preferences: " + e.Message); }
        }
    }

    /// <summary>A store that forgets: for tests.</summary>
    public sealed class MemoryStore : ISaveStore
    {
        private readonly Dictionary<string, int> _ints = new Dictionary<string, int>();
        private readonly Dictionary<string, string> _strings = new Dictionary<string, string>();

        public int GetInt(string key, int fallback) { return _ints.TryGetValue(key, out int v) ? v : fallback; }
        public void SetInt(string key, int value) { _ints[key] = value; }
        public string GetString(string key, string fallback) { return _strings.TryGetValue(key, out string v) ? v : fallback; }
        public void SetString(string key, string value) { _strings[key] = value; }
        public void Save() { }
    }

    /// <summary>
    /// The player's coins. Earned by delivering (see <see cref="CoinRewards"/>), spent in the shop on cargo skins. Kept on
    /// the device only; there is no server and no way to buy coins yet.
    /// </summary>
    public static class Wallet
    {
        public const string Key = "cf.coins";
        public const int Max = 9_999_999;

        private static ISaveStore _store;

        /// <summary>Where coins and everything bought are kept. Tests swap in a <see cref="MemoryStore"/>.</summary>
        public static ISaveStore Store
        {
            get => _store ?? (_store = new PlayerPrefsStore());
            set => _store = value;
        }

        /// <summary>Raised with the new balance whenever it changes.</summary>
        public static event Action<int> Changed;

        public static int Balance => Mathf.Clamp(Store.GetInt(Key, 0), 0, Max);

        public static void Add(int amount)
        {
            if (amount <= 0) return;
            Set((int)Math.Min((long)Balance + amount, Max));
        }

        /// <summary>Takes the coins if there are enough; false (and nothing taken) if not.</summary>
        public static bool TrySpend(int amount)
        {
            if (amount < 0 || amount > Balance) return false;
            if (amount > 0) Set(Balance - amount);
            return true;
        }

        private static void Set(int balance)
        {
            Store.SetInt(Key, balance);
            Store.Save();
            Changed?.Invoke(balance);
        }
    }

    /// <summary>
    /// Coins for a delivered level: a bonus the first time it is cleared and a few for each star better than before. Only
    /// what is new is paid, so replaying a level for the same stars earns nothing and coins cannot be farmed.
    /// </summary>
    public static class CoinRewards
    {
        public const int FirstClear = 20, PerStar = 10;

        public const string SettledKey = "cf.coins.settled";

        public static int ForStars(int bestBefore, int stars)
        {
            if (stars <= 0) return 0;
            int fresh = Mathf.Max(0, stars - Mathf.Max(0, bestBefore));
            return fresh * PerStar + (bestBefore <= 0 ? FirstClear : 0);
        }

        /// <summary>
        /// Pays, once per device, for the stars a player already had when coins came in, as if each level had been
        /// cleared for them then. Returns the coins paid (0 on every later call).
        /// </summary>
        public static int SettleEarlierStars(IEnumerable<string> levelIds, Func<string, int> bestStars)
        {
            if (Wallet.Store.GetInt(SettledKey, 0) == 1) return 0;
            int coins = 0;
            foreach (string id in levelIds) coins += ForStars(0, bestStars(id));
            Wallet.Store.SetInt(SettledKey, 1);
            Wallet.Add(coins);
            Wallet.Store.Save();
            return coins;
        }
    }
}
