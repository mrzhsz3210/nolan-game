using Godot;
using Nolan.Core.Decisions;
using Nolan.Game.Client;
using static Nolan.Content.Examples.GranaryExample;
using static Nolan.Game.Granary.GranaryText;
using static Nolan.Game.Interface.Ui;
using Nolan.Game.Interface;

namespace Nolan.Game.Granary;

/// <summary>白榆详情与地图固定项。只保存玩家的显示选择，所有数字都取自同一次查询。</summary>
internal sealed class TransportPanel
{
    public const int Width = 384;
    private readonly Control _city, _card;
    private readonly Label _status, _detail, _notice;
    private readonly Button _approve, _advance, _inspect;
    private readonly Label[] _values = new Label[3], _tracked = new Label[3];
    private readonly Button[] _pins = new Button[3];
    private readonly bool[] _pinned = new bool[3];
    private readonly string[] _names = ["每日货运", "累计货运", "城市特质"];

    public TransportPanel(Control map, Control city, Ui ui, Action close, Action details,
        Action approve, Action advance, Action inspect)
    {
        _city = city;
        var p = city.Put(new Control()).Fill(22, 0, 22);
        ui.Text(p, "白榆", 29, Paper, ui.Serif).At(0, 12, 78, 43);
        ui.Text(p, "Weißulmen", 19, Gold, ui.Roman).At(76, 19, 145, 31);
        ui.Button(p, "CloseCity", "×", "收起城市详情", close, Tone.Subtle, 24).At(304, 14, 36, 36);
        ui.Text(p, "白榆平原联合区    /    首都近郊", 15, Soft).At(1, 56, 310, 24);
        Panel(p, Rule).At(0, 92, 340, 1);
        ui.Text(p, "白榆货运", 18, Paper, ui.Bold).At(0, 101, 140, 32);
        ui.Text(p, "选择数据固定到地图", 14, Soft, align: HorizontalAlignment.Right).At(157, 101, 182, 32);

        _card = Panel(map, new Color(Ink, .97f), Brass, 4).At(-392, -114, 368, 96, 1, 1);
        _card.Name = "TrackedFreight";
        _card.MouseFilter = Control.MouseFilterEnum.Stop;
        _card.Put(new InkDrawing(Symbols.Wagon)).At(14, 10, 42, 42);
        ui.Text(_card, "白榆", 16, Gold, ui.Bold).At(17, 50, 52, 26);
        ui.Button(_card, "ClearPins", "×", "取消所有固定项", ClearPins, Tone.Subtle, 20).At(329, 7, 31, 31);
        var ids = new[] { "Daily", "Total", "Traits" };
        for (int i = 0; i < _names.Length; ++i)
        {
            int index = i, y = 140 + i * 41;
            ui.Text(p, _names[i], 15, Soft).At(0, y, 72, 35);
            _values[i] = ui.Text(p, "", 16, Gold, ui.Bold, HorizontalAlignment.Right).At(72, y, 195, 35);
            _pins[i] = ui.Button(p, "Pin" + ids[i], "", "", () =>
            {
                _pinned[index] = !_pinned[index];
                ArrangePins();
            }, size: 14).At(279, y, 61, 34);
            _tracked[i] = ui.Text(_card, "", 15, Paper).At(75, 0, 254, 26);
            _tracked[i].Name = "Tracked" + ids[i];
        }
        ArrangePins();

        Panel(p, Rule).At(0, 275, 340, 1);
        ui.Text(p, "扩建白榆粮食仓场", 20, Paper, ui.Bold).At(0, 286, 230, 34);
        _status = ui.Text(p, "", 15, Gold, align: HorizontalAlignment.Right).At(244, 287, 96, 33);
        _detail = ui.Text(p, "", 16, Soft).At(0, 327, 340, 60);
        _notice = ui.Text(p, "", 15, Gold).At(0, 391, 340, 29);
        ui.Button(p, "CityDetails", "工程详情", "在左侧查看拨款与施工进度", details).At(0, 438, 108, 46);
        _approve = ui.Button(p, "CityApprove", "批准扩建", "受理后立即拨款，开工后不可撤销", approve,
            Tone.Primary).At(120, 438, 220, 46);
        // 让后续快进避开批准按钮的中心，避免双击时跳过施工。
        _advance = ui.Button(p, "CityAdvance", "快进", "推进到下一次事件或完工", advance,
            Tone.Primary).At(249, 438, 91, 46);
        _inspect = ui.Button(p, "CityInspect", "办理检查", "检查白榆粮仓", inspect,
            Tone.Primary).At(120, 438, 220, 46);
    }

    public void ClearPins()
    {
        Array.Clear(_pinned);
        ArrangePins();
    }

    private void ArrangePins()
    {
        var rows = _pinned.Count(x => x);
        _card.Visible = rows > 0;
        int y = (96 - 26 * rows) / 2;
        for (int i = 0; i < _pinned.Length; ++i)
        {
            var on = _pinned[i];
            _pins[i].Text = on ? "取消" : "固定";
            _pins[i].TooltipText = on ? $"取消固定{_names[i]}" : $"将{_names[i]}固定到地图";
            Paint(_pins[i], on ? Tone.Selected : Tone.Plain);
            _tracked[i].Visible = on;
            if (!on)
                continue;
            _tracked[i].Position = new Vector2(75, y);
            y += 26;
        }
    }

    public void Layout(bool city)
    {
        _city.Visible = city;
        var margin = 24 + (city ? Width : 0);
        _card.OffsetLeft = -margin - 368;
        _card.OffsetRight = -margin;
    }

    public void Update(GranaryView view)
    {
        void Set(int index, string value)
        {
            _values[index].Text = value;
            _tracked[index].Text = $"{_names[index]}    {value}";
        }
        Set(0, Number(view.Transport?.Growth?.Value));
        Set(1, Number(view.Transport?.Balance));
        var traits = view.Traits.Select(t => $"{Trait(t.StatusId)}  {Effect(t)}").ToArray();
        Set(2, traits.Length switch { 0 => "暂无货运修正", 1 => traits[0], _ => $"共 {traits.Length} 项" });
        var hint = traits.Length > 0 ? string.Join("\n", traits) : "白榆当前没有生效的货运特质。";
        _values[2].Hint(hint);
        _tracked[2].Hint(hint);

        var work = view.Work;
        var active = work?.Active;
        bool inspect = view.Inspection?.Block == DecisionBlock.None;
        _advance.Visible = active != null;
        _inspect.Visible = inspect && active == null;
        _approve.Visible = !(_inspect.Visible || _advance.Visible);
        _approve.Disabled = work?.Block != DecisionBlock.None;
        _approve.Text = _approve.Disabled ? "暂不可扩建" : "批准扩建";
        _approve.MouseDefaultCursorShape = _approve.Disabled ? Control.CursorShape.Arrow : Control.CursorShape.PointingHand;
        _approve.TooltipText = _approve.Disabled ? Block(work) : "受理后立即拨款，开工后不可撤销";
        if (active != null)
        {
            _status.Text = "施工中";
            _detail.Text = $"施工进度    {Duration(active.ElapsedMinutes)}  /  {Duration(work!.DurationMinutes)}\n预计完工    {Date(active.DueAt)}";
            _notice.Text = view.LastAnswer == null ? "拨款已付清" : Receipt(view.LastAnswer);
        }
        else if (view.Has(Expanded) && (inspect || _approve.Disabled))
        {
            _status.Text = "已完工";
            _detail.Text = $"调度记录    {(view.LastAnswer == null ? "无" : Choice(view.LastAnswer))}\n粮仓检查    {(inspect ? "待办理" : "已办结")}";
            _notice.Text = inspect ? "可办理后续检查。" : Block(work);
        }
        else
        {
            _status.Text = _approve.Disabled ? "暂缓" : "待批复";
            _detail.Text = $"中央拨款    {Number(CentralCost)} 洛朗\n白榆配套    {Number(LocalCost)} 洛朗";
            _notice.Text = work == null || _approve.Disabled ? Block(work) :
                $"政治点数  {Number(PoliticalCost)}    ·    工期  {Duration(work.DurationMinutes)}    ·    开工后不可撤销";
        }
    }
}
