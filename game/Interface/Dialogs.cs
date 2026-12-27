using Godot;
using static Nolan.Game.Interface.Ui;

namespace Nolan.Game.Interface;

internal sealed record Reply(string Name, string Title, string Hint, Action Choose, Tone Tone = Tone.Plain);

/// <summary>覆盖整个视口的模态层。遮挡鼠标并移走下层的键盘焦点。</summary>
internal sealed class Dialogs(Control root, Control desk, Ui ui)
{
    private Control? _layer;
    private Action? _cancel;
    private Label? _error;
    public bool Open => _layer != null;

    public void Show(string category, string title, string message, IReadOnlyList<Reply> replies,
        Action? cancel = null, bool urgent = false)
    {
        Close();
        desk.FocusBehaviorRecursive = Control.FocusBehaviorRecursiveEnum.Disabled;
        root.GetViewport().GuiReleaseFocus();
        _cancel = cancel;
        _layer = root.Put(new ColorRect
        {
            Name = "Modal", Color = new Color(Ink, .8f), MouseFilter = Control.MouseFilterEnum.Stop
        }).Fill();
        const int width = 592, height = 365, margin = 36;
        var edge = urgent ? new Color("b56758") : Brass;
        var sheet = Panel(_layer, Navy, edge, 5).At(-width / 2, -height / 2, width, height, .5f, .5f);
        Panel(sheet, urgent ? new Color("793c39") : Brass).At(1, 1, width - 2, 5);
        ui.Text(sheet, category, 17, urgent ? Red : Gold).At(margin, 24, width - 2 * margin, 30);
        ui.Text(sheet, title, 30, Paper, ui.Serif).At(margin, 61, width - 2 * margin, 46);
        Panel(sheet, Rule).At(margin, 119, width - 2 * margin, 1);
        var label = ui.Text(sheet, message, 18, Paper).At(margin, 130, width - 2 * margin, 109);
        label.AddThemeConstantOverride("line_spacing", 6);
        _error = ui.Text(sheet, "", 15, Red).At(margin, 243, width - 2 * margin, 28);
        var w = (width - margin * 2 - 16 * (replies.Count - 1)) / replies.Count;
        for (int i = 0; i < replies.Count; i++)
        {
            var reply = replies[i];
            ui.Button(sheet, reply.Name, reply.Title, reply.Hint, reply.Choose, reply.Tone, 18)
                .At(margin + i * (w + 16), 277, w, 52);
        }
    }

    public void Reject(string text)
    {
        if (_error != null)
            _error.Text = text;
    }

    public void Cancel() => _cancel?.Invoke();

    public void Close()
    {
        _layer?.Hide();
        _layer?.QueueFree();
        _layer = null;
        _cancel = null;
        _error = null;
        desk.FocusBehaviorRecursive = Control.FocusBehaviorRecursiveEnum.Inherited;
    }
}
