using System;
using System.Collections.Generic;
using UnityEngine;

namespace CargoFlow.Monetization
{
    /// <summary>
    /// Runs SDK callbacks on Unity's main thread (the store and ad SDKs may answer from their own threads) and waits
    /// before a retry. One hidden object that lives for the whole session.
    /// </summary>
    internal sealed class MainThread : MonoBehaviour
    {
        private static MainThread _instance;
        private readonly Queue<Action> _queue = new Queue<Action>();
        private readonly List<(float at, Action action)> _later = new List<(float, Action)>();

        private static MainThread Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("CargoFlowMonetization") { hideFlags = HideFlags.HideInHierarchy };
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<MainThread>();
                }
                return _instance;
            }
        }

        /// <summary>Call once from the main thread before any SDK starts, so the object exists.</summary>
        public static void Ensure() { _ = Instance; }

        public static void Post(Action action)
        {
            if (action == null || _instance == null) return;
            lock (_instance._queue) _instance._queue.Enqueue(action);
        }

        /// <summary>Main thread only.</summary>
        public static void After(float seconds, Action action)
        {
            if (action != null) Instance._later.Add((Time.realtimeSinceStartup + seconds, action));
        }

        private void Update()
        {
            while (true)
            {
                Action next;
                lock (_queue)
                {
                    if (_queue.Count == 0) break;
                    next = _queue.Dequeue();
                }
                Run(next);
            }
            float now = Time.realtimeSinceStartup;
            for (int i = _later.Count - 1; i >= 0; i--)
            {
                if (_later[i].at > now) continue;
                Action action = _later[i].action;
                _later.RemoveAt(i);
                Run(action);
            }
        }

        private static void Run(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }
}
