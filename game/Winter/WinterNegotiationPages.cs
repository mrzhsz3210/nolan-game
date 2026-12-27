using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private void NegotiationNotes(NegotiationView v, Control card, float w, float h)
    {
        const float pad = 20;
        float rail = w - 2 * pad;
        var sides = new[] { ("御前", v.Oswin, Gold), ("公主", v.Ilena, Lichen), ("中立", v.Neutral, Dull) };
        int count = 0;
        for (int i = 0; i < sides.Length; i++)
        {
            var (name, n, color) = sides[i];
            Txt(card, $"{name}    {n} 城", 16, color, pad + rail * i / 3, 11, rail / 3, 30, _ui.Bold, Align.Center);
            if (n > 0) Mat(card, color).At(pad + rail * count / 20, 47, rail * n / 20, 4);
            count += n;
        }
        Fitted(card, $"白榆  ·  {v.ElmLead}     /     {v.Authority}", 16, Paper, pad, 58, rail, 27);
        string freeze = $"常规首槽冻结 {v.PrimaryDays:0.##} 日     " +
            (v.Ending.LostPower ? $"次槽停用 {v.SecondaryDays:0.##} 日" : $"次槽冻结 {v.SecondaryDays:0.##} 日");
        Fitted(card, freeze, 15, Dull, pad, 85, rail, 26);
        Line(card, pad, 117, rail);
        Txt(card, "两边在办", 17, Gold, pad, 122, 105, 30, _ui.Bold);
        Txt(card, "进度可见，原件仍须送达", 14, Dull, pad + 109, 122, rail - 109, 30, null, Align.Right);
        float y = 160;
        if (v.Tasks.Length == 0)
        {
            string available = v.Ending.Closed ? "事项已收束。" : v.Ending.LostPower ?
                "御前一项临时国策。公主可按现有身份争取支持。" : "御前一项临时国策，公主一个主方向。两部可并行准备。";
            Para(card, available, 16, Soft, pad, y, rail, 66);
            y += 64;
        }
        foreach (var task in v.Tasks)
        {
            float fraction = task.Progress / (float)task.Total;
            var color = task.Owner == "御前" ? Gold : Lichen;
            Fitted(card, task.Owner + "   ·   " + task.Title, 16, Paper, pad, y, rail - 143, 27);
            Txt(card, $"{task.Progress}/{task.Total}    余 {task.Remaining} 日", 15, color,
                pad + rail - 138, y, 138, 27, _ui.Bold, Align.Right);
            Mat(card, Dim).At(pad, y + 30, rail, 3);
            if (fraction > 0) Mat(card, color).At(pad, y + 30, rail * fraction, 3);
            y += 42;
        }
        Line(card, pad, y + 2, rail);
        y += 11;
        int perPage = Math.Max(1, (int)((h - y - 56) / 59));
        int pages = Math.Max(1, (v.History.Length + perPage - 1) / perPage);
        _negLog = Math.Clamp(_negLog, 0, pages - 1);
        Fitted(card, $"卷内记录   ·   {_negLog + 1} / {pages}", 16, Gold, pad, y, rail - 177, 33, _ui.Bold);
        Btn(card, "NOlder", "‹  早些", w - pad - 161, y, 77, 32, () => { _negLog++; Refresh(); },
            Tone.Plain, 14, "翻看先前所办事项", _negLog + 1 < pages);
        Btn(card, "NNewer", "近些  ›", w - pad - 77, y, 77, 32, () => { _negLog--; Refresh(); },
            Tone.Plain, 14, "翻回最近的回执", _negLog > 0);
        y += 42;
        foreach (var entry in v.History.Reverse().Skip(_negLog * perPage).Take(perPage))
        {
            int fs = 15;
            while (fs > 13 && ParagraphHeight(entry, fs, rail - 9, 1) > 54) fs--;
            var text = Para(card, entry, fs, Soft, pad, y, rail, 58, leading: 1);
            text.TooltipText = entry;
            text.MouseFilter = MouseFilterEnum.Stop;
            y += 59;
        }
    }

    private void NegotiationCases()
    {
        var cases = WinterNegotiation.Cases.ToList();
        if (_negOrigin != null)
            cases.Insert(0, new("linked", "从听证原卷再试", "重取两令、交涉、冻结进度和原来的有效职权。"));
        const float x = 34;
        float w = W - x * 2;
        Txt(_root, "同一件事，另换一个起点", 28, Paper, x, 91, w, 45, _ui.Serif);
        Fitted(_root, "下列条件只为复算。选择后重开本页，未留档的选择会被替换。听证原卷与先前留档不动。",
            16, Gold, x, 138, w, 31);
        const int columns = 3;
        float step = (w + 13) / columns;
        int rows = (cases.Count + columns - 1) / columns;
        float height = Math.Min(118, (H - 195) / rows);
        for (int i = 0; i < cases.Count; i++)
        {
            var item = cases[i];
            var button = Btn(_root, "NCase_" + item.Id, "", x + i % columns * step,
                180 + i / columns * height, step - 13, height - 11, () => OpenNegotiation(item.Id == "linked"
                    ? WinterNegotiation.Start(source: _negOrigin) : WinterNegotiation.Start(item.Id)),
                CurrentNegotiation?.Save.Scenario == item.Id ? Tone.Selected : Tone.Plain, 16, item.Detail);
            Fitted(button, item.Title, 19, Gold, 16, 5, step - 45, 32, _ui.Bold);
            Para(button, item.Detail, 15, Paper, 16, 38, step - 46, height - 50, leading: 1);
        }
    }

    private void NegotiationEvent(NegotiationView v)
    {
        // 程序页同样能留档。读盘只恢复动作历史，不把翻页进度当作本人作答。
        if (!_book.Book.Proceedings.TryGetValue(v.EventKey, out var page))
            page = v.EventKey switch
            {
                "negJosef" => new("会谈", "两页意见", "何塞尔支持伊蕾娜继位，另请讨论责任内阁。", "Chamber", "这两件事分开说。"),
                "negWithdraw" => new("御前", "尚未落笔", "撤回主持敕令的草案已经送到，尚待奥斯温亲署。", "Court", "原职权仍在。"),
                "negDismiss" => new("御前", "另取任免文书", "宰相职权来自现行条款。御前须按任免程序提出罢免。", "Cabinet", "另按本届条款办理。"),
                _ => new("送件处", "最后的磋商", "信差等着答复。两份文书已分别封好。", "Court", "谁去送这一趟？")
            };
        float w = Math.Min(W - 90, 1230), h = Math.Min(H - 109, 786);
        var paper = Sheet(_root, Cream, Ochre, 2).At((W - w) / 2, 89 + (H - 109 - h) / 2, w, h);
        Mat(paper, Clear, InkRule).At(7, 7, w - 14, h - 14);
        const float pad = 33;
        float picture = Math.Min(370, w * .31f), artX = w - pad - picture;
        Fitted(paper, page.Source, 16, Olive, pad, 15, artX - pad, 36, _ui.Bold);
        Fitted(paper, _negNotice == "" ? $"第 {v.Day} 日　　/　　等候本人答复" : _negNotice, 15, InkRed, artX, 15, picture, 36);
        Line(paper, pad, 55, w - pad * 2, InkRule);
        Line(paper, pad, 58, w - pad * 2, InkRule);
        Txt(paper, page.Title, 32, Charcoal, pad, 69, artX - pad - 21, 51, _ui.Serif);
        float foot = h - 139;
        int leaves = Passage(paper, "neg/" + v.EventKey + "/" + v.Save.Actions.Length,
            page.Text, h > 685 ? 20 : 18, pad, 129, artX - pad - 24, foot - 147, 3);
        float artH = foot - (leaves > 1 ? 188 : 140);
        Mat(paper, Clear, Ochre).At(artX - 3, 79, picture + 6, artH + 6);
        Art(paper, page.Picture, artX, 82, picture, artH);
        Fitted(paper, page.Reply, 16, Olive, artX, 89 + artH, picture, 31, _ui.Serif);
        if (leaves > 1) LeafNav(paper, artX + (picture - 271) / 2, foot - 57, "NLeaf");
        Line(paper, pad, foot - 9, w - 2 * pad, InkRule);
        for (int i = 0; i < v.Moves.Length; i++)
        {
            var move = v.Moves[i];
            var btn = Btn(paper, "N_" + move.Id, "", pad, foot + i * 57, w - 2 * pad, 51,
                () => PickNegotiation(v, move.Id), Tone.Plain, 16, move.Detail);
            Mat(btn, Ochre).At(0, 0, 4, 51);
            Txt(btn, Numerals[i], 16, Gold, 9, 0, 40, 51, _ui.Roman, Align.Center);
            Fitted(btn, move.Label, 18, Paper, 54, 0, 301, 51, _ui.Bold);
            Fitted(btn, move.Detail, 16, Soft, 359, 0, w - 447, 51);
        }
    }
}
