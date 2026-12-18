using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trapped.Gameplay
{
    [Serializable]
    public class Maze15MapData
    {
        public int grid = 15;
        public float cellMetres = 6f;
        public float wallThickness = 0.8f;
        public float wallHeight = 10f;
        public string[] horizontal;
        public string[] vertical;
        public WallBoxData[] walls;
        public CellCoord[] routeCells;
        public MarkerData[] markers;
        public StageData[] stages;
        public FloorCellData[] floorPlan;
        public float bridgeGapMetres = 5.2f;
    }

    [Serializable]
    public class WallBoxData
    {
        public string id;
        public float[] center;
        public float[] size;
    }

    [Serializable]
    public class CellCoord
    {
        public int c;
        public int r;
    }

    [Serializable]
    public class MarkerData
    {
        public string id;
        public int c;
        public int r;
    }

    [Serializable]
    public class StageData
    {
        public string id;
        public string type;
        public bool required;
        public float x;
        public float z;
        public float approachY;
        public float destinationY;
    }

    [Serializable]
    public class FloorCellData
    {
        public int c;
        public int r;
        public float x;
        public float z;
        public float topY;
        public string kind;
    }

    public static class Maze15MapHelper
    {
        public static Vector3 CellToLocal(int c, int r, float y = 0f)
        {
            return new Vector3(6f * (c - 7), y, 6f * (7 - r));
        }
    }
}
