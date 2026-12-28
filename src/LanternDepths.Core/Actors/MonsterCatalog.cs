using System;
using System.Collections.Generic;

namespace LanternDepths.Core.Actors
{
    /// <summary>Base numbers of a monster kind on the first floor where it appears.</summary>
    public sealed class MonsterDef
    {
        public MonsterDef(
            MonsterKind kind, string name, string hint, int hp, int attack, int defense,
            int accuracy, int evasion, int xp, int minFloor, int weight)
        {
            Kind = kind;
            Name = name;
            Hint = hint;
            Hp = hp;
            Attack = attack;
            Defense = defense;
            Accuracy = accuracy;
            Evasion = evasion;
            Xp = xp;
            MinFloor = minFloor;
            Weight = weight;
        }

        public MonsterKind Kind { get; }
        public string Name { get; }

        /// <summary>One-line behaviour description shown when inspecting it.</summary>
        public string Hint { get; }
        public int Hp { get; }
        public int Attack { get; }
        public int Defense { get; }
        public int Accuracy { get; }
        public int Evasion { get; }
        public int Xp { get; }
        public int MinFloor { get; }
        public int Weight { get; }
    }

    public static class MonsterCatalog
    {
        private static readonly MonsterDef[] Definitions =
        {
            new MonsterDef(MonsterKind.Rat, "cellar rat", "Hunts in packs, runs when hurt",
                hp: 8, attack: 5, defense: 0, accuracy: 85, evasion: 5, xp: 3, minFloor: 1, weight: 30),
            new MonsterDef(MonsterKind.Moth, "lamp moth", "Drawn to light, drinks your oil",
                hp: 9, attack: 4, defense: 0, accuracy: 85, evasion: 25, xp: 4, minFloor: 1, weight: 18),
            new MonsterDef(MonsterKind.Archer, "bone archer", "Shoots and keeps its distance",
                hp: 13, attack: 6, defense: 0, accuracy: 80, evasion: 5, xp: 7, minFloor: 2, weight: 18),
            new MonsterDef(MonsterKind.Shade, "shade", "Fears bright light, deadly in the dark",
                hp: 20, attack: 10, defense: 1, accuracy: 88, evasion: 10, xp: 9, minFloor: 3, weight: 18),
            new MonsterDef(MonsterKind.Brute, "stone brute", "Slow. Step away from its slam",
                hp: 42, attack: 17, defense: 3, accuracy: 95, evasion: 0, xp: 15, minFloor: 4, weight: 14),
            new MonsterDef(MonsterKind.Acolyte, "ash acolyte", "Mends allies and calls rats",
                hp: 24, attack: 11, defense: 1, accuracy: 82, evasion: 5, xp: 13, minFloor: 5, weight: 13),
            new MonsterDef(MonsterKind.Boss, "the Wick Eater", "Every lit brazier weakens its hide",
                hp: 230, attack: 21, defense: 0, accuracy: 90, evasion: 0, xp: 0, minFloor: 8, weight: 0),
        };

        public static IReadOnlyList<MonsterDef> All => Definitions;

        public static MonsterDef Get(MonsterKind kind) => Definitions[(int)kind];

        /// <summary>Deeper floors make every kind a bit tougher than when it was first met.</summary>
        public static Monster Create(MonsterKind kind, int floor)
        {
            MonsterDef def = Get(kind);
            int depth = Math.Max(0, floor - def.MinFloor);
            return new Monster(kind, def.Hp + def.Hp * depth * 20 / 100, def.Attack + depth * 3 / 2);
        }
    }
}
