using ModLoader.Core;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Core;

public class DataFolderMigrationTests
{
    private static string? NoEnv(string _) => null;

    [Fact]
    public void FreshInstallUsesTheEitoxFolder()
    {
        using var dir = new TempDir();
        var r = DataFolderMigration.Resolve(dir.Path, NoEnv);
        Assert.Equal(DataFolderMigrationOutcome.NotNeeded, r.Outcome);
        Assert.Equal(dir.Combine("EITOX"), r.Root);
    }

    [Fact]
    public void WithoutMigrateTheOldFolderIsUsedAsItIsAndNothingMoves()
    {
        // E-9: the CLI (detect, diagnose…) reads the data but only the app renames the folder.
        using var dir = new TempDir();
        dir.WriteFile(@"ModLoader\config\settings.json", "{}");
        Directory.CreateDirectory(dir.Combine("EITOX")); // empty: the app would remove it before the move

        var r = DataFolderMigration.Resolve(dir.Path, NoEnv, migrate: false);

        Assert.Equal(DataFolderMigrationOutcome.UsingLegacy, r.Outcome);
        Assert.Equal(dir.Combine("ModLoader"), r.Root);
        Assert.True(File.Exists(dir.Combine(@"ModLoader\config\settings.json")));
        Assert.True(Directory.Exists(dir.Combine("EITOX")));
        Assert.False(File.Exists(dir.Combine(@"ModLoader\config\" + DataFolderMigration.RecordFileName)));
    }

    [Fact]
    public void ModLoaderDataIsMovedWholeAndRecorded()
    {
        using var dir = new TempDir();
        dir.WriteFile(@"ModLoader\config\settings.json", "{\"CustomGamePath\":\"D:\\\\Juegos\\\\L4D2\"}");
        dir.WriteFile(@"ModLoader\backups\20261101-0001\manifest.json", "{}");
        dir.WriteFile(@"ModLoader\profiles\Mi paquete.json", "{}");

        var r = DataFolderMigration.Resolve(dir.Path, NoEnv);

        Assert.Equal(DataFolderMigrationOutcome.Migrated, r.Outcome);
        Assert.False(Directory.Exists(dir.Combine("ModLoader")));
        Assert.Equal("{\"CustomGamePath\":\"D:\\\\Juegos\\\\L4D2\"}", File.ReadAllText(dir.Combine(@"EITOX\config\settings.json")));
        Assert.True(File.Exists(dir.Combine(@"EITOX\backups\20261101-0001\manifest.json")));
        Assert.True(File.Exists(dir.Combine(@"EITOX\profiles\Mi paquete.json")));
        Assert.True(File.Exists(dir.Combine(@"EITOX\config", DataFolderMigration.RecordFileName)));

        // Second start: nothing left to do.
        Assert.Equal(DataFolderMigrationOutcome.NotNeeded, DataFolderMigration.Resolve(dir.Path, NoEnv).Outcome);
    }

    [Fact]
    public void ExistingEitoxDataIsNeverOverwritten()
    {
        using var dir = new TempDir();
        dir.WriteFile(@"EITOX\config\settings.json", "nuevo");
        dir.WriteFile(@"ModLoader\config\settings.json", "antiguo");

        var r = DataFolderMigration.Resolve(dir.Path, NoEnv);

        Assert.Equal(DataFolderMigrationOutcome.BothExist, r.Outcome);
        Assert.Equal(dir.Combine("EITOX"), r.Root);
        Assert.Equal("nuevo", File.ReadAllText(dir.Combine(@"EITOX\config\settings.json")));
        Assert.Equal("antiguo", File.ReadAllText(dir.Combine(@"ModLoader\config\settings.json")));
    }

    [Fact]
    public void AnEmptyEitoxFolderDoesNotBlockTheMove()
    {
        using var dir = new TempDir();
        Directory.CreateDirectory(dir.Combine("EITOX"));
        dir.WriteFile(@"ModLoader\config\settings.json", "antiguo");
        Assert.Equal(DataFolderMigrationOutcome.Migrated, DataFolderMigration.Resolve(dir.Path, NoEnv).Outcome);
        Assert.Equal("antiguo", File.ReadAllText(dir.Combine(@"EITOX\config\settings.json")));
    }

    [Fact]
    public void AFolderInUseIsUsedAsItIsAndRetriedLater()
    {
        using var dir = new TempDir();
        var file = dir.WriteFile(@"ModLoader\logs\hoy.jsonl", "x");
        DataFolderMigrationResult r;
        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            r = DataFolderMigration.Resolve(dir.Path, NoEnv);
        }

        Assert.Equal(DataFolderMigrationOutcome.UsingLegacy, r.Outcome);
        Assert.Equal(dir.Combine("ModLoader"), r.Root);
        Assert.Equal(DataFolderMigrationOutcome.Migrated, DataFolderMigration.Resolve(dir.Path, NoEnv).Outcome);
    }

    [Theory]
    [InlineData("EITOX_DATA")]
    [InlineData("MODLOADER_DATA")]
    public void CustomFolderSkipsTheMigration(string variable)
    {
        using var dir = new TempDir();
        dir.WriteFile(@"ModLoader\config\settings.json", "antiguo");
        var r = DataFolderMigration.Resolve(dir.Path, name => name == variable ? dir.Combine("pruebas") : null);
        Assert.Equal(DataFolderMigrationOutcome.NotNeeded, r.Outcome);
        Assert.Equal(dir.Combine("pruebas"), r.Root);
        Assert.True(Directory.Exists(dir.Combine("ModLoader")));
    }
}
