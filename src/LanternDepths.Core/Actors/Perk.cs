using System.Collections.Generic;

namespace LanternDepths.Core.Actors
{
    public enum PerkId
    {
        KeenEdge,
        ThickSkin,
        Hearty,
        SlowWick,
        BrightFlame,
        KnifeDancer,
        LightFeet,
        BloodPrice,
        SecondWind,
    }

    public sealed class PerkDef
    {
        public PerkDef(PerkId id, string name, string description, int maxRank)
        {
            Id = id;
            Name = name;
            Description = description;
            MaxRank = maxRank;
        }

        public PerkId Id { get; }
        public string Name { get; }
        public string Description { get; }

        /// <summary>How many times the perk can be taken.</summary>
        public int MaxRank { get; }
    }

    public static class PerkCatalog
    {
        public static readonly IReadOnlyList<PerkDef> All = new[]
        {
            new PerkDef(PerkId.KeenEdge, "Keen Edge", "+2 attack.", 3),
            new PerkDef(PerkId.ThickSkin, "Thick Skin", "+1 defense.", 3),
            new PerkDef(PerkId.Hearty, "Hearty", "+12 maximum HP.", 3),
            new PerkDef(PerkId.SlowWick, "Slow Wick", "Oil burns 15% slower.", 2),
            new PerkDef(PerkId.BrightFlame, "Bright Flame", "+1 light radius.", 2),
            new PerkDef(PerkId.KnifeDancer, "Knife Dancer", "+4 thrown damage. Knives never break.", 2),
            new PerkDef(PerkId.LightFeet, "Light Feet", "+8% evasion.", 2),
            new PerkDef(PerkId.BloodPrice, "Blood Price", "Heal 2 HP for every kill.", 2),
            new PerkDef(PerkId.SecondWind, "Second Wind", "Once, survive a killing blow with half your HP.", 1),
        };

        public static PerkDef Get(PerkId id) => All[(int)id];
    }
}
