using ModLoader.Services.Editing;
using ModLoader.Services.SteamLook;
using ModLoader.Sprays;
using ModLoader.Steam;

namespace ModLoader.Tests.SteamLook;

/// <summary>What is made in the editor, with the measures of Steam.</summary>
public sealed class SteamArtPainterTests
{
    private static readonly RgbaImage Red = RgbaImage.Solid(40, 40, 255, 0, 0);

    private static SteamArtEditor With(SteamArtKind kind, RgbaImage picture)
    {
        var editor = new SteamArtEditor(kind);
        editor.AddPicture(picture);
        return editor;
    }

    [Theory]
    [InlineData(SteamArtKind.Cover, 600, 900)]
    [InlineData(SteamArtKind.Hero, 3840, 1240)]
    [InlineData(SteamArtKind.Wide, 920, 430)]
    public void APhotoFillsItAtTheSizeSteamAsksFor(SteamArtKind kind, int width, int height)
    {
        var image = SteamArtPainter.Finish(With(kind, Red).State, kind);

        Assert.Equal((width, height), (image.Width, image.Height));
        Assert.Equal((255, 0, 0, 255), image.Get(1, 1));
        Assert.Equal((255, 0, 0, 255), image.Get(width - 2, height - 2));
    }

    [Fact]
    public void WhatIsNotCoveredHasTheColourOfTheBackground()
    {
        var editor = With(SteamArtKind.Wide, Red);
        editor.SetColor(0x102030);
        editor.Fit(FitMode.Contain);

        var image = SteamArtPainter.Finish(editor.State, SteamArtKind.Wide);

        Assert.Equal((0x10, 0x20, 0x30, 255), image.Get(5, 200));
        Assert.Equal((255, 0, 0, 255), image.Get(460, 5));
    }

    [Fact]
    public void ALogoHasNoBackgroundNorEmptyEdges()
    {
        var editor = With(SteamArtKind.Logo, RgbaImage.Solid(200, 50, 0, 255, 0));
        editor.Fit(FitMode.Contain);

        var image = SteamArtPainter.Finish(editor.State, SteamArtKind.Logo);

        Assert.Equal((1280, 320), (image.Width, image.Height));
        Assert.Equal((0, 255, 0, 255), image.Get(640, 160));
    }

    [Fact]
    public void APhotoAsALogoGoesWholeAndItIsSaid()
    {
        var editor = With(SteamArtKind.Logo, RgbaImage.Solid(100, 100, 5, 5, 5));

        var box = editor.SelectedBox!.Value;
        Assert.True(box.Y > 0 && box.Bottom < LayerEditor.CanvasSize);
        Assert.True(SteamArtPainter.IsSolid(editor.State));
        Assert.False(SteamArtPainter.IsSolid(With(SteamArtKind.Logo, new RgbaImage(100, 100)).State));
    }

    [Fact]
    public void WithNothingToSeeItIsEmpty()
    {
        Assert.True(SteamArtPainter.IsEmpty(new SteamArtEditor(SteamArtKind.Cover).State));
        var editor = With(SteamArtKind.Cover, Red);
        Assert.False(SteamArtPainter.IsEmpty(editor.State));
        editor.ToggleVisible(editor.State.SelectedId!);
        Assert.True(SteamArtPainter.IsEmpty(editor.State));
    }

    [Fact]
    public void ItIsMovedAndTurnedAlsoOnACanvasThatIsNotSquare()
    {
        var editor = With(SteamArtKind.Cover, RgbaImage.Solid(100, 50, 9, 9, 9));
        editor.Fit(FitMode.Contain);
        var box = editor.SelectedBox!.Value;
        Assert.Equal((0, editor.CanvasWidth), (Math.Round(box.X, 6), Math.Round(box.Width, 6) is var w && Math.Abs(w - editor.CanvasWidth) < 0.001 ? editor.CanvasWidth : w));

        editor.Edit(e => e.RotatedRight());
        var turned = editor.SelectedBox!.Value;
        Assert.Equal(box.Width, turned.Height, 6);
        Assert.Equal(box.X + (box.Width / 2), turned.X + (turned.Width / 2), 6);

        editor.BeginGesture();
        editor.MoveBy(editor.CanvasWidth - turned.Right + 3, 0); // the magnet takes it to the edge
        editor.EndGesture();
        Assert.Equal(editor.CanvasWidth, editor.SelectedBox!.Value.Right, 6);
    }

    [Fact]
    public void TheColourIsUndoneToo()
    {
        var editor = new SteamArtEditor(SteamArtKind.Cover);
        editor.SetColor(0xFF0000);
        Assert.True(editor.IsDirty);
        editor.Undo();
        Assert.False(editor.IsDirty);
        Assert.Equal(SteamArtState.Empty.Color, editor.State.Color);
    }

    [Theory]
    [InlineData(300, 450, true)]
    [InlineData(600, 900, false)]
    public void ItSaysWhenAPictureIsTooSmall(int width, int height, bool blurry) =>
        Assert.Equal(blurry, SteamArtPainter.IsBlurry(With(SteamArtKind.Cover, RgbaImage.Solid(width, height, 1, 1, 1)).State, SteamArtKind.Cover));
}
