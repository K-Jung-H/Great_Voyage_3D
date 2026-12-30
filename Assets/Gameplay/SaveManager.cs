using System;
using System.IO;
using System.Text;
using GreatVoyage.Zones;
using UnityEngine;

namespace GreatVoyage
{
    public sealed class SaveManager : IDisposable
    {
        private readonly ZoneSceneLoader zones;
        private readonly WorldClock world;
        private readonly string path;
        private bool protectedFile;
        private bool dayPending;
        public SaveState State { get; private set; }
        public string LastError { get; private set; }

        internal SaveManager(ZoneSceneLoader zones, WorldClock world)
        {
            this.zones = zones;
            this.world = world;
            path = Path.Combine(Application.persistentDataPath, Application.isEditor ? "editor-world.sav" : "world.sav");
            world.Clock.BoundaryCrossed += OnBoundary;
            Application.wantsToQuit += OnExit;
        }

        internal void ContinueWorld()
        {
            if (File.Exists(path) && !TryLoad())
                Debug.LogError(LastError, zones);
        }

        private bool OnExit()
        {
            if (protectedFile || !zones.Ready)
                return true;
            if (TrySave(SaveEvent.Exit))
                return true;
            Debug.LogError(LastError, zones);
            return false;
        }

        private void OnBoundary(GameDateTime date, ClockBoundary boundary)
        {
            if ((boundary & ClockBoundary.Day) != 0 && zones.Ship.ShipSimulationActive)
                dayPending = true;
        }

        internal void EndFrame()
        {
            if (!dayPending || State != SaveState.Idle || protectedFile)
                return;
            dayPending = false;
            if (!TrySave(SaveEvent.DayPassed))
                Debug.LogError(LastError, zones);
        }

        public bool TrySave(SaveEvent reason)
        {
            if (State != SaveState.Idle || !zones.Ready || protectedFile || !Enum.IsDefined(typeof(SaveEvent), reason))
                return false;

            State = SaveState.Saving;
            try
            {
                using var pause = GameTime.Pause(PauseType.Persistence);
                var ship = zones.Ship.CaptureShip(zones);
                var data = new GameSaveData
                {
                    version = GameSaveData.CurrentVersion,
                    reason = reason,
                    time = world.CaptureTime(),
                    population = zones.Population.CapturePeople(zones.Ship, ship.crew, ship.inventory),
                    ships = new[] { ship }
                };
                Write(data);
                LastError = null;
                dayPending = false;
                return true;
            }
            catch (Exception exception)
            {
                LastError = "Save failed: " + exception.Message;
                return false;
            }
            finally
            {
                State = SaveState.Idle;
            }
        }

        public bool TryLoad()
        {
            if (State != SaveState.Idle || !zones.Ready)
                return false;
            State = SaveState.Loading;
            try
            {
                using var pause = GameTime.Pause(PauseType.Persistence);
                var data = Decode(File.ReadAllBytes(path));
                State = SaveState.Restoring;
                var clock = new GameClock(world.Clock.Rules);
                if (!clock.TryRestore(data.time, out var error) ||
                    !zones.Ship.RestoreShip(zones, data.population, data.ships[0], out error))
                    throw new InvalidDataException(error);
                world.Apply(clock);
                dayPending = protectedFile = false;
                LastError = null;
                return true;
            }
            catch (Exception exception)
            {
                protectedFile = File.Exists(path);
                LastError = "Load failed: " + exception.Message;
                return false;
            }
            finally
            {
                State = SaveState.Idle;
            }
        }

        private const int DigestSize = 32;

        private static byte[] Encode(GameSaveData data)
        {
            var payload = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data));
            using var hash = System.Security.Cryptography.SHA256.Create();
            var bytes = new byte[DigestSize + payload.Length];
            hash.ComputeHash(payload).CopyTo(bytes, 0);
            payload.CopyTo(bytes, DigestSize);
            return bytes;
        }

        private static GameSaveData Decode(byte[] bytes)
        {
            if (bytes.Length <= DigestSize)
                throw new InvalidDataException("Incomplete save file.");
            using var hash = System.Security.Cryptography.SHA256.Create();
            var digest = hash.ComputeHash(bytes, DigestSize, bytes.Length - DigestSize);
            if (!bytes.AsSpan(0, DigestSize).SequenceEqual(digest))
                throw new InvalidDataException("Damaged save file.");
            var json = Encoding.UTF8.GetString(bytes, DigestSize, bytes.Length - DigestSize);
            var data = JsonUtility.FromJson<GameSaveData>(json);
            if (data == null || data.version != GameSaveData.CurrentVersion || data.ships?.Length != 1 ||
                data.population == null || data.time == null || !Enum.IsDefined(typeof(SaveEvent), data.reason))
                throw new InvalidDataException("Unsupported or incomplete game save.");
            return data;
        }

        private void Write(GameSaveData data)
        {
            var bytes = Encode(data);
            var temp = path + ".tmp";
            try
            {
                using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    file.Write(bytes, 0, bytes.Length);
                    file.Flush(true);
                }
                Decode(File.ReadAllBytes(temp));
                if (File.Exists(path))
                    File.Replace(temp, path, null);
                else
                    File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
        }

        public void Dispose()
        {
            world.Clock.BoundaryCrossed -= OnBoundary;
            Application.wantsToQuit -= OnExit;
        }
    }
}
