using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private NegotiationView? CurrentNegotiation { get; set; }
    private HearingPath? _negOrigin;
    private NegotiationSave? _negMemory;
    private Action<NegotiationSave>? _negWrite;
    private Func<(NegotiationSave? Mark,bool Backup)>? _negRead;
    private Action<NegotiationEnding>? _negPreview;
    private Place _negBack;
    private bool _negChoose;
    private int _negTab, _negPage, _negLog;
    private string _negNotice = "";

    private void StartNegotiation(HearingPath? run = null, Action<NegotiationSave>? save = null,
        Func<(NegotiationSave? Mark,bool Backup)>? load = null, Action<NegotiationEnding>? preview = null)
    {
        _negBack = _screen;
        _negOrigin = run;
        _negWrite = save;
        _negRead = load;
        _negPreview = preview;
        OpenNegotiation(WinterNegotiation.Start(source: run));
    }

    private void OpenNegotiation(NegotiationView view)
    {
        CurrentNegotiation = view;
        _negChoose = false;
        _negTab = view.Ending.Closed || view.Direction != "" ? 4 : view.WithdrawalWork > 0 ||
            view.Save.Scenario is "confirm" or "report" or "direct" or "lost" or "alone" ? 2 :
            view.Save.Scenario is "corrupt" or "missing" or "short" or "empty" ? 1 :
            view.Save.Scenario is "few" or "advantage" ? 3 : 0;
        _negPage = _negLog = 0;
        _negNotice = _reading = "";
        Refresh();
    }

    private void LeaveNegotiation()
    {
        if (_negChoose)
        {
            _negChoose = false;
            Refresh();
            return;
        }
        ShowPage(_negBack);
    }

    private void PickNegotiation(NegotiationView current, string id)
    {
        if (!ReferenceEquals(current, CurrentNegotiation)) return;
        var next = WinterNegotiation.Apply(current.Save, id);
        CurrentNegotiation = next;
        _negLog = _negPage = 0;
        _negNotice = "";
        if (next.Direction != "") _negTab = 4;
        Refresh();
    }

    private void NegotiationFile(bool load)
    {
        try
        {
            if (load)
            {
                var (copy,backup) = _negRead != null ? _negRead() : (_negMemory,false);
                if (copy == null) _negNotice = "本次演练尚未留档。";
                else
                {
                    var view = WinterNegotiation.Restore(copy);
                    OpenNegotiation(view);
                    _negNotice = backup ? "主档不可读，已退回前一份备份。" :
                        view.Locked ? "已返回留档。时间仍停在本人答复之前。" : "已从留档复原。";
                }
            }
            else
            {
                var copy = CurrentNegotiation!.Save;
                _negWrite?.Invoke(copy);
                _negMemory = copy;
                _negNotice = _negWrite == null ? "起案和选择已暂存于本次游戏。" : "本次交涉已留档。原听证卷不变。";
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or
            System.Text.Json.JsonException or ArgumentException or InvalidOperationException)
        {
            _negNotice = (load ? "读档未成，仍留原页。" : "未能留档。") + e.Message;
        }
        Refresh();
    }

    private void Negotiation()
    {
        if (CurrentNegotiation == null) OpenNegotiation(WinterNegotiation.Start());
        var view = CurrentNegotiation!;
        Art(_root, view.Viewer == Role.Ilena ? "Cabinet" : "Court", 0, 0, W, H);
        Shade(_root, 0, 0, W, H, new Color(Dark, .96f), new Color(Dark, .73f));
        float x = 34, w = W - 2 * x;
        Mat(_root, new Color(Dark, .9f)).At(0, 0, W, 76);
        Txt(_root, "两令之后", 32, Paper, x, 8, 158, 56, _ui.Serif);
        Mat(_root, Ochre).At(x + 166, 20, 1, 35);
        string section = _negChoose ? "另取起案" : view.Locked ? "本人必答 · 时钟暂停" : view.Stage;
        Fitted(_root, $"第 {view.Day} 日    /    {section}", 20, Gold, x + 188, 7, w - 740, 31, _ui.Bold);
        string origin = view.Save.Source == null ? "独立试排" : "听证另卷";
        Fitted(_root, $"{view.When:yyyy.MM.dd  HH:mm}     {origin}   ·   以案日起算", 14, Dull, x + 188, 38, w - 740, 27);
        float edge = W - x;
        Btn(_root, "NBack", _negChoose ? "‹  回到案头" : "‹  返回原页", edge - 128, 17, 128, 42, LeaveNegotiation);
        if (!_negChoose)
        {
            Btn(_root, "NSave", "留档", edge - 510, 17, 94, 42, () => NegotiationFile(false),
                Tone.Selected, 16, "记录本卷的起案和选择。必答事件仍停在作答之前。");
            Btn(_root, "NLoad", "返回留档", edge - 407, 17, 122, 42, () => NegotiationFile(true),
                Tone.Plain, 16, "读回最近一次演练留档，替换案头尚未留档的进度。");
            Btn(_root, "NRestart", "另试一局", edge - 276, 17, 139, 42, () =>
            {
                _negChoose = true;
                _negNotice = "";
                Refresh();
            }, Tone.Plain, 16, "查看不同的城市、职权与证据起点。");
        }
        Line(_root, x, 75, w, Ochre);
        if (_negChoose) { NegotiationCases(); return; }
        if (view.Locked) { NegotiationEvent(view); return; }

        float left = Math.Min(w - 474, w * .593f);
        float width = w - left - 17, right = x + left + 17;
        float pitch = (left + 7) / view.Tabs.Length;
        for (int i = 0; i < view.Tabs.Length; i++)
        {
            int picked = i;
            var tab = view.Tabs[i];
            Btn(_root, "NTab" + i, tab.Title, x + i * pitch, 90, pitch - 7, 42, () =>
            {
                _negTab = picked;
                _negPage = 0;
                _negNotice = "";
                Refresh();
            }, _negTab == i ? Tone.Primary : Tone.Plain, 17, tab.Lead);
        }
        bool ilena = view.Viewer == Role.Ilena;
        Fitted(_root, (ilena ? "伊蕾娜" : "奥斯温") + $"  ·  政治点 {view.Points:0.##}",
            19, Paper, right + 4, 90, width - 190, 42, _ui.Bold);
        Btn(_root, "NView", ilena ? "转看御前   ⇄" : "转看公主案头   ⇄", edge - 174, 90, 174, 42,
            () => PickNegotiation(view, "view"), Tone.Selected, 16, "浏览另一方可办事项。看到进度不等于持有对方的原件。",
            view.Moves.Any(m => m.Id == "view"));
        float y = 145, h = H - 222;
        var docket = Sheet(_root, new Color(Deep, .97f), Ochre, 2).At(x, y, left, h);
        var log = Sheet(_root, new Color(Dark, .96f), Rule, 2).At(right, y, width, h);
        NegotiationDocket(view, docket, left, h);
        NegotiationNotes(view, log, width, h);

        string hint = view.Ending.Closed ? "试演结卷。原记录保留，退位和继位另行办理。" :
            view.Direction != "" ? "最后方向已定。继续推进，途中仍须本人答复。" :
            view.Day >= 18 ? "查验已办。可以继续处理事项，也可到「收束」选定最后方向。" :
            view.Day < 15 ? "第 15 日答复　·　第 18 日查验　·　数值与期限均为试排" :
            "第 18 日查验前可以办理交卷和另接的差事。";
        Line(_root, x, H - 65, w);
        Fitted(_root, _negNotice == "" ? hint : _negNotice, 16, _negNotice == "" ? Soft : Gold,
            x, H - 56, w - 386, 44);
        if (view.Ending.Closed)
        {
            if (_negPreview != null)
                Btn(_root, "NPreview", "兄妹后日谈  ·  预览    ›", edge - 273, H - 57, 273, 46,
                    () => _negPreview(view.Ending), Tone.Primary, 17);
        }
        else
        {
            Btn(_root, "NDay", "再过一日", edge - 363, H - 57, 147, 46,
                () => PickNegotiation(view, "day"), Tone.Plain, 17);
            Btn(_root, "NNext", "下一件事     ›", edge - 205, H - 57, 205, 46,
                () => PickNegotiation(view, "next"), Tone.Primary, 18, "推进到下一个关键日或办结日。必须亲答时暂停。");
        }
    }

    private void NegotiationDocket(NegotiationView view, Control card, float w, float h)
    {
        var tab = view.Tabs[_negTab];
        int size = Math.Clamp((int)((h - 143) / 68), 4, 7);
        var all = view.Moves.Where(a => a.Tab == _negTab).ToArray();
        int pages = Math.Max(1, (all.Length + size - 1) / size);
        _negPage = Math.Min(_negPage, pages - 1);
        Fitted(card, tab.Lead, 24, Paper, 23, 12, w - (pages > 1 ? 210 : 48), 45, _ui.Serif);
        if (pages > 1)
        {
            Btn(card, "NPrev", "‹", w - 166, 16, 44, 34, () => { _negPage--; Refresh(); }, Tone.Plain, 17, "上一页", _negPage > 0);
            Txt(card, $"{_negPage + 1} / {pages}", 15, Gold, w - 120, 16, 53, 35, _ui.Bold, Align.Center);
            Btn(card, "NMore", "›", w - 65, 16, 44, 34, () => { _negPage++; Refresh(); }, Tone.Plain, 17, "下一页", _negPage + 1 < pages);
        }
        Para(card, tab.Detail, 16, Soft, 23, 59, w - 46, 76, leading: 2);
        Line(card, 23, 134, w - 46);
        if (all.Length == 0)
        {
            string hint = view.Ending.Closed ? "本卷已收。可查卷内记录，或另试不同的起点。" :
                view.Direction != "" ? "方向已定。下一件事仍有待办的程序。" :
                _negTab == 4 ? "先办查验，再取最后一份文书。" :
                "此刻这张案头没有可办事项。可以切换案头，或推进到下一件事。";
            Para(card, hint, 18, Lichen, 25, 168, w - 50, 78);
            return;
        }
        var items = all.Skip(_negPage * size).Take(size).ToArray();
        float pitch = Math.Min(85, (h - 157) / items.Length);
        for (int i = 0; i < items.Length; i++)
        {
            var move = items[i];
            string detail = move.Enabled ? move.Detail : move.Block;
            float row = 146 + pitch * i;
            var b = Btn(card, "N_" + move.Id, "", 20, row, w - 40, pitch - 6,
                () => PickNegotiation(view, move.Id), Tone.Plain, 16, move.Detail, move.Enabled);
            Mat(b, move.Enabled ? Ochre : InkRed).At(0, 0, 4, pitch - 6);
            Fitted(b, move.Label, 18, move.Enabled ? Gold : Dull, 19, 3, w - 116, (pitch - 10) * .52f, _ui.Bold);
            Fitted(b, detail, 15, move.Enabled ? Soft : Red, 19, (pitch - 10) * .52f + 1, w - 98, (pitch - 10) * .48f);
            Txt(b, move.Enabled ? "›" : "×", 23, move.Enabled ? Lichen : Dull, w - 82, 3, 38, pitch - 14, _ui.Roman, Align.Center);
        }
    }
}
