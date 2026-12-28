using System.Collections.Generic;
using System.Linq;
using LanternDepths.Core.Items;

namespace LanternDepths.Core.Actors
{
    public sealed class Player : Actor
    {
        public const int MightBonus = 4;

        private readonly List<PerkId> _perks = new List<PerkId>();

        public override string Name => "you";

        public Inventory Inventory { get; } = new Inventory();
        public Lantern Lantern { get; } = new Lantern();
        public IReadOnlyList<PerkId> Perks => _perks;

        public int Level { get; internal set; } = 1;

        /// <summary>Experience gathered towards the next level.</summary>
        public int Xp { get; internal set; }
        public int XpToNextLevel => 10 + Level * 12;

        /// <summary>Level-ups whose perk has not been chosen yet.</summary>
        public int PendingPerks { get; internal set; }
        public int MightTurns { get; internal set; }
        public bool SecondWindUsed { get; internal set; }

        public int LightRadius =>
            Lantern.RadiusWithBonus(PerkRank(PerkId.BrightFlame) + (HasCharm(ItemId.OwlCharm) ? 2 : 0));

        public int OilSavingPercent =>
            PerkRank(PerkId.SlowWick) * 15 + (HasCharm(ItemId.WickCharm) ? 25 : 0);

        public override int MaxHp => 30 + (Level - 1) * 5 + PerkRank(PerkId.Hearty) * 12;

        public override int Attack
        {
            get
            {
                int attack = 3 + Level / 2 + (Inventory.Weapon?.Attack ?? 0) + PerkRank(PerkId.KeenEdge) * 2;
                if (Inventory.Weapon?.Id == ItemId.EmberBlade)
                {
                    attack += System.Math.Min(5, LightRadius / 2 + 1);
                }

                return MightTurns > 0 ? attack + MightBonus : attack;
            }
        }

        /// <summary>Thrown knives do not depend on the wielded weapon.</summary>
        public int ThrownAttack =>
            5 + Level / 2 + PerkRank(PerkId.KnifeDancer) * 4 + (MightTurns > 0 ? MightBonus : 0);

        public override int Defense =>
            Level / 4 + (Inventory.Armor?.Defense ?? 0) + PerkRank(PerkId.ThickSkin);

        public override int Accuracy => 92 + (Inventory.Weapon?.Accuracy ?? 0);

        public override int Evasion => 4 + PerkRank(PerkId.LightFeet) * 8;

        public int PerkRank(PerkId id) => _perks.Count(p => p == id);

        internal void AddPerk(PerkId id) => _perks.Add(id);

        private bool HasCharm(ItemId id) => Inventory.Charm?.Id == id;
    }
}
