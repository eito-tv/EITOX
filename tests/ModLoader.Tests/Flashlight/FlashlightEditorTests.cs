using ModLoader.Services.Editing;
using ModLoader.Services.Flashlight;
using ModLoader.Sprays;

namespace ModLoader.Tests.Flashlight;

/// <summary>What the player does on the canvas: layers, handles, cutting and undoing.</summary>
public class FlashlightEditorTests
{
    private readonly FlashlightEditor _editor = new();

    private static RgbaImage Opaque(int w = 40, int h = 20) => RgbaImage.Solid(w, h, 200, 10, 10);

    private static RgbaImage CutOut(int w = 40, int h = 20)
    {
        var image = RgbaImage.Solid(w, h, 0, 0, 0, 0);
        for (var y = 2; y < h - 2; y++)
        {
            for (var x = 2; x < w - 2; x++)
            {
                image.Set(x, y, 255, 255, 255, 255);
            }
        }

        return image;
    }

    private EditorLayer Selected => _editor.Selected!;
    private Box Box => _editor.SelectedBox!.Value;

    [Fact]
    public void ACutOutPictureEntersWholeInsideTheCircle()
    {
        _editor.AddPicture(CutOut());

        Assert.Equal(128, Box.X + (Box.Width / 2), 3);
        Assert.Equal(128, Box.Y + (Box.Height / 2), 3);
        Assert.Equal(2, Box.Width / Box.Height, 3);
        Assert.True(Math.Sqrt((Box.Width * Box.Width) + (Box.Height * Box.Height)) < 256);
    }

    [Fact]
    public void APhotoFillsTheCircle()
    {
        _editor.AddPicture(Opaque());

        Assert.Equal(256, Box.Height, 3);
        Assert.Equal(512, Box.Width, 3);
    }

    [Fact]
    public void TheNewOneIsOnTopAndSelected()
    {
        _editor.AddPicture(Opaque());
        _editor.AddPicture(CutOut());

        Assert.Equal(2, _editor.State.Layers.Count);
        Assert.Same(_editor.State.Layers[1], Selected);
    }

    [Fact]
    public void DraggingMovesItAndASingleUndoBringsItBack()
    {
        _editor.AddPicture(CutOut());
        var before = Box;

        _editor.BeginGesture();
        _editor.MoveBy(10, 0, snap: false);
        _editor.MoveBy(30, 20, snap: false);
        _editor.EndGesture();

        Assert.Equal(before.X + 30, Box.X, 3);
        Assert.Equal(before.Y + 20, Box.Y, 3);
        _editor.Undo();
        Assert.Equal(before.X, Box.X, 3);
        _editor.Redo();
        Assert.Equal(before.X + 30, Box.X, 3);
    }

    [Fact]
    public void AClickWithoutMovingIsNotSomethingToUndo()
    {
        _editor.AddPicture(CutOut());
        _editor.Undo();
        Assert.False(_editor.CanUndo);
        _editor.Redo();
        _editor.BeginGesture();
        _editor.EndGesture();
        _editor.Undo();
        Assert.Empty(_editor.State.Layers);
    }

    /// <summary>Another window comes up in the middle of a drag: the release never arrives.</summary>
    [Fact]
    public void ADragThatIsCutShortIsStillUndoneByItself()
    {
        _editor.AddPicture(CutOut());
        var start = Box;
        _editor.BeginGesture();
        _editor.MoveBy(30, 0, snap: false);

        _editor.BeginGesture();
        _editor.MoveBy(0, 20, snap: false);
        _editor.EndGesture();

        _editor.Undo();
        Assert.Equal((start.X + 30, start.Y), (Box.X, Box.Y));
        _editor.Undo();
        Assert.Equal((start.X, start.Y), (Box.X, Box.Y));

        _editor.BeginGesture();
        _editor.MoveBy(30, 0, snap: false);
        _editor.Undo();
        Assert.Equal((start.X, start.Y), (Box.X, Box.Y));
        Assert.Single(_editor.State.Layers);
    }

    [Fact]
    public void ACornerKeepsTheShapeAndASideStretchesIt()
    {
        _editor.AddPicture(CutOut());
        var start = Box;

        _editor.BeginGesture();
        _editor.Resize(CanvasHandle.BottomRight, start.X + (start.Width / 2), start.Y + (start.Height / 2), snap: false);
        _editor.EndGesture();
        Assert.Equal(start.Width / 2, Box.Width, 3);
        Assert.Equal(2, Box.Width / Box.Height, 3);
        Assert.Equal(start.X, Box.X, 3);

        var half = Box;
        _editor.BeginGesture();
        _editor.Resize(CanvasHandle.Right, half.Right + 20, 0, snap: false);
        _editor.EndGesture();
        Assert.Equal(half.Width + 20, Box.Width, 3);
        Assert.Equal(half.Height, Box.Height, 3);
        Assert.Equal(half.X, Box.X, 3);
    }

    [Fact]
    public void ItCanNeitherDisappearNorBeTakenOutOfReach()
    {
        _editor.AddPicture(CutOut());
        _editor.BeginGesture();
        _editor.Resize(CanvasHandle.TopLeft, 5000, 5000, snap: false);
        _editor.EndGesture();
        Assert.True(Box.Width >= 8 && Box.Height >= 4);
        _editor.BeginGesture();
        _editor.MoveBy(-9000, 9000, snap: false);
        _editor.EndGesture();
        Assert.True(Box.Right > 0 && Box.Y < 256);
    }

    [Fact]
    public void WithASmallerLightTheHandlesFollowWhatIsSeen()
    {
        _editor.AddPicture(CutOut());
        var before = Box;

        _editor.SetLook(l => l with { Size = 50 });

        Assert.Equal(before.Width / 2, Box.Width, 3);
        Assert.Equal(128, Box.X + (Box.Width / 2), 3);
        _editor.BeginGesture();
        _editor.MoveBy(10, 0, snap: false);
        _editor.EndGesture();
        Assert.Equal(138, Box.X + (Box.Width / 2), 3); // where the pointer is, not double
    }

    [Fact]
    public void ClickingPicksTheOneOnTopThatIsVisible()
    {
        _editor.AddPicture(Opaque());
        _editor.AddPicture(CutOut());
        var (photo, logo) = (_editor.State.Layers[0].Id, _editor.State.Layers[1].Id);

        Assert.True(_editor.SelectAt(128, 128));
        Assert.Equal(logo, Selected.Id);
        _editor.ToggleVisible(logo);
        Assert.True(_editor.SelectAt(128, 128));
        Assert.Equal(photo, Selected.Id);
        _editor.ToggleVisible(photo);
        Assert.False(_editor.SelectAt(128, 128));
        Assert.Null(_editor.Selected);
    }

    [Fact]
    public void TheOrderChangesAndStopsAtTheEnds()
    {
        _editor.AddPicture(Opaque());
        _editor.AddPicture(CutOut());
        var top = _editor.State.Layers[1].Id;

        _editor.MoveLayer(top, up: true);
        Assert.Equal(top, _editor.State.Layers[1].Id);
        _editor.MoveLayer(top, up: false);
        Assert.Equal(top, _editor.State.Layers[0].Id);
    }

    [Fact]
    public void TurningKeepsTheMiddleAndSwapsTheSides()
    {
        _editor.AddPicture(CutOut());
        var before = Box;

        _editor.Edit(e => e.RotatedRight());

        Assert.Equal(before.Width, Box.Height, 3);
        Assert.Equal(before.Height, Box.Width, 3);
        Assert.Equal((20, 40), (Selected.Picture.Width, Selected.Picture.Height));
        Assert.Equal(128, Box.X + (Box.Width / 2), 3);
    }

    [Fact]
    public void ASliderIsOneThingToUndoHoweverManyStepsItGives()
    {
        _editor.AddPicture(CutOut());
        foreach (var v in Enumerable.Range(1, 20))
        {
            _editor.SetLook(l => l with { Softness = v }, "softness");
        }

        foreach (var v in Enumerable.Range(1, 20))
        {
            _editor.Edit(e => e with { Contrast = v }, "contrast");
        }

        _editor.Undo();
        Assert.Equal((0, 20), (Selected.Design.Edits.Contrast, _editor.State.Look.Softness));
        _editor.Undo();
        Assert.Equal(30, _editor.State.Look.Softness);
    }

    [Fact]
    public void CuttingLeavesOnlyWhatIsInsideAndWhereItWas()
    {
        var picture = RgbaImage.Solid(40, 40, 0, 0, 255);
        for (var y = 0; y < 40; y++)
        {
            for (var x = 20; x < 40; x++)
            {
                picture.Set(x, y, 255, 0, 0, 255);
            }
        }

        _editor.AddPicture(picture);
        _editor.Edit(e => e.Mirrored()); // red is on the left now
        var before = Box;
        _editor.IsCutting = true;
        _editor.BeginGesture();
        _editor.Resize(CanvasHandle.Right, before.X + (before.Width / 2), 0, snap: false);
        Assert.Equal(40, Selected.Picture.Width); // nothing is cut until the button is let go
        _editor.EndGesture();

        Assert.Equal((20, 40), (Selected.Picture.Width, Selected.Picture.Height));
        Assert.Equal((255, 0, 0, 255), Selected.Picture.Get(10, 20));
        Assert.Equal(before.X, Box.X, 3);
        Assert.Equal(before.Width / 2, Box.Width, 3);
        _editor.Undo();
        Assert.Equal(40, Selected.Picture.Width);
    }

    [Fact]
    public void CuttingNeverGoesOutsideThePicture()
    {
        _editor.AddPicture(CutOut());
        var before = Box;
        _editor.IsCutting = true;
        _editor.BeginGesture();
        _editor.Resize(CanvasHandle.TopLeft, -500, -500, snap: false);
        _editor.EndGesture();
        Assert.Equal(before, Box);
        Assert.Equal(40, Selected.Picture.Width);
    }

    [Fact]
    public void AnotherTextKeepsItsHeightAndItsPlace()
    {
        _editor.AddStamp(new DesignLayer { Text = "A" }, CutOut(20, 20));
        var before = Box;

        _editor.ChangeStamp(new DesignLayer { Text = "AAA", Color = 0xFF0000 }, CutOut(60, 20));

        Assert.Equal(before.Height, Box.Height, 3);
        Assert.Equal(before.Height * 3, Box.Width, 3);
        Assert.Equal(before.X + (before.Width / 2), Box.X + (Box.Width / 2), 3);
        Assert.Equal(("AAA", 0xFF0000), (Selected.Design.Text, Selected.Design.Color));
    }

    [Fact]
    public void AnotherPictureInItsPlaceIsAnotherFile()
    {
        _editor.AddPicture(CutOut());
        var (file, box) = (Selected.Design.File, Box);

        _editor.ReplaceSource(Selected.Id, CutOut());

        Assert.NotEqual(file, Selected.Design.File); // the old one can still be needed to undo
        Assert.Equal(box, Box);
    }

    [Fact]
    public void ItKnowsIfThereIsSomethingToSave()
    {
        Assert.False(_editor.IsDirty);
        _editor.AddPicture(CutOut());
        Assert.True(_editor.IsDirty);
        _editor.MarkSaved();
        Assert.False(_editor.IsDirty);
        _editor.Select(null);
        Assert.False(_editor.IsDirty); // choosing changes nothing
        _editor.SetLook(l => l with { Size = 70 });
        Assert.True(_editor.IsDirty);
        _editor.Undo();
        Assert.False(_editor.IsDirty);
    }

    [Fact]
    public void WhatIsPaintedIsWhatIsVisible()
    {
        _editor.SetLook(l => l with { Light = LightKind.None, Softness = 0 });
        _editor.AddPicture(Opaque(20, 20));
        Assert.Equal(200, _editor.Paint(64, 1).Image.Get(32, 32).R);

        _editor.ToggleVisible(Selected.Id);

        Assert.Equal(0, _editor.Paint(64, 1).Image.Get(32, 32).R);
    }

    [Theory]
    [InlineData(LightShape.Heart)]
    [InlineData(LightShape.Star)]
    [InlineData(LightShape.Bolt)]
    [InlineData(LightShape.Moon)]
    public void AShapeIsAFilledDrawingOfItsColourOnNothing(LightShape shape)
    {
        var image = LightShapes.Draw(shape, 0xFF4D6D, 128);

        Assert.Equal(0, image.Get(0, 0).A);
        var inside = Enumerable.Range(0, 128 * 128).Count(i => image.Pixels[(i * 4) + 3] == 255);
        Assert.InRange(inside, 128 * 128 / 6, 128 * 128 * 2 / 3);
        var bounds = ImageOps.VisibleBounds(image)!.Value;
        Assert.True(Math.Max(bounds.Width, bounds.Height) > 110, $"{bounds}");
        var i = Enumerable.Range(0, 128 * 128).First(n => image.Pixels[(n * 4) + 3] == 255) * 4;
        Assert.Equal((0xFF, 0x4D, 0x6D), (image.Pixels[i], image.Pixels[i + 1], image.Pixels[i + 2]));
    }

    [Fact]
    public void OnTheWallOnlyWhatItLightsIsSeen()
    {
        var wall = FlashlightPainter.OnWall(FlashlightPainter.Paint(new FlashlightLook { Softness = 0, LightLevel = 100 }, null, [], 64, 1).Image, 120, 150);

        Assert.Equal((120, 150), (wall.Width, wall.Height));
        int Sum(int x0, int y0) => Enumerable.Range(0, 400).Sum(i => (int)wall.Get(x0 + (i % 20), y0 + (i / 20)).G);
        Assert.True(Sum(50, 65) > Sum(0, 0) * 4);
    }
}
