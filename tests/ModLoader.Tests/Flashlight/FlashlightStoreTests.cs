using ModLoader.Core;
using ModLoader.Services.Editing;
using ModLoader.Services.Flashlight;
using ModLoader.Sprays;
using ModLoader.Tests.Install;

namespace ModLoader.Tests.Flashlight;

/// <summary>«Mis linternas»: what the player made, to change it again another day.</summary>
public sealed class FlashlightStoreTests : IDisposable
{
    private readonly EngineFixture _f = new();
    private readonly FlashlightStore _store;

    public FlashlightStoreTests() => _store = new FlashlightStore(_f.Paths, _f.Trash, _f.Log);

    public void Dispose() => _f.Dispose();

    private static FlashlightDesign Design(string name = "Mi logo", params string[] files) => new()
    {
        Id = FlashlightDesign.NewId(),
        Name = name,
        Look = new FlashlightLook { Ring = RingKind.Rainbow, Size = 64, Softness = 38, Upright = WeaponGroup.Pistols, LightColor = 0xFFCC88 },
        Layers = [.. files.Select(f => new DesignLayer { File = f, X = 0.1, Y = 0.2, Width = 0.5, Height = 0.25, Edits = new ImageEdits { Rotation = 1, Contrast = 20 } }), new DesignLayer { Text = "EITO", Color = 0xFF0000, Visible = false }, new DesignLayer { Shape = LightShape.Heart, Color = 0xFF4D6D }],
    };

    private void Save(FlashlightDesign d, params string[] files) =>
        _store.Save(d, files.ToDictionary(f => f, f => System.Text.Encoding.UTF8.GetBytes(f)), [1, 2, 3], [4]);

    [Fact]
    public void ItComesBackAsItWas()
    {
        var made = Design("Mi logo", "a.png");
        Save(made, "a.png");

        var back = Assert.Single(_store.List());

        Assert.Equal(made.Name, back.Name);
        Assert.Equal(made.Look, back.Look);
        Assert.Equal(made.Layers, back.Layers);
        Assert.Equal("a.png"u8.ToArray(), _store.Read(back, "a.png"));
        Assert.Equal([1, 2, 3], _store.Texture(back));
        Assert.Equal([4], _store.Thumbnail(back));
    }

    [Fact]
    public void WhatTheGameHasOfItIsWrittenDown()
    {
        var made = Design();
        Save(made);

        _store.MarkUsed(made, 77);

        var back = Assert.Single(_store.List());
        Assert.Equal(77u, back.InGame);
        Assert.Equal(made.Layers, back.Layers);
    }

    [Fact]
    public async Task TheListCanBeReadWhileOneIsWritten()
    {
        var made = Design("x", "a.png");
        Save(made, "a.png");
        using var stop = new CancellationTokenSource();
        var reading = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                Assert.Equal("a.png"u8.ToArray(), _store.Read(Assert.Single(_store.List()), "a.png"));
            }
        });

        for (var i = 0u; i < 150; i++)
        {
            _store.MarkUsed(made, i);
        }

        await stop.CancelAsync();
        await reading;
        Assert.Equal(149u, Assert.Single(_store.List()).InGame);
    }

    [Fact]
    public void PicturesThatAreNoLongerUsedGoAway()
    {
        var made = Design("x", "a.png");
        Save(made, "a.png");

        Save(made with { Layers = [new DesignLayer { File = "b.png" }] }, "b.png");

        var back = Assert.Single(_store.List());
        Assert.Null(_store.Read(back, "a.png"));
        Assert.NotNull(_store.Read(back, "b.png"));
    }

    [Fact]
    public void DeletingItSendsItToTheTrash()
    {
        var made = Design();
        Save(made);

        _store.Delete(made);

        Assert.Empty(_store.List());
        _f.Trash.RestoreItem(Assert.Single(_f.Trash.List()));
        Assert.Single(_store.List());
    }

    [Fact]
    public void ADamagedOneIsLeftOutAndNotDeleted()
    {
        Save(Design("buena"));
        var bad = Path.Combine(_f.Paths.Storage, "linternas", "rota");
        Directory.CreateDirectory(bad);
        File.WriteAllText(Path.Combine(bad, "linterna.json"), "{ nada");

        Assert.Equal("buena", Assert.Single(_store.List()).Name);
        Assert.True(File.Exists(Path.Combine(bad, "linterna.json")));
    }

    [Fact]
    public void TheLastOneChangedIsFirst()
    {
        var (a, b) = (Design("a"), Design("b"));
        Save(a with { UpdatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero) });
        Save(b with { UpdatedAt = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero) });

        Assert.Equal(["b", "a"], _store.List().Select(d => d.Name));
    }

    [Fact]
    public void AFreeNameIsFound()
    {
        Save(Design("Mi linterna"));
        Assert.Equal("Mi linterna 2", _store.FreeName("Mi linterna"));
        Assert.Equal("Otra", _store.FreeName("Otra"));
    }

    [Fact]
    public void AFileOutsideItsFolderIsNeverRead()
    {
        var made = Design();
        Save(made);
        File.WriteAllText(Path.Combine(_f.Paths.Storage, "secreto.txt"), "x");

        Assert.Null(_store.Read(made, "..\\..\\secreto.txt"));
    }
}
