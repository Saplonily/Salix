namespace Salix.Sample2048;

internal sealed class Board
{
    public const int Size = 4;
    public const int WinningTile = 2048;

    private readonly Random _random;
    private readonly int[,] _tiles = new int[Size, Size];
    private readonly TileMove[] _moves = new TileMove[Size * Size];
    private int _moveCount;

    public readonly struct TileMove
    {
        public TileMove(int value, (int, int) from, (int, int) to)
        {
            Value = value;
            From = from;
            To = to;
        }

        public int Value { get; }
        public (int Row, int Column) From { get; }
        public (int Row, int Column) To { get; }
    }

    public Board(Random random)
    {
        _random = random;
    }

    public int this[int row, int column] => _tiles[row, column];
    public long Score { get; private set; }
    public int HighestTile { get; private set; }
    public bool HasWon => HighestTile >= WinningTile;
    public ReadOnlySpan<TileMove> LastMove => _moves.AsSpan(0, _moveCount);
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
        HighestTile = 0;
        _moveCount = 0;
        SpawnTile();
        SpawnTile();
    }

    public bool Move(MoveDirection direction)
    {
        bool changed = false;
        Span<(int Value, int Offset)> compact = stackalloc (int, int)[Size];
        Span<TileMove> moves = stackalloc TileMove[Size * Size];
        int moveCount = 0;

        for (int line = 0; line < Size; line++)
        {
            int count = 0;
            for (int offset = 0; offset < Size; offset++)
            {
                var (row, column) = Coordinates(direction, line, offset);
                int tile = _tiles[row, column];
                if (tile != 0)
                    compact[count++] = (tile, offset);
            }

            int written = 0;
            for (int index = 0; index < count; index++)
            {
                var (tile, offset) = compact[index];
                var destination = Coordinates(direction, line, written++);
                moves[moveCount++] = new(tile, Coordinates(direction, line, offset), destination);
                if (index + 1 < count && tile == compact[index + 1].Value)
                {
                    moves[moveCount++] = new(tile, Coordinates(direction, line, compact[++index].Offset), destination);
                    tile *= 2;
                    Score += tile;
                    HighestTile = Math.Max(HighestTile, tile);
                }

                changed |= SetCell(destination, tile);
            }

            while (written < Size)
                changed |= SetCell(Coordinates(direction, line, written++), 0);
        }

        if (changed)
        {
            moves[..moveCount].CopyTo(_moves);
            _moveCount = moveCount;
            SpawnTile();
        }

        return changed;
    }

    private static (int Row, int Column) Coordinates(MoveDirection direction, int line, int offset)
        => direction switch
        {
            MoveDirection.Left => (line, offset),
            MoveDirection.Right => (line, Size - 1 - offset),
            MoveDirection.Up => (offset, line),
            MoveDirection.Down => (Size - 1 - offset, line),
            _ => throw new ArgumentOutOfRangeException(nameof(direction))
        };

    private bool SetCell((int Row, int Column) position, int tile)
    {
        ref int cell = ref _tiles[position.Row, position.Column];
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
        int value = _random.Next(10) == 0 ? 4 : 2;
        _tiles[LastSpawn.Row, LastSpawn.Column] = value;
        HighestTile = Math.Max(HighestTile, value);
    }
}
