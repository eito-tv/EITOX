using ModLoader.Services.Crosshair;
using ModLoader.Sprays;

namespace ModLoader.Tests.Crosshair;

/// <summary>What is drawn is what the game shows: in its middle, sharp and the size that was asked for.</summary>
public sealed class CrosshairPainterTests
{
    private static readonly Dictionary<string, RgbaImage> None = [];

    private static CrosshairLook Look(params CrosshairPiece[] pieces) => new() { Pieces = pieces, Outline = 0 };

    private static CrosshairPiece Piece(PieceKind kind, double size) => CrosshairPiece.New(kind, 0x00FF00) with { Size = size };

    private static RgbaImage Paint(CrosshairLook look, int side = 128, double span = 64) => CrosshairPainter.Paint(look, None, side, span);

    private static bool IsSeen(RgbaImage image, double x, double y, double span = 64) =>
        image.Get((int)((x / span * image.Width) + (image.Width / 2.0)), (int)((y / span * image.Height) + (image.Height / 2.0))).A > 127;

    [Theory]
    [InlineData(PieceKind.Dot)]
    [InlineData(PieceKind.Cross)]
    [InlineData(PieceKind.Square)]
    [InlineData(PieceKind.Circle)]
    public void ItIsExactlyInTheMiddle(PieceKind kind)
    {
        var image = Paint(Look(Piece(kind, 30)) with { Outline = 2 });

        Assert.Equal(image.Pixels, ImageOps.Flip(image, horizontal: true).Pixels);
        Assert.Equal(image.Pixels, ImageOps.Flip(image, horizontal: false).Pixels);
        Assert.Equal(image.Pixels, ImageOps.Rotate(image, 1).Pixels);
    }

    [Fact]
    public void EveryShapeIsSeenWhereItSaysAndNoTwoAreTheSame()
    {
        var images = CrosshairShape.All.Select(s =>
        {
            var look = Look([.. s.In(0xFFFFFF)]);
            var image = Paint(look, 256, 64);
            var (area, seen) = (CrosshairPainter.AreaOf(look.Pieces, None), ImageOps.VisibleBounds(image)!.Value);
            Assert.InRange((seen.X / 4.0) - 32, area.Left - 0.5, area.Left + 4);
            Assert.InRange(((seen.X + seen.Width) / 4.0) - 32, area.Right - 4, area.Right + 0.5);
            return Convert.ToBase64String(image.Pixels);
        }).ToList();

        Assert.Equal(images.Count, images.Distinct().Count());
    }

    [Theory]
    [InlineData(4, true, true, true, true)]
    [InlineData(3, false, true, true, true)]
    [InlineData(2, false, false, true, true)]
    [InlineData(1, false, false, false, true)]
    public void ACrossHasTheLinesThatWereAsked(int arms, bool up, bool down, bool left, bool right)
    {
        var image = Paint(Look(Piece(PieceKind.Cross, 30) with { Arms = arms, Gap = 5 }));

        Assert.Equal((up, down, left, right, false), (IsSeen(image, 0, -10), IsSeen(image, 0, 10), IsSeen(image, -10, 0), IsSeen(image, 10, 0), IsSeen(image, 0, 0)));
    }

    [Fact]
    public void TheArrowPointsAtTheMiddle()
    {
        var image = Paint(Look(Piece(PieceKind.Arrow, 24) with { Thickness = 3 }));

        Assert.True(IsSeen(image, 0, 1));
        Assert.False(IsSeen(image, 0, -1));
        Assert.True(IsSeen(image, 8, 10));
    }

    [Fact]
    public void ItCanBeTurnedAndMoved()
    {
        var image = Paint(Look(Piece(PieceKind.Line, 20) with { Turn = 90, X = 10, Y = -5 }));

        Assert.True(IsSeen(image, 10, 3));
        Assert.False(IsSeen(image, 3, -5));
    }

    [Fact]
    public void TheBlackEdgeGoesAroundEverythingAndDoesNotCoverIt()
    {
        var image = Paint(Look(Piece(PieceKind.Dot, 20)) with { Outline = 3 });

        Assert.Equal((0, 255, 0, 255), image.Get(64, 64) is var c ? (c.R, c.G, c.B, c.A) : default);
        Assert.Equal((0, 0, 0, 255), image.Get(64 + 23, 64) is var e ? (e.R, e.G, e.B, e.A) : default); // 11.5 pixels away
        Assert.Equal(0, image.Get(64 + 28, 64).A);
    }

    [Fact]
    public void ItCanBeFaint() => Assert.InRange(Paint(Look(Piece(PieceKind.Dot, 20)) with { Opacity = 50 }).Get(64, 64).A, (byte)126, (byte)128);

    [Fact]
    public void APictureKeepsItsColoursAndItsShape()
    {
        var picture = RgbaImage.Solid(40, 20, 200, 30, 90);
        var look = Look(CrosshairPiece.New(PieceKind.Picture, 0) with { File = "a.png", Size = 40 });

        var image = CrosshairPainter.Paint(look, new Dictionary<string, RgbaImage> { ["a.png"] = picture }, 128, 64);

        Assert.Equal((200, 30, 90, 255), image.Get(64, 64) is var c ? (c.R, c.G, c.B, c.A) : default);
        Assert.True(IsSeen(image, 18, 8));
        Assert.False(IsSeen(image, 0, 12)); // wide, not tall
        Assert.Equal(0, Paint(look).Pixels.Max()); // and without its file nothing breaks
    }

    [Theory]
    [InlineData(8, 16)]
    [InlineData(30, 16)]
    [InlineData(36, 32)]
    [InlineData(100, 64)]
    [InlineData(160, 128)]
    public void InTheGameItTakesTheSmallestSquareWhereItFits(double size, int side)
    {
        var (image, inGame) = CrosshairPainter.ForGame(Look(Piece(PieceKind.Circle, size)) with { Outline = 1 }, None);

        Assert.Equal((side, side * 4), (inGame, image.Width));
        var seen = ImageOps.VisibleBounds(image)!.Value;
        Assert.InRange(seen.Width / 4.0 * 2.25, size + 1, size + 4); // the edge included
    }

    [Fact]
    public void TheTextureIsTheDrawingAndItsEdgesAreNotDark()
    {
        var (image, _) = CrosshairPainter.ForGame(Look(Piece(PieceKind.Dot, 12)), None);

        var read = VtfFile.ReadFrames(CrosshairPainter.Texture(image))[0];

        Assert.Equal(Enumerable.Range(0, image.Width * image.Height).Select(i => image.Pixels[(i * 4) + 3]), Enumerable.Range(0, image.Width * image.Height).Select(i => read.Pixels[(i * 4) + 3]));
        var outside = ImageOps.VisibleBounds(image)!.Value.X - 1;
        Assert.Equal((0, 255, 0), read.Get(outside, 32) is var c ? (c.R, c.G, c.B) : default);
    }
}
