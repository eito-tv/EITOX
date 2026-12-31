namespace ModLoader.Services.Crosshair;

/// <summary>What a crosshair is made of. Their names are in the saved designs.</summary>
public enum PieceKind
{
    Dot,
    Cross,
    Line,
    Square,
    Circle,
    Arrow,
    Heart,
    Star,
    Picture,
}

/// <summary>
/// A piece. The measures are pixels of a screen of 1080 lines (<see cref="CrosshairPainter.ScreenLines"/>) and start in the
/// middle, where the bullets go; y goes down.
/// </summary>
public sealed record CrosshairPiece
{
    public required string Id { get; init; }
    public PieceKind Kind { get; init; }

    /// <summary>From one end to the other; of a picture, its long side.</summary>
    public double Size { get; init; } = 28;

    public double Thickness { get; init; } = 2;

    /// <summary>What is left empty around the middle; in a circle and a square, how much their sides open.</summary>
    public double Gap { get; init; }

    /// <summary>Of a cross: 4, 3 (without the one on top), 2 (the sides) or 1 (the one on the right).</summary>
    public int Arms { get; init; } = 4;

    /// <summary>In degrees, to the right.</summary>
    public int Turn { get; init; }

    public double X { get; init; }
    public double Y { get; init; }

    /// <summary>0xRRGGBB. A picture has its own.</summary>
    public int Color { get; init; } = CrosshairLook.FirstColor;

    /// <summary>The picture, in the folder of its design.</summary>
    public string? File { get; init; }

    public static string NewId() => Guid.NewGuid().ToString("N")[..8];

    /// <summary>One to begin with, that is seen well with the others.</summary>
    public static CrosshairPiece New(PieceKind kind, int color) => new CrosshairPiece { Id = NewId(), Kind = kind, Color = color } with
    {
        Size = kind switch { PieceKind.Dot => 6, PieceKind.Arrow => 20, PieceKind.Heart or PieceKind.Star => 24, PieceKind.Picture => 48, _ => 28 },
    };
}

/// <summary>A crosshair, whole.</summary>
public sealed record CrosshairLook
{
    public const int FirstColor = 0x00FFFF;
    public const int MostPieces = 12;

    /// <summary>The one under the rest first.</summary>
    public IReadOnlyList<CrosshairPiece> Pieces { get; init; } = [];

    /// <summary>Black around everything, in pixels: without it a crosshair is lost over something of its colour.</summary>
    public int Outline { get; init; } = 1;

    /// <summary>How much it is seen, 20 to 100.</summary>
    public int Opacity { get; init; } = 100;

    /// <summary>Same crosshair, whatever list it is in.</summary>
    public bool IsLike(CrosshairLook other) => other is not null && Outline == other.Outline && Opacity == other.Opacity && Pieces.SequenceEqual(other.Pieces);
}

/// <summary>A crosshair to begin with.</summary>
public sealed record CrosshairShape(string Name, IReadOnlyList<CrosshairPiece> Pieces)
{
    /// <summary>In a colour, ready to change.</summary>
    public IReadOnlyList<CrosshairPiece> In(int color) => [.. Pieces.Select(p => p with { Id = CrosshairPiece.NewId(), Color = color })];

    public static IReadOnlyList<CrosshairShape> All { get; } =
    [
        new("Punto", [Piece(PieceKind.Dot, 8)]),
        new("Cruz", [Piece(PieceKind.Cross, 26)]),
        new("Cruz abierta", [Piece(PieceKind.Cross, 34, gap: 7)]),
        new("Cruz y punto", [Piece(PieceKind.Cross, 36, gap: 8), Piece(PieceKind.Dot, 5)]),
        new("Tres líneas", [Piece(PieceKind.Cross, 36, gap: 7) with { Arms = 3 }, Piece(PieceKind.Dot, 5)]),
        new("Equis", [Piece(PieceKind.Cross, 30) with { Turn = 45 }]),
        new("Círculo", [Piece(PieceKind.Circle, 30)]),
        new("Círculo y punto", [Piece(PieceKind.Circle, 32), Piece(PieceKind.Dot, 5)]),
        new("Círculo abierto", [Piece(PieceKind.Circle, 34, gap: 5), Piece(PieceKind.Dot, 5)]),
        new("Cuadro", [Piece(PieceKind.Square, 26)]),
        new("Esquinas", [Piece(PieceKind.Square, 30, gap: 8), Piece(PieceKind.Dot, 4)]),
        new("Rombo", [Piece(PieceKind.Square, 20) with { Turn = 45 }]),
        new("Flecha", [Piece(PieceKind.Arrow, 24) with { Thickness = 3 }]),
        new("Corazón", [Piece(PieceKind.Heart, 24)]),
        new("Estrella", [Piece(PieceKind.Star, 26)]),
    ];

    private static CrosshairPiece Piece(PieceKind kind, double size, double gap = 0) => new() { Id = string.Empty, Kind = kind, Size = size, Gap = gap };
}
