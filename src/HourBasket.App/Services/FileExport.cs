using System.Text;
using Microsoft.UI.Xaml.Controls;
using WinRT.Interop;
using Windows.Storage.Pickers;

namespace HourBasket.App.Services;

public static class FileExport
{
    /// <summary>Asks where to save, then writes a CSV file.</summary>
    /// <returns>The path of the file, or null if it was not saved.</returns>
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
        try
        {
            await using var writer = new StreamWriter(file.Path, append: false, new UTF8Encoding(true));
            await write(writer);
            return file.Path;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            await new ContentDialog
            {
                XamlRoot = App.Current.Window.Content.XamlRoot,
                Title = "The file could not be saved",
                Content = "It may be open in another app, such as Excel. Close it there and try again.",
                CloseButtonText = "OK",
            }.ShowAsync();
            return null;
        }
    }
}
