namespace Nolan.Core.Winter.Office;

public static partial class WinterOffice
{
    // 听证与继位共用同一份已生效的旧撤令。前篇已确定的事实不再判威望、信任和专项依赖。
    internal static DecreeSession InheritWithdrawal(long at)
    {
        var old = ChancellorTrialData.Administration(at, true);
        return new(old.Desk, old.Cabinet, old.Papers, old.Politics, old.Trust, old.Links, old.Prestige,
            new(at, at));
    }

    /// <summary>听证带入实际撤令时刻。只有独立的先撤令样本才另演交接前夜的亲审、撤令。</summary>
    public static DecreeSession EveOfTransfer(PreviousPower prior, long midnight, long? withdrawnAt = null)
    {
        if (withdrawnAt is long at)
        {
            if (prior != PreviousPower.Withdrawn || at < 0 || at >= midnight)
                throw new ArgumentException("只接受交接日以前已经生效的全撤敕令。", nameof(withdrawnAt));
            var inherited = InheritWithdrawal(at);
            inherited.AdvanceTo(midnight);
            return inherited;
        }
        var office=TrialCourt(false);
        // 御前先亲审分摊案，降低过高的专项依赖，方可提出完全撤令。
        if(prior==PreviousPower.Withdrawn && !ReviewAtCourt(office))
            throw new InvalidOperationException("冬赈分摊仍须原主持人办理。");
        office.AdvanceTo(midnight-1440);
        if(prior==PreviousPower.Limited && !office.Limit(DecreeLimit.Report,true))
            throw new InvalidOperationException("限制报送失败。");
        if(prior==PreviousPower.Withdrawn && !office.Sign(true,midnight-180))
            throw new InvalidOperationException($"未能在前夜撤回敕令。{office.Inspect(true)}");
        return office;
    }
}
