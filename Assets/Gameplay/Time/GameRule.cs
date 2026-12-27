using System;
using UnityEngine;

namespace GreatVoyage
{
    [CreateAssetMenu(menuName = "Great Voyage/Game Rule")]
    public sealed class GameRule : ScriptableObject
    {
        [SerializeField] private TimeDefinition time;
        [SerializeField] private People.HumanDefinition humans;
        [SerializeField] private People.PersonalityDefinition personality;
        public People.PersonalityDefinition Personality => personality;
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
