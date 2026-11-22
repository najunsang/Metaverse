using System;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using UnityEngine;

internal sealed class TreasureSpawnLayout
{
    internal const string RoomKey = "ti_treasure_layout";
    private const int CommonCount = 8;
    private const int RareCount = 2;

    private readonly Dictionary<string, (Transform Point, bool Rare)> points =
        new Dictionary<string, (Transform, bool)>(StringComparer.Ordinal);
    private readonly List<string> common = new List<string>();
    private readonly List<string> rare = new List<string>();
    private readonly bool configured;

    internal TreasureSpawnLayout(Transform commonRoot, Transform rareRoot)
    {
        var positions = new HashSet<Vector3>();
        configured = AddPoints(commonRoot, false, common, positions) &&
                     AddPoints(rareRoot, true, rare, positions) &&
                     common.Count >= CommonCount && rare.Count >= RareCount;
    }

    internal bool TryDraw(TreasureChest[] chests, out Hashtable layout)
    {
        layout = new Hashtable();
        if (!configured)
        {
            return false;
        }

        var commonPool = new List<string>(common);
        var rarePool = new List<string>(rare);
        foreach (TreasureChest chest in chests)
        {
            if (chest.IsFinalTreasure)
            {
                continue;
            }

            List<string> pool = chest.IsRare ? rarePool : commonPool;
            if (pool.Count == 0)
            {
                return false;
            }

            int index = UnityEngine.Random.Range(0, pool.Count);
            layout[chest.TreasureId] = pool[index];
            pool.RemoveAt(index);
        }

        return common.Count - commonPool.Count == CommonCount &&
               rare.Count - rarePool.Count == RareCount;
    }

    internal bool TryResolve(Hashtable layout, TreasureChest[] chests,
        Dictionary<TreasureChest, Transform> resolved)
    {
        if (!configured || layout.Count != CommonCount + RareCount)
        {
            return false;
        }

        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (TreasureChest chest in chests)
        {
            if (chest == null)
            {
                return false;
            }

            if (chest.IsFinalTreasure)
            {
                continue;
            }

            if (!layout.TryGetValue(chest.TreasureId, out object value) ||
                value is not string id || !points.TryGetValue(id, out var spawn) ||
                spawn.Point == null || spawn.Rare != chest.IsRare || !used.Add(id))
            {
                return false;
            }

            resolved.Add(chest, spawn.Point);
        }

        return resolved.Count == layout.Count;
    }

    private bool AddPoints(Transform root, bool isRare, List<string> pool, HashSet<Vector3> positions)
    {
        if (root == null || !root.gameObject.activeInHierarchy)
        {
            return false;
        }

        foreach (Transform point in root)
        {
            if (!point.gameObject.activeSelf || string.IsNullOrWhiteSpace(point.name) ||
                points.ContainsKey(point.name) || !positions.Add(point.position))
            {
                return false;
            }

            points.Add(point.name, (point, isRare));
            pool.Add(point.name);
        }

        return true;
    }
}
