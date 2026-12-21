using System;
using UnityEngine;

namespace GreatVoyage
{
    [CreateAssetMenu(menuName = "Great Voyage/Game Rule")]
    public sealed class GameRule : ScriptableObject
    {
        [SerializeField] private TimeDefinition time;
        [SerializeField] private People.HumanDefinition humans;
        public People.HumanDefinition Humans => humans;
        public TimeDefinition Time => time;

        public GameClock CreateClock()
        {
            if (!time)
                throw new InvalidOperationException("GameRule requires a TimeDefinition.");
            return new GameClock(time.CreateRules());
        }
    }
}
