using System.Text.Json;
using System.Text.Json.Serialization;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Backgrounds;

/// <summary>A background in the editor: the file, its adjustments and, for a video, the chosen part.</summary>
/// <param name="Name">Of one made with layers; its file is the finished picture.</param>
public sealed record SavedBackground(string SourcePath, BackgroundEdits Edits, double? TrimStart = null, double? TrimEnd = null, string? Name = null);

/// <summary>The editor as the player left it: up to five backgrounds, the video quality level and the loop fade.</summary>
public sealed record SavedBackgroundEditor
{
    public VideoQuality Quality { get; init; } = VideoQuality.Balanced;
    public bool Crossfade { get; init; } = true;

    /// <summary>One entry per slot (null = empty).</summary>
    public List<SavedBackground?> Slots { get; init; } = [];
}

/// <summary>Keeps the editor's backgrounds in the data folder, so they can be retouched later.</summary>
public sealed class BackgroundEditorStore(AppDataPaths paths, IOperationLog log)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    private string FilePath => Path.Combine(paths.Config, "menu-background-editor.json");

    public SavedBackgroundEditor Load()
    {
        if (!File.Exists(FilePath))
        {
            return new SavedBackgroundEditor();
        }

        try
        {
            var text = File.ReadAllText(FilePath);
            // The first editor (one background) saved a plain list of slots.
            if (text.TrimStart().StartsWith('['))
            {
                return new SavedBackgroundEditor { Slots = JsonSerializer.Deserialize<List<SavedBackground?>>(text, Json) ?? [] };
            }

            return JsonSerializer.Deserialize<SavedBackgroundEditor>(text, Json) ?? new SavedBackgroundEditor();
        }
        catch (JsonException ex)
        {
            AtomicFile.KeepDamagedCopy(FilePath);
            log.Warn("menu-background", $"Los ajustes guardados del editor de fondos están dañados; se empieza sin ellos. {ex.Message}");
            return new SavedBackgroundEditor();
        }
    }

    public void Save(SavedBackgroundEditor editor) => AtomicFile.WriteAllText(FilePath, JsonSerializer.Serialize(editor, Json));
}
