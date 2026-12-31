using System.Text.Json;
using ModLoader.Services;

namespace ModLoader.Tests.Services;

public sealed class LanguageChoiceTests : IDisposable
{
    private readonly string _app = Directory.CreateTempSubdirectory("eitox-idioma-").FullName;

    public void Dispose() => Directory.Delete(_app, recursive: true);

    private void Setup(string note) => File.WriteAllText(Path.Combine(_app, LanguageChoice.SetupNote), note);

    [Fact]
    public void Without_a_note_the_player_keeps_theirs()
    {
        var settings = new AppSettings { Language = "en" };
        Assert.False(LanguageChoice.TakeFromSetup(settings, _app));
        Assert.Equal("en", settings.Language);
        Assert.Equal("es", LanguageChoice.FromSetup(_app));
    }

    [Fact]
    public void The_choice_of_the_installer_is_followed_once()
    {
        var settings = new AppSettings();
        Setup("en 20261231120000");
        Assert.Equal("en", LanguageChoice.FromSetup(_app));
        Assert.True(LanguageChoice.TakeFromSetup(settings, _app));
        Assert.Equal("en", settings.Language);

        settings.Language = "es"; // changed later in Ajustes
        Assert.False(LanguageChoice.TakeFromSetup(settings, _app));
        Assert.Equal("es", settings.Language);

        Setup("en 20270101120000"); // chosen again in another installation
        Assert.True(LanguageChoice.TakeFromSetup(settings, _app));
        Assert.Equal("en", settings.Language);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_note_says_nothing(string note)
    {
        Setup(note);
        Assert.False(LanguageChoice.TakeFromSetup(new AppSettings(), _app));
    }

    [Fact]
    public void The_settings_of_before_open_in_spanish()
    {
        var before = JsonSerializer.Deserialize<AppSettings>("""{ "CustomGamePath": null, "Sounds": false }""")!;
        Assert.Equal("es", before.Language);
        Assert.False(before.Sounds);
    }
}
