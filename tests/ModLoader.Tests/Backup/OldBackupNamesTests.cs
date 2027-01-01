using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Backup;

/// <summary>The safety copies made up to EITOX 0.6.0 keep their technical names on the player's disk; they are read with today's plain ones.</summary>
public sealed class OldBackupNamesTests : IDisposable
{
    private readonly TempDir _tmp = new();

    public void Dispose() => _tmp.Dispose();

    private string NameOf(string saved)
    {
        var paths = new AppDataPaths(_tmp.Combine("app"));
        var log = new MemoryOperationLog();
        var store = new BackupStore(paths, log, new TrashBin(paths, log));
        var id = store.Snapshot(saved, []).Id;
        return store.Find(id)!.Label;
    }

    [Theory]
    [InlineData("Antes de: Montar ruta de carga", "Antes de: Poner mods en el juego")]
    [InlineData("Antes de: Desmontar ruta de carga", "Antes de: Quitar los mods del juego")]
    [InlineData("Antes de: Configurar spray", "Antes de: Usar un spray")]
    [InlineData("Antes de: Instalar spray bandera", "Antes de: Guardar spray bandera")]
    [InlineData("Antes de: Restaurar originales", "Antes de: Volver al juego original")]
    [InlineData("Antes de: Empezar de cero", "Antes de: Volver al juego original")]
    public void OldNamesAreReadInPlainWords(string saved, string read) => Assert.Equal(read, NameOf(saved));

    [Theory]
    [InlineData("Estado original")]
    [InlineData("Antes de: Poner mods en el juego")]
    [InlineData("Antes de: Guardar spray Montar ruta de carga")]
    public void OtherNamesStayAsTheyAre(string saved) => Assert.Equal(saved, NameOf(saved));
}
