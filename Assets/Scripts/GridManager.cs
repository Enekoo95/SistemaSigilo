using System.Collections.Generic;
using UnityEngine;

namespace StealthAI.Grid
{
    public enum TileType { Walkable, Obstacle, Dark }

    [System.Serializable]
    public class GridTile
    {
        public int x, y;

        public TileType type;

        public bool isWalkable => type != TileType.Obstacle;

        public int dynamicCost = 1;

        public int movementCost
        {
            get
            {
                if (type == TileType.Dark)
                    return dynamicCost;

                return 1;
            }
        }

        public int gCost;
        public int hCost;

        public int fCost => gCost + hCost;

        public GridTile parent;

        public GridTile(int x, int y, TileType type)
        {
            this.x = x;
            this.y = y;
            this.type = type;

            dynamicCost =
                type == TileType.Dark
                ? 10
                : 1;
        }

        public void Reset()
        {
            gCost = 0;
            hCost = 0;
            parent = null;
        }
    }

    public class GridManager : MonoBehaviour
    {
        public static GridManager Instance { get; private set; }

        [Header("Grid Settings")]
        public int width = 20;
        public int height = 20;
        public float cellSize = 1f;
        public Vector3 originPosition = Vector3.zero;

        [Header("Visual")]
        public GameObject walkableTilePrefab;
        public GameObject obstacleTilePrefab;
        public GameObject darkTilePrefab;

        [Header("Grid Layout (0=Walkable, 1=Obstacle, 2=Dark)")]
        [TextArea(10, 20)]
        public string gridLayout = "";

        private GridTile[,] grid;
        private Dictionary<Vector2Int, GameObject> tileObjects = new Dictionary<Vector2Int, GameObject>();

        // Default map layout
        private int[,] defaultLayout = new int[,]
        {
            {1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1},
            {1,0,0,0,0,0,0,0,0,1,0,0,0,0,0,0,0,0,0,1},
            {1,0,0,0,0,0,0,0,0,1,0,0,0,0,0,0,0,0,0,1},
            {1,0,0,2,2,2,0,0,0,1,0,0,2,2,2,0,0,0,0,1},
            {1,0,0,2,2,2,0,0,0,0,0,0,2,2,2,0,0,0,0,1},
            {1,0,0,2,2,2,0,0,0,1,0,0,2,2,2,0,0,0,0,1},
            {1,0,0,0,0,0,0,0,0,1,0,0,0,0,0,0,0,0,0,1},
            {1,0,0,0,0,0,1,1,1,1,0,1,1,0,0,0,0,0,0,1},
            {1,0,0,0,0,0,1,0,0,0,0,0,1,0,0,0,0,0,0,1},
            {1,1,1,0,0,0,1,0,0,0,0,0,1,0,0,0,1,1,1,1},
            {1,0,0,0,0,0,1,0,0,0,0,0,1,0,0,0,0,0,0,1},
            {1,0,0,0,0,0,1,1,0,1,1,1,1,0,0,0,0,0,0,1},
            {1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,1},
            {1,0,2,2,0,0,0,0,0,0,0,0,0,0,0,2,2,0,0,1},
            {1,0,2,2,0,0,0,1,1,0,0,1,1,0,0,2,2,0,0,1},
            {1,0,0,0,0,0,0,1,1,0,0,1,1,0,0,0,0,0,0,1},
            {1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,1},
            {1,0,0,0,2,2,2,2,0,0,0,0,2,2,2,2,0,0,0,1},
            {1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,1},
            {1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1}
        };

        void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);

            InitializeGrid();
        }

        void InitializeGrid()
        {
            grid = new GridTile[width, height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int layoutX = x;
                    int layoutY = height - 1 - y; // Flip Y for Unity coordinate system

                    TileType type = TileType.Walkable;
                    if (layoutY < defaultLayout.GetLength(0) && layoutX < defaultLayout.GetLength(1))
                    {
                        int val = defaultLayout[layoutY, layoutX];
                        type = val == 1 ? TileType.Obstacle : (val == 2 ? TileType.Dark : TileType.Walkable);
                    }

                    grid[x, y] = new GridTile(x, y, type);
                    SpawnTileVisual(x, y, type);
                }
            }

            Debug.Log($"[GridManager] Grid initialized: {width}x{height}");
        }

        void SpawnTileVisual(int x, int y, TileType type)
        {
            GameObject prefab = type switch
            {
                TileType.Obstacle => obstacleTilePrefab,
                TileType.Dark => darkTilePrefab,
                _ => walkableTilePrefab
            };

            if (prefab == null) return;

            Vector3 pos = GetWorldPosition(x, y);
            GameObject tile = Instantiate(prefab, pos, Quaternion.identity, transform);
            tile.name = $"Tile_{x}_{y}_{type}";
            tileObjects[new Vector2Int(x, y)] = tile;
        }


        public List<Vector3> FindPath(Vector3 startWorld, Vector3 endWorld, bool ignoreDetectionCost = false)
        {
            GetGridPosition(startWorld, out int startX, out int startY);
            GetGridPosition(endWorld, out int endX, out int endY);

            return FindPath(startX, startY, endX, endY, ignoreDetectionCost);
        }

        public List<Vector3> FindPath(int startX, int startY, int endX, int endY, bool ignoreDetectionCost = false)
        {
            if (!IsInsideGrid(startX, startY) || !IsInsideGrid(endX, endY)) return null;
            if (!grid[endX, endY].isWalkable) return null;

            // Reset all tiles
            foreach (var tile in grid) tile.Reset();

            List<GridTile> openSet = new List<GridTile>();
            HashSet<GridTile> closedSet = new HashSet<GridTile>();

            GridTile startNode = grid[startX, startY];
            GridTile endNode = grid[endX, endY];

            openSet.Add(startNode);

            while (openSet.Count > 0)
            {
                GridTile current = GetLowestFCost(openSet);

                if (current == endNode)
                    return RetracePath(startNode, endNode);

                openSet.Remove(current);
                closedSet.Add(current);

                foreach (GridTile neighbor in GetNeighbors(current))
                {
                    if (!neighbor.isWalkable || closedSet.Contains(neighbor)) continue;

                    int tileCost = ignoreDetectionCost? 1 : neighbor.movementCost;

                    int detectionCost = 0;

                    if (neighbor.type == TileType.Dark)
                    {
                        detectionCost = 30;
                    }

                    int newGCost = current.gCost + GetDistance(current, neighbor) * tileCost + detectionCost;

                    if (newGCost < neighbor.gCost || !openSet.Contains(neighbor))
                    {
                        neighbor.gCost = newGCost;
                        neighbor.hCost = GetDistance(neighbor, endNode);
                        neighbor.parent = current;

                        if (!openSet.Contains(neighbor))
                            openSet.Add(neighbor);
                    }
                }
            }

            return null; // No path found
        }

        List<Vector3> RetracePath(GridTile start, GridTile end)
        {
            List<Vector3> path = new List<Vector3>();
            GridTile current = end;

            while (current != start)
            {
                path.Add(GetWorldPosition(current.x, current.y));
                current = current.parent;
            }

            path.Reverse();
            return path;
        }

        GridTile GetLowestFCost(List<GridTile> list)
        {
            GridTile lowest = list[0];
            foreach (var t in list)
            {
                if (t.fCost < lowest.fCost || (t.fCost == lowest.fCost && t.hCost < lowest.hCost))
                    lowest = t;
            }
            return lowest;
        }

        int GetDistance(GridTile a, GridTile b)
        {
            int dx = Mathf.Abs(a.x - b.x);
            int dy = Mathf.Abs(a.y - b.y);
            return dx > dy ? 14 * dy + 10 * (dx - dy) : 14 * dx + 10 * (dy - dx);
        }

        List<GridTile> GetNeighbors(GridTile tile)
        {
            List<GridTile> neighbors = new List<GridTile>();
            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };

            for (int i = 0; i < 4; i++)
            {
                int nx = tile.x + dx[i];
                int ny = tile.y + dy[i];
                if (IsInsideGrid(nx, ny))
                    neighbors.Add(grid[nx, ny]);
            }
            return neighbors;
        }

        public Vector3 GetWorldPosition(int x, int y)
        {
            return new Vector3(x * cellSize + cellSize * 0.5f, 0.5f, y * cellSize + cellSize * 0.5f) + originPosition;
        }

        public void GetGridPosition(Vector3 worldPos, out int x, out int y)
        {
            x = Mathf.FloorToInt((worldPos.x - originPosition.x) / cellSize);
            y = Mathf.FloorToInt((worldPos.z - originPosition.z) / cellSize);
        }

        public GridTile GetTile(int x, int y) => IsInsideGrid(x, y) ? grid[x, y] : null;

        public GridTile GetTileAtWorld(Vector3 worldPos)
        {
            GetGridPosition(worldPos, out int x, out int y);
            return GetTile(x, y);
        }

        public bool IsInsideGrid(int x, int y) => x >= 0 && x < width && y >= 0 && y < height;

        public bool IsDarkTile(Vector3 worldPos)
        {
            var tile = GetTileAtWorld(worldPos);
            return tile != null && tile.type == TileType.Dark;
        }
        public void SetTileDark(Vector3 worldPos, bool dark)
        {
            GetGridPosition(worldPos, out int x, out int y);

            if (!IsInsideGrid(x, y))
                return;

            GridTile tile = grid[x, y];

            tile.type =
                dark
                ? TileType.Dark
                : TileType.Walkable;

            tile.dynamicCost =
                dark
                ? 10
                : 1;
        }

        public Vector3 GetRandomWalkableTile()
        {
            List<GridTile> walkable = new List<GridTile>();
            foreach (var t in grid)
                if (t.isWalkable) walkable.Add(t);

            var picked = walkable[Random.Range(0, walkable.Count)];
            return GetWorldPosition(picked.x, picked.y);
        }

        void OnDrawGizmos()
        {
            if (grid == null) return;
            foreach (var tile in grid)
            {
                Gizmos.color = tile.type switch
                {
                    TileType.Obstacle => new Color(0.8f, 0.1f, 0.1f, 0.4f),
                    TileType.Dark => new Color(0.1f, 0.1f, 0.5f, 0.4f),
                    _ => new Color(0.2f, 0.8f, 0.2f, 0.1f)
                };
                Gizmos.DrawCube(GetWorldPosition(tile.x, tile.y), Vector3.one * cellSize * 0.9f);
            }
        }

    }
}