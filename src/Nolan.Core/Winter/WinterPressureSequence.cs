using static Nolan.Core.Winter.WinterTransfer;

namespace Nolan.Core.Winter;

/// <summary>交接演出只在署名前接收涉及政治选择的答复。签署后只读，快进与顺读走到同一份文书。</summary>
public sealed record DeedSequence
{
    private DeedSequence(Transition course, Role who)
    {
        Course = course;
        Who = who;
    }

    public static DeedSequence Begin(Transition course, Role who)
    {
        if (who is not (Role.Oswin or Role.Ilena) || !course.Imperial)
            throw new ArgumentException("交接须由兄妹本人按实际职权阅读。");
        if (who == Role.Ilena || course.By == SignaturePath.Delegated)
            course = course with { Offered = course.Offered ?? false };
        return new(course, who);
    }

    public Role Who {get;}
    public Transition Course {get; private init;}
    public string Stage {get; private init;} = "north";
    public int Page {get; private init;}
    public bool Shared => Course.Balance?.Shared == true && Course.Prior is not
        (PreviousPower.Withdrawn or PreviousPower.Dismissed);
    // 两令先相抵时已决裂。避开冲突的原案仍保留当时的和解，分歧至北进事件才明示。
    public bool Ruptured => Course.Frozen != null || Stage != "north";
    public bool Done => Stage == "done";
    public bool InForce => Page > 0 && !Done;
    public bool CanSkip => Stage == "deed" && Page > 0 && Page < Schedule.Length - 1;
    public string Special => Stage switch
    {
        "finally" => "奥斯温·维萨尔的压力永久为0",
        "ascend" => "伊蕾娜·维萨尔接掌国玺，从此亲行皇帝职权。",
        _ => ""
    };
    public long[] Schedule => Course.Late
        ? [Time(20), Time(20,30), Time(20,31), Time(20,40), Time(20,50), Time(21), Time(21,10)]
        : [Time(20), Time(20,30), Time(20,31), Time(20,40), Time(20,50), Time(21)];
    public TransferView State => Read(Course, Schedule[Page]);
    private string Last => Who==Role.Oswin ? "finally" : "ascend";

    public DeedSequence Next(string action)
    {
        if (Stage == "initiative" && action is "offer" or "wait")
        {
            var course = Course with { Offered = action == "offer" };
            return this with { Course = course, Stage = course.Voluntary ? "free" : "pressed" };
        }
        if (action == "skip" && CanSkip) return this with { Page = Schedule.Length - 1 };
        if (action != "read") throw new InvalidOperationException("这项操作不属于当前的交接手续。");
        return Stage switch
        {
            "north" => this with { Stage = Course.AwaitingOffer ? "initiative" : Course.Voluntary ? "free" : "pressed" },
            "free" or "pressed" => this with { Stage = "deed" },
            "deed" when Page < Schedule.Length - 1 => this with { Page = Page + 1 },
            "deed" when State.HandedOver => this with { Stage = Shared ? "common" : Last },
            "common" => this with { Stage = Last },
            "finally" or "ascend" => this with { Stage = "done" },
            _ => throw new InvalidOperationException("请先答复当前事件，或在已办结后查阅原卷。")
        };
    }
}
