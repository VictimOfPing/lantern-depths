using System.Collections.Generic;
using System.Linq;
using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Items;

namespace LanternDepths.Core.World
{
    /// <summary>Decides which monsters and items a freshly generated floor contains.</summary>
    public static class FloorPopulator
    {
        /// <summary>
        /// Equipment is not left to luck: each floor holds one fixed upgrade, so a run never fails
        /// because the dungeon forgot to drop a weapon. Everything else is random.
        /// </summary>
        private static readonly ItemId[] GuaranteedGear =
        {
            ItemId.LeatherCoat, ItemId.ShortSword, ItemId.ChainShirt, ItemId.WarAxe,
            ItemId.WickCharm, ItemId.WardenPlate, ItemId.EmberBlade,
        };

        public static void Populate(FloorState floor, FloorLayout layout, int floorNumber, bool isBossFloor, Rng rng)
        {
            if (isBossFloor)
            {
                PopulateBossFloor(floor, layout, floorNumber);
                return;
            }

            AddItems(floor, floorNumber, rng);
            AddMonsters(floor, floorNumber, rng);
        }

        /// <summary>Weighted choice among the kinds that can appear on the floor.</summary>
        public static MonsterKind PickMonster(int floorNumber, Rng rng)
        {
            List<MonsterDef> candidates = MonsterCatalog.All
                .Where(d => d.Weight > 0 && d.MinFloor <= floorNumber)
                .ToList();
            int roll = rng.Next(candidates.Sum(d => d.Weight));
            foreach (MonsterDef def in candidates)
            {
                roll -= def.Weight;
                if (roll < 0) return def.Kind;
            }

            return candidates[0].Kind;
        }

        public static ItemId PickItem(int floorNumber, Rng rng)
        {
            List<ItemDef> candidates = ItemCatalog.All
                .Where(d => d.Weight > 0 && d.MinFloor <= floorNumber)
                .ToList();
            int roll = rng.Next(candidates.Sum(d => d.Weight));
            foreach (ItemDef def in candidates)
            {
                roll -= def.Weight;
                if (roll < 0) return def.Id;
            }

            return candidates[0].Id;
        }

        /// <summary>Knives come in small bundles, everything else one at a time.</summary>
        public static int StackSize(ItemId id, Rng rng) => id == ItemId.ThrowingKnife ? rng.Range(2, 4) : 1;

        private static void PopulateBossFloor(FloorState floor, FloorLayout layout, int floorNumber)
        {
            Monster boss = MonsterCatalog.Create(MonsterKind.Boss, floorNumber);
            boss.Position = layout.Goal;
            floor.Monsters.Add(boss);

            // Last supplies before the fight.
            GridPos start = layout.Start;
            floor.Items.Add(new FloorItem(ItemId.OilFlask, 1, start + new GridPos(-2, -2)));
            floor.Items.Add(new FloorItem(ItemId.HealingPotion, 1, start + new GridPos(-2, 2)));
            floor.Items.Add(new FloorItem(ItemId.ThrowingKnife, 4, start + new GridPos(2, -2)));
        }

        private static void AddItems(FloorState floor, int floorNumber, Rng rng)
        {
            ItemId gear = GuaranteedGear[floorNumber - 1];
            if (gear == ItemId.WickCharm && rng.Chance(50))
            {
                gear = ItemId.OwlCharm;
            }

            var loot = new List<ItemId> { gear, ItemId.OilFlask };
            if (floorNumber % 2 == 0)
            {
                loot.Add(ItemId.HealingPotion);
            }

            int extra = rng.Range(3, 4);
            for (int i = 0; i < extra; i++)
            {
                loot.Add(PickItem(floorNumber, rng));
            }

            foreach (ItemId id in loot)
            {
                if (FindSpawnCell(floor, rng, skipStartRoom: false) is GridPos pos)
                {
                    floor.Items.Add(new FloorItem(id, StackSize(id, rng), pos));
                }
            }
        }

        private static void AddMonsters(FloorState floor, int floorNumber, Rng rng)
        {
            int groups = 6 + floorNumber * 2 / 3 + rng.Range(0, 1);
            for (int i = 0; i < groups; i++)
            {
                MonsterKind kind = PickMonster(floorNumber, rng);
                int size = kind == MonsterKind.Rat ? rng.Range(2, 3) : 1;
                if (!(FindSpawnCell(floor, rng, skipStartRoom: true) is GridPos anchor))
                {
                    continue;
                }

                MonsterState state = rng.Chance(60) ? MonsterState.Asleep : MonsterState.Wandering;
                foreach (GridPos pos in CellsAround(floor, anchor).Take(size))
                {
                    Monster monster = MonsterCatalog.Create(kind, floorNumber);
                    monster.Position = pos;
                    monster.State = state;
                    floor.Monsters.Add(monster);
                }
            }
        }

        private static GridPos? FindSpawnCell(FloorState floor, Rng rng, bool skipStartRoom)
        {
            for (int attempt = 0; attempt < 100; attempt++)
            {
                Room room = floor.Rooms[rng.Range(skipStartRoom ? 1 : 0, floor.Rooms.Count - 1)];
                var pos = new GridPos(
                    rng.Range(room.X, room.X + room.Width - 1),
                    rng.Range(room.Y, room.Y + room.Height - 1));
                if (IsFree(floor, pos))
                {
                    return pos;
                }
            }

            return null;
        }

        /// <summary>The cell itself followed by its free neighbours.</summary>
        internal static IEnumerable<GridPos> CellsAround(FloorState floor, GridPos center) =>
            new[] { center }
                .Concat(GridPos.Directions.Select(d => center + d).Where(p => floor.Map.CanStep(center, p)))
                .Where(p => floor.Map[p] == Tile.Floor && floor.MonsterAt(p) == null);

        private static bool IsFree(FloorState floor, GridPos pos) =>
            floor.Map[pos] == Tile.Floor && floor.MonsterAt(pos) == null && floor.ItemAt(pos) == null;
    }
}
