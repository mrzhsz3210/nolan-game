namespace Nolan.Core.Assembly;

public enum SeatKind
{
    Ordinary,
    Reserved,
    NamedLife
}

// A vacant constituency seat keeps its ID and kind, with a null MemberId.
public readonly record struct AssemblySeat(string SeatId, SeatKind Kind, string? MemberId = null);
public readonly record struct SeatRegistration(string SeatId, string MemberId);

/// <summary>One roster snapshot. Changes return a new snapshot effective at the handover.</summary>
public sealed class AssemblyRoster
{
    private readonly Dictionary<string, string> _seatByMember = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, AssemblySeat> Seats { get; }
    public int StatutorySeatCount => Seats.Count;
    public int IncumbentCount => _seatByMember.Count;

    public AssemblyRoster(IEnumerable<AssemblySeat> seats)
        : this(seats.ToDictionary(seat => seat.SeatId, StringComparer.Ordinal))
    {
    }

    private AssemblyRoster(Dictionary<string, AssemblySeat> seats)
    {
        foreach (var seat in seats.Values)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(seat.SeatId);
            if (!Enum.IsDefined(seat.Kind))
                throw new ArgumentOutOfRangeException(nameof(seats), seat.Kind, "Unknown seat kind.");

            if (seat.MemberId is null && seat.Kind != SeatKind.NamedLife)
                continue;

            ArgumentException.ThrowIfNullOrWhiteSpace(seat.MemberId);
            if (!_seatByMember.TryAdd(seat.MemberId, seat.SeatId))
                throw new ArgumentException($"Member '{seat.MemberId}' occupies multiple seats.", nameof(seats));
        }
        Seats = seats.AsReadOnly();
    }

    public AssemblyRoster RemoveMember(string memberId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memberId);
        if (!_seatByMember.TryGetValue(memberId, out var seatId))
            throw new ArgumentException($"Member '{memberId}' is not in office.", nameof(memberId));

        var next = new Dictionary<string, AssemblySeat>(Seats, StringComparer.Ordinal);
        var seat = next[seatId];
        if (seat.Kind == SeatKind.NamedLife)
            next.Remove(seatId);
        else
            next[seatId] = seat with { MemberId = null };

        return new AssemblyRoster(next);
    }

    /// <summary>Fill or replace constituency seats in a single registration.</summary>
    public AssemblyRoster Register(IEnumerable<SeatRegistration> registrations)
    {
        ArgumentNullException.ThrowIfNull(registrations);
        var next = new Dictionary<string, AssemblySeat>(Seats, StringComparer.Ordinal);
        var touched = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (seatId, memberId) in registrations)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(seatId);
            ArgumentException.ThrowIfNullOrWhiteSpace(memberId);
            if (!touched.Add(seatId))
                throw new ArgumentException($"Seat '{seatId}' was submitted twice.", nameof(registrations));
            if (!next.TryGetValue(seatId, out var seat) || seat.Kind == SeatKind.NamedLife)
                throw new ArgumentException($"'{seatId}' is not a constituency seat.", nameof(registrations));
            next[seatId] = seat with { MemberId = memberId };
        }

        // Validate one seat per member on the final roster, independent of handover order.
        return new AssemblyRoster(next);
    }

    public int RequiredAttendance(AssemblyMatter matter)
    {
        int basis = matter switch
        {
            AssemblyMatter.Ordinary => IncumbentCount,
            AssemblyMatter.MajorInstitutionalReform or AssemblyMatter.ConstitutionalAmendment => StatutorySeatCount,
            _ => throw new ArgumentOutOfRangeException(nameof(matter), matter, "Unknown matter.")
        };
        return basis / 2 + 1;
    }

    public AssemblyAttendance CheckAttendance(IEnumerable<string> memberIds)
    {
        ArgumentNullException.ThrowIfNull(memberIds);
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var memberId in memberIds)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(memberId);
            if (!_seatByMember.ContainsKey(memberId))
                throw new ArgumentException($"Member '{memberId}' is not in office.", nameof(memberIds));
            if (!present.Add(memberId))
                throw new ArgumentException($"Member '{memberId}' attended twice.", nameof(memberIds));
        }
        return new AssemblyAttendance(this, present);
    }
}
