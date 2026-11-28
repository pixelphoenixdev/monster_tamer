namespace CreatureGame.Creatures
{
    /// <summary>Every numeric stat a creature has (GDD §5.3).</summary>
    public enum StatId
    {
        // Combat
        MaxHP,
        Stamina,
        Attack,
        Defense,
        Speed,

        // Behavioral / bond
        Obedience,
        Discipline,
        Intelligence,
        Loyalty,
        Stress,
    }
}
