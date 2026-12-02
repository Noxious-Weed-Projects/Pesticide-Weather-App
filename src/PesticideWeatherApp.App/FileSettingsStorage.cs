using PesticideWeatherApp.Application;

namespace PesticideWeatherApp.App;

/// <summary>
/// Keeps one piece of saved text in a file in the app's data folder.
/// Used where the text can grow past the size the installed app allows for a single preference value.
/// </summary>
public sealed class FileSettingsStorage(string fileName) : ISettingsStorage
{
    private readonly string path = Path.Combine(FileSystem.AppDataDirectory, fileName);

    public string? Read() => File.Exists(path) ? File.ReadAllText(path) : null;

    public void Write(string value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Write beside the file and swap it in, so a failed write never leaves a half-written list.
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, value);
        File.Move(temporary, path, overwrite: true);
    }
}
