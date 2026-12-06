using Godot;

public partial class DebrisFieldSpawner : Node2D
{
    [Export] public PackedScene CoinPrefab { get; set; }
    [Export] public int CellSize { get; set; } = 128;
    [Export] public float MaxJitter { get; set; } = 48.0f;
    [Export] public float SpawnDensity { get; set; } = 0.6f;

    public void GenerateDebrisField(int sectorWidth, int sectorHeight)
    {
        if (CoinPrefab == null || sectorWidth <= 0 || sectorHeight <= 0 || CellSize <= 0)
            return;

        float density = Mathf.Clamp(SpawnDensity, 0.0f, 1.0f);
        float jitter = Mathf.Min(MaxJitter, CellSize * 0.5f - 1.0f);
        if (jitter < 0.0f) jitter = 0.0f;

        int columns = (int)((float)sectorWidth / CellSize);
        int rows = (int)((float)sectorHeight / CellSize);

        Vector2 sectorHalf = new Vector2(sectorWidth, sectorHeight) * 0.5f;
        Vector2 origin = GlobalPosition - sectorHalf;
        float halfCell = CellSize * 0.5f;

        for (int gy = 0; gy < rows; gy++)
        {
            for (int gx = 0; gx < columns; gx++)
            {
                if (GD.Randf() > density) continue;

                Vector2 cellCenter = origin + new Vector2(gx, gy) * CellSize + new Vector2(halfCell, halfCell);
                Vector2 jitterOffset = new Vector2(
                    (float)GD.RandRange(-jitter, jitter),
                    (float)GD.RandRange(-jitter, jitter));

                var coin = CoinPrefab.Instantiate<Node2D>();
                AddChild(coin);
                coin.GlobalPosition = cellCenter + jitterOffset;
            }
        }
    }
}