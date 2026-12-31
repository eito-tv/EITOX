using ModLoader.Services.Crosshair;
using ModLoader.Sprays;

namespace ModLoader.Tests.Crosshair;

public sealed class CrosshairEditorTests
{
    private readonly CrosshairEditor _editor = new();

    private static CrosshairShape Shape(string name) => CrosshairShape.All.Single(s => s.Name == name);

    [Fact]
    public void AnotherShapeKeepsTheColourTheEdgeAndHowMuchItIsSeen()
    {
        _editor.Use(Shape("Cruz"));
        _editor.SetColor(0xFF0000);
        _editor.SetOutline(3);
        _editor.SetOpacity(60);

        _editor.Use(Shape("Corazón"));

        Assert.Equal((0xFF0000, PieceKind.Heart, 3, 60), (_editor.Color, _editor.State.Look.Pieces.Single().Kind, _editor.State.Look.Outline, _editor.State.Look.Opacity));
    }

    [Fact]
    public void TheWholeCrosshairGrowsAroundTheMiddleAndComesBackTheSame()
    {
        _editor.Use(Shape("Cruz y punto"));
        var before = _editor.State.Look;

        _editor.SetSize(90);
        Assert.Equal(90, _editor.Size, 3);
        Assert.Equal(12.5, _editor.State.Look.Pieces[1].Size, 3); // the dot grows with it
        Assert.Equal(2, _editor.Thickness);

        _editor.SetSize(5);
        _editor.SetSize(36);
        Assert.Equal(before.Pieces.Select(p => Math.Round(p.Gap, 6)), _editor.State.Look.Pieces.Select(p => Math.Round(p.Gap, 6)));
    }

    [Fact]
    public void ASliderIsUndoneAtOnceAndEachPieceByItself()
    {
        _editor.Add(PieceKind.Cross);
        _editor.Add(PieceKind.Dot);
        for (var i = 5; i < 20; i++)
        {
            _editor.Change("size", p => p with { Size = i });
        }

        _editor.Undo();
        Assert.Equal(6, _editor.State.Selected!.Size);
        _editor.Undo();
        Assert.Equal(PieceKind.Cross, _editor.State.Look.Pieces.Single().Kind);
        _editor.Redo();
        _editor.Redo();
        Assert.Equal(19, _editor.State.Look.Pieces[1].Size);
    }

    [Fact]
    public void TheColourIsOfTheSelectedPieceOrOfAll()
    {
        _editor.Use(Shape("Cruz y punto"));
        _editor.Select(_editor.State.Look.Pieces[1].Id);
        _editor.SetColor(0xFF0000);
        Assert.Equal([CrosshairLook.FirstColor, 0xFF0000], _editor.State.Look.Pieces.Select(p => p.Color));

        _editor.Select(null);
        _editor.SetColor(0xFFFFFF);
        Assert.All(_editor.State.Look.Pieces, p => Assert.Equal(0xFFFFFF, p.Color));
    }

    [Fact]
    public void AMoveSticksToTheMiddleAndIsUndoneAtOnce()
    {
        _editor.Add(PieceKind.Dot);
        _editor.BeginMove();
        _editor.MoveBy(10, 1, near: 2);
        Assert.True(_editor.IsOnMiddleY);
        _editor.MoveBy(20, 1.5, near: 2);
        _editor.EndMove();

        Assert.Equal((20, 0), (_editor.State.Selected!.X, _editor.State.Selected.Y));
        Assert.False(_editor.IsOnMiddleY);
        _editor.Undo();
        Assert.Equal(0, _editor.State.Selected!.X);
    }

    [Fact]
    public void AMoveCutShortIsUndoneByItself()
    {
        _editor.Add(PieceKind.Dot);
        _editor.BeginMove();
        _editor.MoveBy(10, 0, 0); // the button was let go outside: nobody says it ended
        _editor.BeginMove();
        _editor.MoveBy(5, 0, 0);
        _editor.EndMove();

        _editor.Undo();
        Assert.Equal(10, _editor.State.Selected!.X);
        _editor.Undo();
        Assert.Equal(0, _editor.State.Selected!.X);
    }

    [Fact]
    public void NothingGetsOutOfWhatTheGameCanShow()
    {
        _editor.Add(PieceKind.Star);
        _editor.Change("size", p => p with { Size = 9999 });
        _editor.BeginMove();
        _editor.MoveBy(5000, -5000, 0);
        _editor.EndMove();
        _editor.Change("gap", p => p with { Gap = -5, Arms = 9, Thickness = 0 });

        Assert.InRange(_editor.State.Area.Reach, 1, CrosshairPainter.MostReach);
        Assert.Equal((0, 4, 1), (_editor.State.Selected!.Gap, _editor.State.Selected.Arms, _editor.State.Selected.Thickness));
    }

    [Fact]
    public void ThereIsALimitOfPieces()
    {
        for (var i = 0; i < 20; i++)
        {
            _editor.Add(PieceKind.Dot);
        }

        Assert.True(_editor.IsFull);
        Assert.Equal(CrosshairLook.MostPieces, _editor.State.Look.Pieces.Count);
    }

    [Fact]
    public void TheOneOnTopIsCaughtAndTheOrderCanChange()
    {
        _editor.Add(PieceKind.Circle);
        _editor.Add(PieceKind.Dot);
        var (circle, dot) = (_editor.State.Look.Pieces[0].Id, _editor.State.Look.Pieces[1].Id);
        Assert.Equal(dot, _editor.PieceAt(1, 1, 2)?.Id);
        Assert.Equal(circle, _editor.PieceAt(12, 0, 2)?.Id);
        Assert.Null(_editor.PieceAt(60, 0, 2));

        _editor.Reorder(circle, 1);
        _editor.Reorder(circle, 1); // already on top
        Assert.Equal([dot, circle], _editor.State.Look.Pieces.Select(p => p.Id));
    }

    [Fact]
    public void APictureAloneOrAsAPiece()
    {
        var picture = RgbaImage.Solid(10, 10, 1, 2, 3);
        _editor.Use(Shape("Cruz"));
        _editor.Add("a.png", picture);
        Assert.Equal(2, _editor.State.Look.Pieces.Count);

        _editor.Use("b.png", picture);
        Assert.Equal("b.png", Assert.Single(_editor.State.Look.Pieces).File);
        Assert.Null(_editor.Thickness);
        _editor.Undo();
        Assert.Equal("a.png", _editor.State.Look.Pieces[1].File);
        Assert.Same(picture, _editor.State.Pictures["a.png"]);
    }

    [Fact]
    public void ItKnowsWhatIsNotSaved()
    {
        _editor.Use(Shape("Cruz"));
        Assert.True(_editor.IsDirty);
        _editor.MarkSaved();
        _editor.Select(_editor.State.Look.Pieces[0].Id);
        Assert.False(_editor.IsDirty); // choosing a piece changes nothing
        _editor.SetOutline(4);
        Assert.True(_editor.IsDirty);
        _editor.Undo();
        Assert.False(_editor.IsDirty);
    }
}
