using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SPINDOWN - Procedural terrain chunk spawner
/// Attach to an empty GameObject in the scene.
/// Chunks are generated ahead of the player and pooled behind.
/// </summary>
public class ChunkSpawner : MonoBehaviour
{
    [Header("References")]
    public Transform player;
    public GameObject obstaclePrefabTree;
    public GameObject obstaclePrefabRock;
    public GameObject rampPrefab;           // optional — small wedge mesh with RampTrigger component

    [Header("Chunk Settings")]
    public int   chunksAhead   = 6;         // how many chunks to keep spawned ahead
    public int   chunksWidth   = 1;         // chunks left/right (keep 1 for now)
    public float chunkLength   = 40f;       // Z length per chunk
    public float chunkWidth    = 20f;       // X width of playable corridor

    [Header("Terrain Noise")]
    public float noiseScale    = 0.08f;
    public float noiseHeight   = 3f;        // amplitude of undulation bumps
    public float slopePerChunk = 1.5f;      // how much lower each chunk is vs the previous
    public int   vertsPerSide  = 20;        // mesh resolution per chunk

    [Header("Obstacles")]
    [Range(0f, 1f)]
    public float obstacleChance = 0.4f;     // per cell chance of obstacle spawn
    public int   gridCellsX    = 5;         // scatter grid columns
    public int   gridCellsZ    = 8;         // scatter grid rows
    public float minClearWidth = 3f;        // guaranteed gap in obstacle rows
    public float rampChance    = 0.15f;     // chance a row spawns a ramp instead

    [Header("Difficulty Scaling")]
    public float difficultyInterval = 200f; // distance (m) between difficulty steps
    public float maxObstacleChance  = 0.8f;

    // ── runtime ────────────────────────────────────────────────────
    Queue<GameObject> activeChunks = new Queue<GameObject>();
    float             nextChunkZ   = 0f;
    float             baseY        = 0f;
    int               chunkIndex   = 0;
    float             distanceTravelled => -player.position.z; // player moves in -Z

    void Start()
    {
        // Pre-spawn chunks
        for (int i = 0; i < chunksAhead + 2; i++)
            SpawnChunk();
    }

    void Update()
    {
        if (player == null) return;

        // Scale difficulty
        float difficulty = Mathf.Floor(distanceTravelled / difficultyInterval);
        obstacleChance = Mathf.Min(0.4f + difficulty * 0.08f, maxObstacleChance);

        // Spawn new chunks ahead
        while (nextChunkZ > player.position.z - chunksAhead * chunkLength)
            SpawnChunk();

        // Despawn chunks behind
        while (activeChunks.Count > chunksAhead + 4)
        {
            GameObject old = activeChunks.Dequeue();
            Destroy(old);
        }
    }

    void SpawnChunk()
    {
        GameObject chunk = new GameObject($"Chunk_{chunkIndex}");
        chunk.transform.position = new Vector3(0f, baseY, nextChunkZ);

        // ── Terrain mesh ───────────────────────────────────────────
        BuildTerrainMesh(chunk, chunkIndex);

        // ── Obstacles ─────────────────────────────────────────────
        ScatterObstacles(chunk);

        activeChunks.Enqueue(chunk);

        nextChunkZ -= chunkLength;
        baseY      -= slopePerChunk;
        chunkIndex++;
    }

    void BuildTerrainMesh(GameObject chunk, int chunkIdx)
    {
        int vx = vertsPerSide;
        int vz = vertsPerSide;

        Vector3[] verts    = new Vector3[vx * vz];
        Vector2[] uvs      = new Vector2[vx * vz];
        int[]     tris     = new int[(vx - 1) * (vz - 1) * 6];

        float cellX = chunkWidth / (vx - 1);
        float cellZ = chunkLength / (vz - 1);

        for (int z = 0; z < vz; z++)
        {
            for (int x = 0; x < vx; x++)
            {
                int idx = z * vx + x;
                float wx = -chunkWidth * 0.5f + x * cellX;
                float wz = -z * cellZ;

                // World-space noise coords for seamless seams between chunks
                float noiseX = (wx)                           * noiseScale;
                float noiseZ = (chunkIdx * chunkLength + z * cellZ) * noiseScale;
                float ny     = Mathf.PerlinNoise(noiseX, noiseZ) * noiseHeight;

                verts[idx] = new Vector3(wx, ny, wz);
                uvs[idx]   = new Vector2((float)x / (vx - 1), (float)z / (vz - 1));
            }
        }

        int t = 0;
        for (int z = 0; z < vz - 1; z++)
        {
            for (int x = 0; x < vx - 1; x++)
            {
                int bl = z * vx + x;
                int br = bl + 1;
                int tl = bl + vx;
                int tr = tl + 1;

                tris[t++] = bl; tris[t++] = tl; tris[t++] = tr;
                tris[t++] = bl; tris[t++] = tr; tris[t++] = br;
            }
        }

        Mesh mesh = new Mesh { name = $"ChunkMesh_{chunkIdx}" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();

        MeshFilter   mf = chunk.AddComponent<MeshFilter>();
        MeshRenderer mr = chunk.AddComponent<MeshRenderer>();
        mf.mesh = mesh;
        mr.material = Resources.Load<Material>("TerrainMat") 
                      ?? new Material(Shader.Find("Universal Render Pipeline/Lit"));

        MeshCollider mc = chunk.AddComponent<MeshCollider>();
        mc.sharedMesh = mesh;
        chunk.layer   = LayerMask.NameToLayer("Ground");
    }

    void ScatterObstacles(GameObject chunk)
    {
        float cellW = chunkWidth   / gridCellsX;
        float cellD = chunkLength  / gridCellsZ;
        float halfW = chunkWidth   * 0.5f;

        // Pick one X column per row to guarantee a clear gap
        for (int row = 0; row < gridCellsZ; row++)
        {
            // Skip first and last rows — give player breathing room at chunk edges
            if (row == 0 || row == gridCellsZ - 1) continue;

            float zLocal = -(row + 0.5f) * cellD;

            // Random ramp?
            if (Random.value < rampChance && rampPrefab != null)
            {
                Vector3 rampPos = chunk.transform.position + new Vector3(0f, 0f, zLocal);
                rampPos.y = SampleTerrainY(chunk, rampPos);
                Instantiate(rampPrefab, rampPos, Quaternion.identity, chunk.transform);
                continue;
            }

            // Guarantee a clear corridor in a random column
            int clearCol = Random.Range(0, gridCellsX);

            for (int col = 0; col < gridCellsX; col++)
            {
                if (col == clearCol) continue;                    // guaranteed gap
                if (Random.value > obstacleChance) continue;      // random skip

                float xLocal = -halfW + (col + 0.5f) * cellW + Random.Range(-cellW * 0.3f, cellW * 0.3f);
                float zJitter = Random.Range(-cellD * 0.3f, cellD * 0.3f);

                Vector3 worldPos = chunk.transform.position + new Vector3(xLocal, 0f, zLocal + zJitter);
                worldPos.y = SampleTerrainY(chunk, worldPos) - 0.1f; // slightly embed base

                bool useTree = Random.value > 0.4f;
                GameObject prefab = useTree ? obstaclePrefabTree : obstaclePrefabRock;
                if (prefab == null) continue;

                GameObject obs = Instantiate(prefab, worldPos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), chunk.transform);
                obs.tag = "Obstacle";
                // Random scale variation
                float s = Random.Range(0.8f, 1.4f);
                obs.transform.localScale = Vector3.one * s;
            }
        }
    }

    // Raycast down to find terrain Y at a world XZ position
    float SampleTerrainY(GameObject chunk, Vector3 worldPos)
    {
        Ray ray = new Ray(new Vector3(worldPos.x, chunk.transform.position.y + noiseHeight + 5f, worldPos.z), Vector3.down);
        if (Physics.Raycast(ray, out RaycastHit hit, noiseHeight + 10f, LayerMask.GetMask("Ground")))
            return hit.point.y;
        return chunk.transform.position.y;
    }
}