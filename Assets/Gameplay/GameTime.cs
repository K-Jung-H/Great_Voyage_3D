using System;
using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage
{
    public static class GameTime
    {
        private static readonly HashSet<PauseLease> pauses = new();
        private static float resumeScale;

        public static bool IsPaused => pauses.Count > 0 || Time.timeScale == 0;
        public static float DeltaTime => IsPaused ? 0 : Time.deltaTime;

        public static IDisposable Pause()
        {
            if (pauses.Count == 0)
            {
                resumeScale = Time.timeScale;
            }

            var lease = new PauseLease();
            pauses.Add(lease);
            Time.timeScale = 0;
            return lease;
        }

        private sealed class PauseLease : IDisposable
        {
            public void Dispose()
            {
                if (!pauses.Remove(this) || pauses.Count != 0)
                    return;

                Time.timeScale = resumeScale;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void InitializeSession()
        {
            EndSession();
            Application.quitting += EndSession;
        }

        private static void EndSession()
        {
            Application.quitting -= EndSession;
            if (pauses.Count == 0)
                return;

            pauses.Clear();
            Time.timeScale = resumeScale;
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void RegisterEditorCleanup()
        {
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= EndSession;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += EndSession;
        }

        private static void OnPlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode)
            {
                EndSession();
            }
        }
#endif
    }
}
