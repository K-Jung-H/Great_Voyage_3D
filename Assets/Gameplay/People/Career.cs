using System.Collections.Generic;

namespace GreatVoyage.People
{
    public sealed class Voyage
    {
        public string Id { get; }
        public string ShipId { get; }
        public string Origin { get; }
        public string Destination { get; }
        public long Departure { get; }
        public long Arrival { get; }
        public string Result { get; }

        public Voyage(string id, string shipId, string origin, string destination,
            long departure, long arrival, string result)
        {
            Id = id;
            ShipId = shipId;
            Origin = origin;
            Destination = destination;
            Departure = departure;
            Arrival = arrival;
            Result = result;
        }

        internal bool Valid => !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(ShipId) &&
            !string.IsNullOrWhiteSpace(Origin) && !string.IsNullOrWhiteSpace(Destination) &&
            !string.IsNullOrWhiteSpace(Result) && Departure >= 0 && Arrival >= Departure;
    }

    public readonly struct Participation
    {
        public Voyage Voyage { get; }
        public string RankId { get; }
        public bool IsPrivate { get; }

        internal Participation(Voyage voyage, string rankId, bool isPrivate)
        {
            Voyage = voyage;
            RankId = rankId;
            IsPrivate = isPrivate;
        }
    }

    public sealed class Career
    {
        private readonly Dictionary<string, Participation> entries = new();

        public int PriorVoyages { get; }
        public int PrivatePriorVoyages { get; }
        public long Total => (long)PriorVoyages + PrivatePriorVoyages + entries.Count;
        public IEnumerable<Participation> History => entries.Values;

        internal Career(HumanSeed seed)
        {
            PriorVoyages = seed.PriorVoyages;
            PrivatePriorVoyages = seed.PrivatePriorVoyages;
        }

        internal bool Record(Voyage voyage, string rankId, bool isPrivate) =>
            entries.TryAdd(voyage.Id, new Participation(voyage, rankId, isPrivate));
    }
}
