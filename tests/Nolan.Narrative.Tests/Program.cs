using Nolan.Core.Narrative;
using static Nolan.Core.Narrative.ChoiceResult;

var cases = new (string Name, Action Test)[]
{
    ("in-person choice", InPerson),
    ("off-site choices lead to different outcomes", OffSite),
    ("only visible options can be submitted", Visibility),
    ("presence grants no permission", Denied),
    ("off-site access is scoped to each chapter", ChapterAccess),
    ("invalid offers and stale submissions", Stale),
    ("materials stay restricted until explicit delivery or publication", Materials),
    ("one settlement per instance across restore", Once),
    ("missing second target rolls back", () => RejectEffect("missing", MissingMetric)),
    ("upper overflow rolls back", () => RejectEffect("overflow", MetricOverflow)),
    ("lower overflow rolls back", () => RejectEffect("underflow", MetricOverflow)),
    ("intermediate overflow rolls back even when the net delta is zero", () => RejectEffect("cancel", MetricOverflow)),
    ("repeated targets accumulate in definition order", RepeatedTarget),
    ("snapshot branches and earlier views are independent", Independent),
    ("caller collections cannot change a session", DetachedInputs),
    ("ambiguous option IDs are rejected", DuplicateOptionIds)
};

int failed = 0;
foreach (var (name, test) in cases)
{
    try
    {
        test();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception error)
    {
        failed++;
        Console.Error.WriteLine($"FAIL {name} {error}");
    }
}

Console.WriteLine($"Narrative tests: {cases.Length - failed}/{cases.Length} passed, {failed} failed.");
return failed == 0 ? 0 : 1;

static NarrativeSession Start(string chapter = "chapter-a", bool remoteOpen = true) => new(
    chapter, "observer",
    new Dictionary<string, int> { ["signal"] = 10, ["upper"] = int.MaxValue, ["lower"] = int.MinValue },
    [
        new("local", CharacterPresent: true, OpenToPlayer: true, [new("raise", true, [new("signal", 1)])]),
        new("remote", CharacterPresent: false, OpenToPlayer: remoteOpen,
        [
            new("raise", true, [new("signal", 3)]),
            new("hidden", false, [new("signal", 50)]),
            new("lower", true, [new("signal", -2)])
        ]),
        new("closed", true, false, [new("raise", true, [new("signal", 1)])]),
        new("invisible", false, true, [new("hidden", false, [])]),
        new("effects", false, true,
        [
            new("missing", true, [new("signal", 2), new("absent", 1)]),
            new("overflow", true, [new("signal", 2), new("upper", 1)]),
            new("underflow", true, [new("signal", 2), new("lower", -1)]),
            new("cancel", true, [new("upper", 1), new("upper", -1)]),
            new("repeat", true, [new("signal", 4), new("signal", -1)])
        ])
    ],
    [new("letter", "Letter title", "Letter body"), new("notice", "Notice title", "Notice body")]);

static NarrativeSession Waiting(string definition = "remote")
{
    var session = Start();
    Equal(Accepted, session.Offer(definition, "event-1"));
    return session;
}

static void InPerson()
{
    var session = Waiting("local");
    var prompt = session.Query().Pending!;
    Equal(true, prompt.CharacterPresent);
    Equal(Accepted, session.Choose(prompt.DefinitionId, prompt.InstanceId, prompt.OptionIds.Single()));
    Equal(11, session.Capture().Metrics["signal"]);
    Equal("observer", session.Query().CharacterId);
    Equal(0, session.Query().Materials.Count);
    Equal(null, session.Query().Pending);
}

static void OffSite()
{
    var session = Waiting();
    var saved = session.Capture();
    Equal(10, saved.Metrics["signal"]);
    Equal(false, session.Query().Pending!.CharacterPresent);
    Equal(Accepted, session.Choose("remote", "event-1", "raise"));
    Equal(13, session.Capture().Metrics["signal"]);

    var other = NarrativeSession.Restore(saved);
    var view = other.Query();
    Equal(true, view.Pending!.OptionIds.SequenceEqual(["raise", "lower"]));
    Equal(InvalidOption, other.Choose("remote", "event-1", "hidden"));
    Equal("remote", view.Pending.DefinitionId);
    Equal("event-1", view.Pending.InstanceId);
    Equal(Accepted, other.Choose("remote", "event-1", "lower"));
    Equal(8, other.Capture().Metrics["signal"]);
    foreach (var branch in new[] { session, other })
    {
        Equal("chapter-a", branch.Query().ChapterId);
        Equal("observer", branch.Query().CharacterId);
        Equal(null, branch.Query().Pending);
        Equal(0, branch.Query().Materials.Count);
        Equal(NotAllowed, branch.Offer("closed", "event-2"));
    }
}

static void Visibility()
{
    var session = Waiting();
    var before = session.Capture();
    Equal(true, session.Query().Pending!.OptionIds.SequenceEqual(["raise", "lower"]));
    foreach (string id in new[] { "hidden", "unknown", "RAISE", "" })
    {
        Equal(InvalidOption, session.Choose("remote", "event-1", id));
        Equal(before, session.Capture());
    }
}

static void Denied()
{
    var session = Start();
    var before = session.Capture();
    Equal(NotAllowed, session.Offer("closed", "event-1"));
    Equal(NotAllowed, session.Offer("invisible", "event-1"));
    Equal(StaleInstance, session.Choose("closed", "event-1", "raise"));
    Equal(null, session.Query().Pending);
    Equal(before, session.Capture());
}

static void ChapterAccess()
{
    var open = Waiting();
    var closed = Start("chapter-b", remoteOpen: false);
    var before = closed.Capture();
    var prompt = open.Query().Pending!;
    Equal(NotAllowed, closed.Offer(prompt.DefinitionId, prompt.InstanceId));
    Equal(StaleInstance, closed.Choose(prompt.DefinitionId, prompt.InstanceId, "raise"));
    Equal(before, closed.Capture());
    Equal(null, closed.Query().Pending);
    Equal(Accepted, open.Choose(prompt.DefinitionId, prompt.InstanceId, "raise"));
    Equal(10, closed.Capture().Metrics["signal"]);
}

static void Stale()
{
    var session = Start();
    var initial = session.Capture();
    Equal(UnknownDefinition, session.Offer("unknown", "event-1"));
    Equal(InvalidInstance, session.Offer("remote", " "));
    Equal(initial, session.Capture());

    Equal(Accepted, session.Offer("remote", "event-2"));
    var waiting = session.Capture();
    Equal(AlreadyPending, session.Offer("local", "event-3"));
    Equal(StaleInstance, session.Choose("remote", "event-1", "raise"));
    Equal(StaleInstance, session.Choose("local", "event-2", "raise"));
    Equal(InvalidInstance, session.Choose("remote", "", "raise"));
    Equal(waiting, session.Capture());
}

static void Materials()
{
    var session = Waiting();
    Equal(0, session.Query().Materials.Count);
    Equal(Accepted, session.Choose("remote", "event-1", "lower"));
    var before = session.Capture();
    Equal(false, session.Receive("elsewhere", "letter"));
    Equal(false, session.Publish("unknown"));
    Equal(before, session.Capture());
    var restricted = session.Query().Materials;
    Equal(0, restricted.Count);
    Equal(null, restricted.GetValueOrDefault("letter"));
    Equal(null, restricted.GetValueOrDefault("unknown"));

    Equal(true, session.Receive("observer", "letter"));
    Equal("Letter body", session.Query().Materials.Values.Single().Text);
    Equal(null, session.Query().Materials.GetValueOrDefault("notice"));
    Equal(true, session.Publish("notice"));
    Equal("Notice title", session.Query().Materials["notice"].Title);
    Equal(false, session.Receive("observer", "letter"));
    Equal(false, session.Publish("notice"));
    Equal(2, session.Query().Materials.Count);
    Equal(NotAllowed, session.Offer("closed", "event-2"));
    Equal(8, session.Capture().Metrics["signal"]);
}

static void Once()
{
    var session = Waiting();
    Equal(Accepted, session.Choose("remote", "event-1", "raise"));
    var done = session.Capture();
    Equal(new ResolvedChoice("remote", "raise"), done.ResolvedByInstance["event-1"]);
    Equal(AlreadyResolved, session.Choose("remote", "event-1", "raise"));
    Equal(done, session.Capture());

    var resumed = NarrativeSession.Restore(done);
    Equal(AlreadyResolved, resumed.Offer("local", "event-1"));
    Equal(Accepted, resumed.Offer("remote", "event-2"));
    var waiting = resumed.Capture();
    Equal(AlreadyResolved, resumed.Choose("remote", "event-1", "lower"));
    Equal(waiting, resumed.Capture());
    Equal(Accepted, resumed.Choose("remote", "event-2", "lower"));
    Equal(11, resumed.Capture().Metrics["signal"]);
    Equal(2, resumed.Capture().ResolvedByInstance.Count);
}

static void RejectEffect(string option, ChoiceResult expected)
{
    var session = Waiting("effects");
    var before = session.Capture();
    Equal(expected, session.Choose("effects", "event-1", option));
    Equal(before, session.Capture());
    Equal(10, session.Capture().Metrics["signal"]);
    Equal(Accepted, session.Choose("effects", "event-1", "repeat"));
    Equal(13, session.Capture().Metrics["signal"]);
}

static void RepeatedTarget()
{
    var session = Waiting("effects");
    Equal(Accepted, session.Choose("effects", "event-1", "repeat"));
    Equal(13, session.Capture().Metrics["signal"]);
    Equal(int.MaxValue, session.Capture().Metrics["upper"]);
    Equal(int.MinValue, session.Capture().Metrics["lower"]);
}

static void Independent()
{
    var session = Waiting();
    Equal(true, session.Publish("notice"));
    var before = session.Capture();
    var previousView = session.Query();
    var branch = NarrativeSession.Restore(before);

    Equal(true, session.Receive("observer", "letter"));
    Equal(Accepted, session.Choose("remote", "event-1", "raise"));
    Equal("notice", previousView.Materials.Keys.Single());
    Equal("event-1", previousView.Pending!.InstanceId);
    Equal("notice", branch.Query().Materials.Keys.Single());
    Equal(Accepted, branch.Choose("remote", "event-1", "lower"));
    Equal(10, before.Metrics["signal"]);
    Equal(0, before.ResolvedByInstance.Count);
    Equal("event-1", before.Pending!.InstanceId);
    Equal("notice", before.KnownMaterialIds.Single());
    Equal(13, session.Capture().Metrics["signal"]);
    Equal(8, branch.Capture().Metrics["signal"]);
}

static void DetachedInputs()
{
    var metrics = new Dictionary<string, int> { ["signal"] = 1 };
    ChoiceDefinition[] choices = [new("scene", false, true, [new("raise", true, [new("signal", 1)])])];
    NarrativeMaterial[] materials = [new("notice", "Original", "Text")];
    var session = new NarrativeSession("chapter-a", "observer", metrics, choices, materials);
    metrics.Clear();
    choices[0] = choices[0] with { OpenToPlayer = false };
    materials[0] = materials[0] with { Title = "Changed" };

    Equal(Accepted, session.Offer("scene", "event-1"));
    Equal(Accepted, session.Choose("scene", "event-1", "raise"));
    Equal(2, session.Capture().Metrics["signal"]);
    Equal(true, session.Publish("notice"));
    Equal("Original", session.Query().Materials["notice"].Title);
}

static void DuplicateOptionIds()
{
    try
    {
        _ = new NarrativeSession("chapter-a", "observer", new Dictionary<string, int>(),
            [new("scene", true, true, [new("same", false, []), new("same", true, [])])], []);
    }
    catch (ArgumentException)
    {
        return;
    }
    throw new InvalidOperationException("Accepted duplicate option IDs.");
}

static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"Expected {expected}, got {actual}.");
}
