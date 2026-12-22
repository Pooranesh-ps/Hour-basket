using System.Text;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TimeTrace.App.Services;

public static class FileExport
{
    /// <summary>Asks where to save, then writes a CSV file.</summary>
    /// <returns>The path of the file, or null if the user cancelled.</returns>
    public static async Task<string?> SaveCsvAsync(string suggestedName, Func<TextWriter, Task> write)
    {
        var picker = new FileSavePicker { SuggestedFileName = suggestedName };
        picker.FileTypeChoices.Add("CSV file", [".csv"]);
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.Current.Window));
        if (await picker.PickSaveFileAsync() is not { } file)
        {
            return null;
        }

        // Excel only reads UTF-8 correctly when the file starts with a byte order mark.
        await using var writer = new StreamWriter(file.Path, append: false, new UTF8Encoding(true));
        await write(writer);
        return file.Path;
    }
}
