using System.Text.Json;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Backgrounds;

/// <summary>The file and adjustments of a background in the editor, so it can be retouched later.</summary>
public sealed record SavedBackground(string SourcePath, BackgroundEdits Edits);

/// <summary>Keeps the editor's last backgrounds (one per slot) in the data folder.</summary>
public sealed class BackgroundEditorStore(AppDataPaths paths, IOperationLog log)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private string FilePath => Path.Combine(paths.Config, "menu-background-editor.json");

    public IReadOnlyList<SavedBackground?> Load()
    {
        if (!File.Exists(FilePath))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<SavedBackground?>>(File.ReadAllText(FilePath), Json) ?? [];
        }
        catch (JsonException ex)
        {
            AtomicFile.KeepDamagedCopy(FilePath);
            log.Warn("menu-background", $"Los ajustes guardados del editor de fondos están dañados; se empieza sin ellos. {ex.Message}");
            return [];
        }
    }

    public void Save(IReadOnlyList<SavedBackground?> slots) => AtomicFile.WriteAllText(FilePath, JsonSerializer.Serialize(slots, Json));
}
