using Godot;
using Nolan.Game.Client;
using Nolan.Game.Interface;
using static Nolan.Game.Granary.GranaryText;
using static Nolan.Game.Interface.Ui;

namespace Nolan.Game.Granary;

internal sealed class TransportPanel
{
    private readonly Label _daily;
    private readonly Label _total;
    private readonly Label _traits;

    public TransportPanel(Control map, Ui ui)
    {
        var p = Panel(map, new Color(Ink, .95f), Brass, 4).At(-367, -99, 734, 78, .5f, 1);
        p.Put(new InkDrawing(Symbols.Wagon)).At(24, 19, 42, 42);
        ui.Text(p, "白榆货运", 19, Paper, ui.Bold).At(80, 21, 99, 36);
        Panel(p, Rule).At(181, 16, 1, 46);
        _daily = Stat(204, "每日货运", "当前生效的每日运量，单位 / 日");
        _total = Stat(329, "累计货运", "本局开始以来已经运送的总量，按日入账");
        Panel(p, Rule).At(455, 16, 1, 46);
        ui.Text(p, "城市特质", 15, Soft).At(482, 10, 188, 23);
        _traits = ui.Text(p, "", 17, Gold).At(482, 35, 246, 31);

        Label Stat(int x, string title, string hint)
        {
            ui.Text(p, title, 15, Soft).At(x, 10, 121, 23).Hint(hint);
            return ui.Text(p, "", 20, Paper, ui.Bold).At(x, 35, 120, 31).Hint(hint);
        }
    }

    public void Update(GranaryView view)
    {
        _daily.Text = Number(view.Transport?.Growth?.Value);
        _total.Text = Number(view.Transport?.Balance);
        var entries = view.Traits.Select(t => $"{Trait(t.StatusId)}  {Effect(t)}").ToArray();
        _traits.Text = entries.Length switch
        {
            0 => "暂无货运修正",
            1 => entries[0],
            _ => $"共 {entries.Length} 项  ·  悬停查看"
        };
        _traits.Hint(entries.Length == 0 ? "白榆当前没有生效的货运特质。" :
            "每日货运修正\n" + string.Join("\n", entries));
    }
}
