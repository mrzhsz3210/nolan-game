namespace Nolan.Core.Winter.Office;

/// <summary>日数从 1028 年元旦的 0 起算。日内分钟取 0 至 1439，未签批、未到货用 -1。</summary>
public sealed record OfficeInput(int Day, bool Authorized, bool Inspector, bool AuditBoost, bool Delegated,
    int FundDay, int ArrivalDay, string Cause, string Plan, bool Expedite, string Probe, string Response,
    bool Petition, bool Workers, bool Favor, int DayMinute = 0, decimal TransferLimit = 2000m, int ExtraStation = 0, bool WitnessedDeletion = false, bool YardAccepted = false);

/// <summary>
/// 只给伊蕾娜的投影。未签发时 InstructionDays 为 -1，未复核前 Eligible、Missing 为 -1。
/// 临时食宿不计入冬赈实领，Transfer、Recovered、Reissued 分别是市库收到、追缴与补发的累计洛朗。
/// </summary>
public sealed record OfficeView(bool Chair, string Interior, string City, string[] Nodes, int InstructionDays,
    bool Cleared, bool Verified, int Listed, int Eligible, int Delivered, int EmergencyHomes, int Missing,
    decimal Transfer, decimal Recovered, decimal Reissued, string Finding, string Evidence,
    int Crown, int House, int Ministries, int Reliance, string[] Documents)
{
    public int? TransferDay { get; init; }
    public bool MonthlyRecognition { get; init; }
    public bool ResponsibilityReviewed { get; init; }
}
