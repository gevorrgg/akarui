using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Linux.Views;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux;

/// <summary>Questions, errors and short messages shown over the window.</summary>
public sealed partial class MainWindow
{
    public async Task ShowErrorAsync(string title, Exception error)
    {
        Console.Error.WriteLine(error);
        await ChooseAsync(title, error.Message, [("ok", "OK")], "ok");
    }

    public async Task<bool> ConfirmAsync(string heading, string body, string confirmLabel, bool isDestructive)
    {
        var dialog = Adw.AlertDialog.New(heading, body);
        dialog.AddResponse("cancel", "Cancel");
        dialog.AddResponse("confirm", confirmLabel);
        var appearance = isDestructive ? Adw.ResponseAppearance.Destructive : Adw.ResponseAppearance.Suggested;
        dialog.SetResponseAppearance("confirm", appearance);
        dialog.SetDefaultResponse("cancel");
        dialog.SetCloseResponse("cancel");

        var response = await PresentAsync(dialog);

        return response == "confirm";
    }

    /// <summary>Asks a question with the given answers and returns the id of the one chosen.</summary>
    private async Task<string> ChooseAsync(string heading, string body, IEnumerable<(string Id, string Label)> responses, string defaultResponse)
    {
        var dialog = Adw.AlertDialog.New(heading, body);

        foreach (var (id, label) in responses)
        {
            dialog.AddResponse(id, label);
        }

        dialog.SetDefaultResponse(defaultResponse);
        dialog.SetCloseResponse(defaultResponse);

        return await PresentAsync(dialog);
    }

    /// <summary>Shows a dialog and waits for its answer.</summary>
    private Task<string> PresentAsync(Adw.AlertDialog dialog)
    {
        var answer = new TaskCompletionSource<string>();
        dialog.OnResponse += (_, args) => answer.TrySetResult(args.Response);
        dialog.Present(window);

        return answer.Task;
    }

    /// <summary>A short message at the bottom of the window that goes away by itself.</summary>
    public void ShowToast(string text)
    {
        toasts.AddToast(Adw.Toast.New(text));
    }
}
