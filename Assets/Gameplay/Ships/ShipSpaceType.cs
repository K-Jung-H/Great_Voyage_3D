namespace GreatVoyage.Ships
{
    // Identity within one ship, not a room category. Never renumber serialized values.
    public enum ShipSpaceType
    {
        Unassigned = 0,
        Deck = 10,
        LowerDeck = 20,
        ThirdDeck = 30,
        CaptainRoom = 40
    }
}
