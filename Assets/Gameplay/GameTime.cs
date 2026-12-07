using System;
using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage
{
    // Simulation uses scaled time; presentation/editing explicitly uses unscaled time.
    // Each pause owner releases only its own lease. The last release restores the prior speed.
    public static class GameTime
    {
        private static readonly HashSet<PauseLease> pauses = new();
        private static float resumeScale;
        public static bool IsPaused => pauses.Count > 0 || Time.timeScale == 0;
        public static float DeltaTime => IsPaused ? 0 : Time.deltaTime;

        public static IDisposable Pause()
        {
            if (pauses.Count == 0) resumeScale = Time.timeScale;
            var lease = new PauseLease();
            pauses.Add(lease);
            Time.timeScale = 0;
            return lease;
        }

        private sealed class PauseLease : IDisposable
        {
            public void Dispose()
            {
                if (!pauses.Remove(this)) return;
                if (pauses.Count == 0) Time.timeScale = resumeScale;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            if (pauses.Count > 0) Time.timeScale = resumeScale;
            pauses.Clear();
            Application.quitting -= ResetSession;
            Application.quitting += ResetSession;
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void RegisterEditorCleanup()
        {
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= ResetSession;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ResetSession;
        }
        private static void OnPlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode) ResetSession();
        }
#endif
    }
}
