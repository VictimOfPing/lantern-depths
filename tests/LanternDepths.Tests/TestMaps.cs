using LanternDepths.Core.Actors;
using LanternDepths.Core.Common;
using LanternDepths.Core.Session;
using LanternDepths.Core.World;

namespace LanternDepths.Tests;

/// <summary>Builds small hand-drawn maps so every test states its situation at a glance.</summary>
internal static class TestMaps
{
    /// <summary>'#' wall, '.' floor, '+' closed door, '>' stairs, 'o' brazier, 'O' lit brazier. '@' marks a floor cell.</summary>
    public static DungeonMap Parse(params string[] rows)
    {
        var map = new DungeonMap(rows[0].Length, rows.Length);
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                map[new GridPos(x, y)] = rows[y][x] switch
                {
                    '#' => Tile.Wall,
                    '+' => Tile.DoorClosed,
                    '>' => Tile.StairsDown,
                    'o' => Tile.BrazierUnlit,
                    'O' => Tile.BrazierLit,
                    _ => Tile.Floor,
                };
            }
        }

        return map;
    }

    public static GridPos Find(string[] rows, char symbol)
    {
        for (int y = 0; y < rows.Length; y++)
        {
            int x = rows[y].IndexOf(symbol);
            if (x >= 0) return new GridPos(x, y);
        }

        throw new ArgumentException($"No '{symbol}' in the map.");
    }

    /// <summary>A session with no monsters or items on a drawn map, with the player at '@'.</summary>
    public static GameSession Session(params string[] rows)
    {
        GameSession session = GameSession.NewGame("TEST");
        DungeonMap map = Parse(rows);
        session.Floor = new FloorState(map, [new Room(1, 1, map.Width - 2, map.Height - 2)]);
        session.Player.Position = Find(rows, '@');
        session.RefreshVision();
        session.TakeEvents();
        return session;
    }

    public static Monster AddMonster(
        GameSession session, MonsterKind kind, int x, int y, MonsterState state = MonsterState.Hunting)
    {
        Monster monster = session.Spawn(kind, new GridPos(x, y), summoned: false);
        monster.State = state;
        monster.Target = session.Player.Position;
        return monster;
    }

    public static string[] OpenRoom(int width, int height, int playerX, int playerY)
    {
        var rows = new string[height];
        for (int y = 0; y < height; y++)
        {
            char[] row = new char[width];
            for (int x = 0; x < width; x++)
            {
                bool border = x == 0 || y == 0 || x == width - 1 || y == height - 1;
                row[x] = border ? '#' : x == playerX && y == playerY ? '@' : '.';
            }

            rows[y] = new string(row);
        }

        return rows;
    }
}
