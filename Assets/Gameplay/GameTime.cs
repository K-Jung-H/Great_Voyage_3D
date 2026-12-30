using System;
using System.Collections.Generic;
using UnityEngine;

namespace GreatVoyage
{
    public enum PauseType
    {
        None,
        ManagementUI,
        ShipEditor,
        Debug,
        Persistence
    }

    [Flags]
    public enum PauseTarget
    {
        None = 0,
        WorldTime = 1,
        PlayerMovement = 2,
        Crew = 4,
        Furniture = 8,
        Interaction = 16,
        Simulation = WorldTime | Crew | Furniture,
        Gameplay = Simulation | PlayerMovement | Interaction
    }

    public static class GameTime
    {
        private static readonly HashSet<PauseLease> pauses = new();
        private static float resumeScale;

        public static PauseTarget Targets { get; private set; }
        public static float Speed => Targets == PauseTarget.Gameplay ? resumeScale : Time.timeScale;
        public static float DeltaTime => DeltaFor(PauseTarget.WorldTime);
        public static bool IsPaused(PauseTarget targets) => (Targets & targets) != 0 || Time.timeScale == 0;
        public static float DeltaFor(PauseTarget target) => IsPaused(target) ? 0 : Time.deltaTime;
        public static bool DebugOnly { get; private set; }

        public static IDisposable Pause(PauseType type, PauseTarget targets = PauseTarget.Gameplay)
        {
            if (type is not (PauseType.ManagementUI or PauseType.ShipEditor or PauseType.Debug or PauseType.Persistence))
                throw new ArgumentOutOfRangeException(nameof(type));
            if (type == PauseType.Debug && !Debug.isDebugBuild)
                throw new InvalidOperationException("Debug pause is unavailable.");
            if (targets == PauseTarget.None || (targets & ~PauseTarget.Gameplay) != 0)
                throw new ArgumentOutOfRangeException(nameof(targets));

            var lease = new PauseLease(type, targets);
            pauses.Add(lease);
            Refresh();
            return lease;
        }

        internal static void StepSpeed(TimeRules rules, int direction)
        {
            if (IsPaused(PauseTarget.WorldTime) || direction == 0)
                return;

            float current = Speed;
            float next = current;
            foreach (float level in rules.SpeedLevels)
            {
                if (direction > 0 && level > current && (next == current || level < next))
                    next = level;
                if (direction < 0 && level < current && (next == current || level > next))
                    next = level;
            }
            Time.timeScale = next;
        }

        internal static void ResetSpeed()
        {
            if (Targets == PauseTarget.Gameplay)
                resumeScale = 1;
            else
                Time.timeScale = 1;
        }

        private static void Refresh()
        {
            PauseTarget next = PauseTarget.None;
            DebugOnly = pauses.Count > 0;
            foreach (var lease in pauses)
            {
                next |= lease.Targets;
                DebugOnly &= lease.Type == PauseType.Debug;
            }

            if (next == PauseTarget.Gameplay && Targets != PauseTarget.Gameplay)
            {
                resumeScale = Time.timeScale;
                Time.timeScale = 0;
            }
            else if (next != PauseTarget.Gameplay && Targets == PauseTarget.Gameplay)
                Time.timeScale = resumeScale;
            Targets = next;
        }

        private sealed class PauseLease : IDisposable
        {
            public PauseType Type { get; }
            public PauseTarget Targets { get; }

            public PauseLease(PauseType type, PauseTarget targets)
            {
                Type = type;
                Targets = targets;
            }

            public void Dispose()
            {
                if (pauses.Remove(this))
                    Refresh();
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
            pauses.Clear();
            Refresh();
            ResetSpeed();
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
