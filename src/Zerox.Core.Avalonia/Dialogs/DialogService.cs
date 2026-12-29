using Avalonia.Controls;
using Avalonia.Threading;

namespace Zerox.Core.Avalonia.Dialogs;

/// <summary>Message windows on the UI thread: modal on the owner when there is one, plain otherwise. An application with
/// words or a look of its own derives it and overrides the window or the titles; the owner, the modality and the thread
/// stay as they are.</summary>
public class DialogService(Func<Window?>? owner = null) : IDialogService
{
    // Raised on the UI thread once the window is shown.
    internal event Action<MessageWindow>? Opened;

    public Task<bool> ShowAsync(MessageKind kind, string message, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        return Dispatcher.UIThread.InvokeAsync(() => ShowOnUiAsync(kind, message, title ?? DefaultTitle(kind)));
    }

    private async Task<bool> ShowOnUiAsync(MessageKind kind, string message, string title)
    {
        var window = CreateWindow(kind, title, message);
        var parent = owner?.Invoke();
        Task shown;
        if (parent is not null)
        {
            shown = window.ShowDialog(parent);
        }
        else
        {
            window.Show();
            shown = Task.CompletedTask;
        }
        Opened?.Invoke(window);
        await shown.ConfigureAwait(true);
        return await window.Result.ConfigureAwait(true);
    }

    /// <summary>The window of a message, called on the UI thread and shown by the service: a derived service changes the
    /// one of the base (its buttons are <see cref="MessageWindow.OkButton"/> and <see cref="MessageWindow.CancelButton"/>)
    /// or gives a class of its own.</summary>
    protected virtual MessageWindow CreateWindow(MessageKind kind, string title, string message) => new(kind, title, message);

    /// <summary>The title of a message whose caller gives none.</summary>
    protected virtual string DefaultTitle(MessageKind kind) => kind switch
    {
        MessageKind.Notice => "Notice",
        MessageKind.Warning => "Warning",
        MessageKind.Error => "Error",
        MessageKind.Question => "Confirm",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown message kind"),
    };
}
