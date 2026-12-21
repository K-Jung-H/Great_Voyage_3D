using System;
using UnityEngine;

namespace GreatVoyage
{
    [CreateAssetMenu(menuName = "Great Voyage/Game Rule")]
    public sealed class GameRule : ScriptableObject
    {
        [SerializeField] private TimeDefinition time;
        public TimeDefinition Time => time;

        public GameClock CreateClock()
        {
            if (!time)
                throw new InvalidOperationException("GameRule requires a TimeDefinition.");
            return new GameClock(time.CreateRules());
        }
    }
}
