namespace Salix.Sample2048;

internal sealed class Board
{
    public const int Size = 4;
    private const int WinningTile = 2048;

    private readonly Random _random;
    private readonly int[,] _tiles = new int[Size, Size];

    public Board(Random random)
    {
        _random = random;
    }

    public int this[int row, int column] => _tiles[row, column];
    public long Score { get; private set; }
    public bool HasWon { get; private set; }
    public (int Row, int Column) LastSpawn { get; private set; }

    public bool CanMove
    {
        get
        {
            for (int row = 0; row < Size; row++)
            {
                for (int column = 0; column < Size; column++)
                {
                    int tile = _tiles[row, column];
                    if (tile == 0 ||
                        (column + 1 < Size && tile == _tiles[row, column + 1]) ||
                        (row + 1 < Size && tile == _tiles[row + 1, column]))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    public void Reset()
    {
        Array.Clear(_tiles);
        Score = 0;
        HasWon = false;
        SpawnTile();
        SpawnTile();
    }

    public bool Move(MoveDirection direction)
    {
        bool changed = false;
        Span<int> compact = stackalloc int[Size];

        for (int line = 0; line < Size; line++)
        {
            int count = 0;
            for (int offset = 0; offset < Size; offset++)
            {
                int tile = MoveCell(direction, line, offset);
                if (tile != 0)
                    compact[count++] = tile;
            }

            int written = 0;
            for (int index = 0; index < count; index++)
            {
                int tile = compact[index];
                if (index + 1 < count && tile == compact[index + 1])
                {
                    index++;
                    tile *= 2;
                    Score += tile;
                    HasWon |= tile >= WinningTile;
                }

                changed |= SetMoveCell(direction, line, written++, tile);
            }

            while (written < Size)
                changed |= SetMoveCell(direction, line, written++, 0);
        }

        if (changed)
            SpawnTile();

        return changed;
    }

    private ref int MoveCell(MoveDirection direction, int line, int offset)
    {
        (int row, int column) = direction switch
        {
            MoveDirection.Left => (line, offset),
            MoveDirection.Right => (line, Size - 1 - offset),
            MoveDirection.Up => (offset, line),
            MoveDirection.Down => (Size - 1 - offset, line),
            _ => throw new ArgumentOutOfRangeException(nameof(direction))
        };

        return ref _tiles[row, column];
    }

    private bool SetMoveCell(MoveDirection direction, int line, int offset, int tile)
    {
        ref int cell = ref MoveCell(direction, line, offset);
        bool changed = cell != tile;
        cell = tile;
        return changed;
    }

    private void SpawnTile()
    {
        Span<(int Row, int Column)> empty = stackalloc (int, int)[Size * Size];
        int count = 0;
        for (int row = 0; row < Size; row++)
        {
            for (int column = 0; column < Size; column++)
            {
                if (_tiles[row, column] == 0)
                    empty[count++] = (row, column);
            }
        }

        LastSpawn = empty[_random.Next(count)];
        _tiles[LastSpawn.Row, LastSpawn.Column] = _random.Next(10) == 0 ? 4 : 2;
    }
}
