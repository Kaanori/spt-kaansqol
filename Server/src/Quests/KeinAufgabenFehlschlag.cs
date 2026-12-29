// ---------------------------------------------------------------
//  No quest failure  (formerly its own server mod KeinAufgabenFehlschlag 1.0.0)
//
//  Logic taken over 1:1. The only change: the settings come from the
//  noQuestFailures section of Kaan's QoL config.json (Einstellungen.cs),
//  and the rework does not run if the old standalone mod is still installed.
//
//  WHY: on 03.11.2026 the Skier quest "Unsinn" (Bullshit)
//  failed five times in a row - once when all four
//  objectives were already done: a Scav on Customs attacked,
//  Kaan fights back, quest gone, everything from the start.
//
//  HOW QUESTS FAIL IN SPT 4.1.6 (proven from client and server
//  decompile):
//   - Every quest has a list conditions.Fail. The GAME checks
//     it (Quest.CheckForStatusChange, "TestAny"): if ONE of them is
//     fulfilled, the quest goes to Fail or FailRestartable
//     (Restartable=true). After the raid the server takes over the
//     game's state (LocationLifecycleService.ProcessPostRaidQuests).
//   - Outside the raid the game sends "QuestFail" to the server
//     (QuestHelper.FailQuest), e.g. for trader reputation (TraderStanding).
//   - If you hand in a quest, all quests fail whose Fail
//     list names this quest with status "Success"
//     (QuestHelper.GetQuestsFromProfileFailedByCompletingQuest) -
//     these are story branches ("either A or B").
//   - Time limits: condition "QuestTime" in the Fail list (time since
//     acceptance). Dailies/weeklies expire with the rotation
//     (endTime); the server then deletes accepted, unfinished
//     quests including progress (RepeatableQuestController.
//     ProcessExpiredQuests).
//
//  WHAT THE MOD DOES (at server start, after all other mods, only
//  in memory - no file is changed):
//   1. Remove Fail conditions that are triggered by play style
//      (kills, death/leaving the raid, reputation, wrong place, ...).
//   2. Keep story branches: Fail conditions of type "Quest"
//      (either/or) and "GlobalVariableValue" (dialogue decision)
//      stay, invisible helper quests (notDisplayedQuest, VisitAPI)
//      are not touched at all. Likewise ALL Fail conditions of a
//      quest whose failure unlocks another quest
//      (e.g. "Hot Wheels" -> "Let's Try Again" -> "Inevitable
//      Response") - otherwise this branch would never be reachable again.
//   3. Remove time limits ("QuestTime").
//   4. Dailies/weeklies: accepted, not yet finished
//      quests survive the rotation with their progress.
//   Optional: lift the one-raid requirement, lift waiting times.
// ---------------------------------------------------------------
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using HarmonyLib;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Reflection.Patching;
// Path also exists in the EFT models - set an alias.
using Path = System.IO.Path;

namespace KaansQoL.Server;

/// <summary>Runtime values of the rework (from the noQuestFailures section of config.json).</summary>
public sealed class AufgabenEinstellungen
{
    public bool KeineFehlschlaege = true;
    public bool KeineZeitlimits = true;
    public bool AuchTaeglich = true;
    public bool StoryBehalten = true;
    public bool EinRaidAufheben = false;
    public bool KeineWartezeiten = false;
    public HashSet<string> Ausnahmen = new(StringComparer.OrdinalIgnoreCase);
    public bool Ausfuehrlich = true;

    public static AufgabenEinstellungen Von(FehlschlagEinstellungen c)
    {
        var e = new AufgabenEinstellungen
        {
            KeineFehlschlaege = c.NoFailures,
            KeineZeitlimits = c.NoTimeLimits,
            AuchTaeglich = c.IncludeDailies,
            StoryBehalten = c.KeepStoryBranches,
            EinRaidAufheben = c.LiftSingleRaid,
            KeineWartezeiten = c.NoWaitTimes,
            Ausfuehrlich = c.VerboseLog
        };
        foreach (var a in c.Exceptions)
            if (!string.IsNullOrWhiteSpace(a))
                e.Ausnahmen.Add(a.Trim());
        return e;
    }
}

// As late as possible, so that all mods have already created their quests
// (VisitAPI, QuestBackport, WTT, Painter, Icebreaker ... run up to ~1000021).
[Injectable(TypePriority = int.MaxValue - 900)]
public class AufgabenUmbau(ISptLogger<AufgabenUmbau> logger, TemplateTable vorlagen) : IOnLoad
{
    private const string P = "[No Quest Failures] ";

    private sealed class Zaehler
    {
        public int Quests, FailEntfernt, ZeitEntfernt, VerzweigungBehalten, FailPfadQuests, EinRaid, Warte, Versteckt;
    }

    // Story mechanics the player never sees as a normal trader quest:
    //  - notDisplayedQuest: invisible helper quests (state switches),
    //  - isStoryQuest: the steps of the main story line. They are restartable and
    //    use their fail conditions to reset a step (e.g. after dying in the raid);
    //    without them a step can no longer be reset and the story gets stuck.
    // Since SPT 5.0 both are real properties of Quest. Up to 4.1 notDisplayedQuest
    // only arrived in ExtensionData, which is still read for quests added by other mods.
    private static bool Versteckt(Quest q)
    {
        if (q.NotDisplayedQuest == true || q.IsStoryQuest == true)
            return true;
        if (q.ExtensionData is null || !q.ExtensionData.TryGetValue("notDisplayedQuest", out var v) || v is null)
            return false;
        return v switch
        {
            bool b => b,
            JsonElement e => e.ValueKind == JsonValueKind.True,
            _ => string.Equals(v.ToString(), "true", StringComparison.OrdinalIgnoreCase)
        };
    }

    public Task OnLoadAsync(CancellationToken abbruch)
    {
        string ordner = Path.GetDirectoryName(typeof(AufgabenUmbau).Assembly.Location) ?? ".";

        // If the old standalone mod is still there, it already does exactly this work - do not run twice
        // (the Fail rework would be harmless, but the patch for dailies/weeklies would apply twice).
        if (AlteMods.Da("KeinAufgabenFehlschlag", "KeinAufgabenFehlschlag.dll"))
        {
            logger.Warning(P + "The old server mod KeinAufgabenFehlschlag is still installed - this part stays OFF so nothing is done twice. "
                           + "Move the folder out of user/mods to use the built-in version.");
            return Task.CompletedTask;
        }

        Merken();
        _instanz = this;
        _ordner = ordner;

        // The patch is always in place; TaeglicheBehalten.Aktiv decides whether it does something,
        // so that the switch works while the server runs.
        TaeglicheBehalten.Logger = logger;
        try { new TaeglicheBehalten().Enable(); }
        catch (Exception ex) { logger.Error(P + "Patch for daily/weekly quests not active: " + ex.Message); }

        AufgabenEinstellungen cfg;
        try
        {
            var qol = Einstellungen.Laden(ordner, s => logger.Info(P + s), s => logger.Warning(P + s));
            if (!qol.NoQuestFailures.Enabled)
            {
                logger.Info(P + "noQuestFailures.enabled = false in config.json - quests stay as they are.");
                return Task.CompletedTask;
            }
            cfg = AufgabenEinstellungen.Von(qol.NoQuestFailures);
        }
        catch (Exception ex)
        {
            logger.Error(P + "config.json not readable, this part stays off: " + ex.Message);
            return Task.CompletedTask;
        }

        TaeglicheBehalten.Aktiv = cfg.AuchTaeglich && cfg.KeineZeitlimits;

        try
        {
            Verarbeiten(cfg, ordner);
        }
        catch (Exception ex)
        {
            logger.Error(P + "Error while rebuilding the quests: " + ex);
        }
        return Task.CompletedTask;
    }

    private static AufgabenUmbau? _instanz;
    private static string _ordner = ".";
    // How to undo everything this class may change. Filled once, before the first change.
    private static readonly List<Action> _zurueck = new();
    private static bool _gemerkt;

    /// <summary>Remember the untouched quests: fail lists, single-raid flags and waiting times.</summary>
    private void Merken()
    {
        if (_gemerkt) return;
        _gemerkt = true;
        void Liste(QuestConditionTypes? b)
        {
            if (b?.Fail is not { Count: > 0 } f) return;
            var kopie = f.ToList();
            // A new list instead of filling the old one: a request may be reading it right now.
            _zurueck.Add(() => b.Fail = kopie.ToList());
        }
        foreach (var (_, q) in vorlagen.Quests)
        {
            if (q.Conditions is null) continue;
            Liste(q.Conditions);
            foreach (var c in q.Conditions.AvailableForFinish ?? new())
            {
                if (c.OneSessionOnly == true) _zurueck.Add(() => c.OneSessionOnly = true);
                foreach (var s in c.Counter?.Conditions ?? new())
                    if (s.ResetOnSessionEnd == true) _zurueck.Add(() => s.ResetOnSessionEnd = true);
            }
            foreach (var c in q.Conditions.AvailableForStart ?? new())
                if (c.AvailableAfter > 0 || c.Dispersion > 0)
                {
                    var (warte, streuung) = (c.AvailableAfter, c.Dispersion);
                    _zurueck.Add(() => { c.AvailableAfter = warte; c.Dispersion = streuung; });
                }
        }
        var t = vorlagen.RepeatableQuests?.Templates;
        foreach (var rq in new[] { t?.Elimination, t?.Completion, t?.Exploration, t?.Pickup })
            Liste(rq?.Conditions);
    }

    /// <summary>Put the quests back, then apply the settings again (or leave it, if switched off).</summary>
    /// <returns>false if this part is not running (old standalone mod installed).</returns>
    public static bool Umschalten(FehlschlagEinstellungen einst)
    {
        var u = _instanz;
        if (u is null) return false;
        foreach (var z in _zurueck) z();
        var cfg = AufgabenEinstellungen.Von(einst);
        // The long list per quest is only written at server start.
        cfg.Ausfuehrlich = false;
        TaeglicheBehalten.Aktiv = einst.Enabled && cfg.AuchTaeglich && cfg.KeineZeitlimits;
        if (einst.Enabled) u.Verarbeiten(cfg, _ordner);
        else u.Log("Switched off - the quests are back at the game's own values.");
        return true;
    }

    private void Log(string text) => logger.Success(P + text);

    // SPT 5.0 dropped Quest.QuestName; the name now comes with the quest's own Localization.
    // Mod quests may still keep their text in the global locale - those fall back to the id.
    private static string QuestName(Quest q, string fallback)
    {
        if (q.Localization is not null && q.Localization.TryGetValue("en", out var texts) && texts is not null)
        {
            if (texts.TryGetValue($"{q.Id} name", out var name) && !string.IsNullOrWhiteSpace(name)) return name;
        }
        return fallback;
    }

    private static readonly HashSet<QuestStatusEnum> FailStatus =
        new() { QuestStatusEnum.Fail, QuestStatusEnum.FailRestartable, QuestStatusEnum.MarkedAsFailed };

    private static IEnumerable<string> Ziele(QuestCondition c)
    {
        if (c.Target is null) yield break;
        if (c.Target.IsList && c.Target.List != null)
            foreach (var t in c.Target.List) yield return t;
        else if (c.Target.IsItem && c.Target.Item != null)
            yield return c.Target.Item;
    }

    private void Verarbeiten(AufgabenEinstellungen cfg, string modOrdner)
    {
        var quests = vorlagen.Quests;
        string Name(string id) =>
            MongoId.IsValidMongoId(id) && quests.TryGetValue(new MongoId(id), out var q) ? QuestName(q, id) : id;

        // Quests whose FAILURE unlocks another quest
        // (status list contains Fail, but not Success).
        var failPfad = new Dictionary<string, List<string>>();
        foreach (var (qid, q) in quests)
            foreach (var c in q.Conditions?.AvailableForStart ?? new())
            {
                if (c.ConditionType != "Quest" || c.Status is null) continue;
                if (!c.Status.Overlaps(FailStatus) || c.Status.Contains(QuestStatusEnum.Success)) continue;
                foreach (var ziel in Ziele(c))
                {
                    if (!failPfad.TryGetValue(ziel, out var l)) failPfad[ziel] = l = new();
                    l.Add(QuestName(q, qid.ToString()));
                }
            }

        var herkunft = new Herkunft(Path.GetDirectoryName(modOrdner) ?? modOrdner);
        var jeMod = new SortedDictionary<string, Zaehler>(StringComparer.OrdinalIgnoreCase);
        var details = new List<string>();
        var ausnahmenGenutzt = new List<string>();
        var failPfadGemeldet = new List<string>();
        int verzweigungsQuests = 0, versteckt = 0;

        foreach (var (qid, q) in quests)
        {
            if (q.Conditions is null) continue;
            string id = qid.ToString();
            string name = QuestName(q, id);

            bool hatEtwas = (q.Conditions.Fail?.Count ?? 0) > 0
                            || (cfg.EinRaidAufheben && (q.Conditions.AvailableForFinish?.Any(c => c.OneSessionOnly == true
                                || c.Counter?.Conditions?.Any(s => s.ResetOnSessionEnd == true) == true) ?? false))
                            || (cfg.KeineWartezeiten && (q.Conditions.AvailableForStart?.Any(c => c.AvailableAfter > 0 || c.Dispersion > 0) ?? false));
            if (!hatEtwas) continue;

            if (cfg.Ausnahmen.Contains(id) || cfg.Ausnahmen.Contains(name))
            {
                ausnahmenGenutzt.Add($"{name} ({id})");
                continue;
            }

            // Invisible helper quests (notDisplayedQuest, e.g. VisitAPI storylines)
            // are story mechanics: their failure is intended (switch branch/state).
            if (cfg.StoryBehalten && Versteckt(q))
            {
                if ((q.Conditions.Fail?.Count ?? 0) > 0)
                {
                    versteckt++;
                    var s0 = jeMod.TryGetValue(herkunft.Von(id), out var v0) ? v0 : jeMod[herkunft.Von(id)] = new Zaehler();
                    s0.Versteckt++;
                }
                continue;
            }

            var z = new Zaehler();
            var teile = new List<string>();

            // --- Fail list ---
            var fail = q.Conditions.Fail;
            if (fail is { Count: > 0 })
            {
                if (cfg.StoryBehalten && failPfad.TryGetValue(id, out var folgen)
                    && fail.Any(c => c.ConditionType != "Quest"))
                {
                    // Failure is a story path of its own here: touch nothing.
                    z.FailPfadQuests++;
                    failPfadGemeldet.Add($"{name} ({id}): failing unlocks {string.Join(", ", folgen.Distinct())} - "
                                         + $"fail conditions ({string.Join(", ", fail.Select(c => c.ConditionType))}) stay.");
                }
                else
                {
                    var entfernt = new List<string>();
                    fail.RemoveAll(c =>
                    {
                        bool zeit = c.ConditionType == "QuestTime";
                        // "Quest" = either/or; "GlobalVariableValue" = storyline variable
                        // (dialogue decision, e.g. VisitAPI).
                        bool verzweigung = c.ConditionType is "Quest" or "GlobalVariableValue";
                        bool weg = (zeit && (cfg.KeineZeitlimits || cfg.KeineFehlschlaege))
                                   || (!zeit && cfg.KeineFehlschlaege && !(verzweigung && cfg.StoryBehalten));
                        if (!weg)
                        {
                            if (verzweigung) z.VerzweigungBehalten++;
                            return false;
                        }
                        if (zeit) z.ZeitEntfernt++; else z.FailEntfernt++;
                        entfernt.Add(Beschreiben(c, Name));
                        return true;
                    });
                    if (entfernt.Count > 0) teile.Add("Fail removed: " + string.Join("; ", entfernt));
                    if (z.VerzweigungBehalten > 0) verzweigungsQuests++;
                }
            }

            // --- One-raid requirement ---
            if (cfg.EinRaidAufheben)
                foreach (var c in q.Conditions.AvailableForFinish ?? new())
                {
                    if (c.OneSessionOnly == true) { c.OneSessionOnly = false; z.EinRaid++; }
                    foreach (var s in c.Counter?.Conditions ?? new())
                        if (s.ResetOnSessionEnd == true) { s.ResetOnSessionEnd = false; z.EinRaid++; }
                }
            if (z.EinRaid > 0) teile.Add($"Single-raid requirement lifted: {z.EinRaid}");

            // --- Waiting times ---
            if (cfg.KeineWartezeiten)
                foreach (var c in q.Conditions.AvailableForStart ?? new())
                    if (c.AvailableAfter > 0 || c.Dispersion > 0)
                    {
                        teile.Add($"Wait time {c.AvailableAfter ?? 0}s (+{c.Dispersion ?? 0}) removed");
                        c.AvailableAfter = 0;
                        c.Dispersion = 0;
                        z.Warte++;
                    }

            bool geaendert = z.FailEntfernt + z.ZeitEntfernt + z.EinRaid + z.Warte > 0;
            if (!geaendert && z.VerzweigungBehalten == 0 && z.FailPfadQuests == 0) continue;

            var s2 = jeMod.TryGetValue(herkunft.Von(id), out var vorh) ? vorh : jeMod[herkunft.Von(id)] = new Zaehler();
            if (geaendert) s2.Quests++;
            s2.FailEntfernt += z.FailEntfernt;
            s2.ZeitEntfernt += z.ZeitEntfernt;
            s2.VerzweigungBehalten += z.VerzweigungBehalten;
            s2.FailPfadQuests += z.FailPfadQuests;
            s2.EinRaid += z.EinRaid;
            s2.Warte += z.Warte;

            if (geaendert)
                details.Add($"  {name} ({id}) [{herkunft.Von(id)}]: {string.Join(" | ", teile)}"
                            + (z.VerzweigungBehalten > 0 ? $" | {z.VerzweigungBehalten} branch(es) kept" : ""));
        }

        // Templates of the dailies/weeklies (no Fail list out of the box).
        int taeglichFail = 0;
        if (cfg.AuchTaeglich && cfg.KeineFehlschlaege)
        {
            var t = vorlagen.RepeatableQuests?.Templates;
            foreach (var rq in new[] { t?.Elimination, t?.Completion, t?.Exploration, t?.Pickup })
            {
                if (rq?.Conditions?.Fail is not { Count: > 0 } f) continue;
                taeglichFail += f.Count;
                f.Clear();
            }
        }

        // --- Log ---
        var summe = new Zaehler();
        foreach (var (mod, z) in jeMod)
        {
            summe.Quests += z.Quests; summe.FailEntfernt += z.FailEntfernt; summe.ZeitEntfernt += z.ZeitEntfernt;
            summe.VerzweigungBehalten += z.VerzweigungBehalten; summe.FailPfadQuests += z.FailPfadQuests;
            summe.EinRaid += z.EinRaid; summe.Warte += z.Warte;
        }

        logger.Success(P + $"{summe.Quests} quest(s) changed: {summe.FailEntfernt} fail condition(s) and "
                       + $"{summe.ZeitEntfernt} time limit(s) removed"
                       + (cfg.EinRaidAufheben ? $", {summe.EinRaid} single-raid requirement(s) lifted" : "")
                       + (cfg.KeineWartezeiten ? $", {summe.Warte} wait time(s) removed" : "")
                       + $". Kept: {summe.VerzweigungBehalten} story branch(es) in {verzweigungsQuests} quest(s), "
                       + $"{summe.FailPfadQuests} quest(s) with a fail path, {versteckt} hidden story helper quest(s).");
        foreach (var (mod, z) in jeMod)
            logger.Info(P + $"  {mod}: {z.Quests} quest(s), {z.FailEntfernt} fail, {z.ZeitEntfernt} time"
                        + (cfg.EinRaidAufheben ? $", {z.EinRaid} single-raid" : "")
                        + (cfg.KeineWartezeiten ? $", {z.Warte} wait time" : "")
                        + $" | kept: {z.VerzweigungBehalten} branch(es), {z.FailPfadQuests} fail path, {z.Versteckt} helper quest(s)");
        if (taeglichFail > 0)
            logger.Info(P + $"  Daily/weekly templates: {taeglichFail} fail condition(s) removed.");
        foreach (var m in failPfadGemeldet)
            logger.Warning(P + "Exception (story): " + m);
        foreach (var a in ausnahmenGenutzt)
            logger.Info(P + "Exception (config): " + a + " - not touched.");
        if (cfg.Ausfuehrlich)
            foreach (var d in details)
                logger.Info(P + d);
        if (cfg.AuchTaeglich && cfg.KeineZeitlimits)
            logger.Info(P + "Daily/weekly: accepted quests survive the rotation.");
    }

    private static string Beschreiben(QuestCondition c, Func<string, string> name)
    {
        switch (c.ConditionType)
        {
            case "Quest":
                return $"Quest({string.Join("/", Ziele(c).Select(name))} Status {string.Join(",", c.Status ?? new())})";
            case "CounterCreator":
                var unter = c.Counter?.Conditions?.Select(s =>
                {
                    string ziel = s.Target is null ? "" : s.Target.IsList ? string.Join(",", s.Target.List ?? new()) : s.Target.Item ?? "";
                    if (s.SavageRole is { Count: > 0 }) ziel += (ziel.Length > 0 ? "," : "") + string.Join(",", s.SavageRole);
                    if (s.Status is { Count: > 0 }) ziel += (ziel.Length > 0 ? "," : "") + string.Join(",", s.Status);
                    return ziel.Length > 0 ? $"{s.ConditionType}:{ziel}" : s.ConditionType;
                }) ?? Enumerable.Empty<string>();
                return $"Counter[{string.Join(" + ", unter)}]";
            default:
                return $"{c.ConditionType}({string.Join(",", Ziele(c))})";
        }
    }
}

/// <summary>
/// Maps a quest ID to the mod whose quest file contains it as
/// a key or _id. Otherwise "SPT-Basis".
/// </summary>
internal sealed class Herkunft
{
    private readonly List<(string Mod, string Text)> _dateien = new();
    private readonly Dictionary<string, string> _cache = new();

    public Herkunft(string modsOrdner)
    {
        try
        {
            foreach (var datei in Directory.EnumerateFiles(modsOrdner, "*.json", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(modsOrdner, datei);
                if (rel.Contains("bundles", StringComparison.OrdinalIgnoreCase)) continue;
                if (!rel.Contains("quest", StringComparison.OrdinalIgnoreCase)) continue;
                var info = new FileInfo(datei);
                if (info.Length > 20_000_000) continue;
                string mod = rel.Split(Path.DirectorySeparatorChar)[0];
                _dateien.Add((mod, File.ReadAllText(datei)));
            }
        }
        catch
        {
            // The mapping is only for the log
        }
    }

    public string Von(string id)
    {
        if (_cache.TryGetValue(id, out var m)) return m;
        var schluessel = new Regex("\"" + Regex.Escape(id) + "\"\\s*:\\s*\\{|\"_id\"\\s*:\\s*\"" + Regex.Escape(id) + "\"");
        var mods = _dateien.Where(d => d.Text.Contains(id) && schluessel.IsMatch(d.Text))
                           .Select(d => d.Mod).Distinct().ToList();
        return _cache[id] = mods.Count == 0 ? "SPT base" : string.Join("+", mods);
    }
}

/// <summary>
/// Dailies/weeklies: at the rotation the server deletes accepted,
/// unfinished quests (RepeatableQuestController.ProcessExpiredQuests;
/// it already keeps finished ones for hand-in on its own). Here the
/// accepted ones are kept too - status and counters stay in the profile.
/// </summary>
public class TaeglicheBehalten : AbstractPatch
{
    public static ISptLogger<AufgabenUmbau>? Logger;
    public static volatile bool Aktiv;

    public TaeglicheBehalten() : base("com.kaan.qol.taegliche") { }

    protected override MethodBase? GetTargetMethod()
        => AccessTools.Method(typeof(RepeatableQuestController), "ProcessExpiredQuests",
                              new[] { typeof(PmcDataRepeatableQuest), typeof(PmcData) });

    [PatchPrefix]
    private static void Prefix(PmcDataRepeatableQuest generatedRepeatables, PmcData pmcData,
                               ref List<RepeatableQuest>? __state)
    {
        __state = null;
        if (!Aktiv) return;
        var aktiv = generatedRepeatables?.ActiveQuests;
        if (aktiv is null || pmcData?.Quests is null) return;

        var behalten = aktiv.Where(r => pmcData.Quests.Any(s => s.QId == r.Id && s.Status == QuestStatusEnum.Started)).ToList();
        if (behalten.Count == 0) return;

        // Remove from the list so that the server does not delete it as expired.
        aktiv.RemoveAll(r => behalten.Contains(r));
        __state = behalten;
    }

    [PatchPostfix]
    private static void Postfix(PmcDataRepeatableQuest generatedRepeatables, ref List<RepeatableQuest>? __state)
    {
        if (__state is null || generatedRepeatables is null) return;
        generatedRepeatables.ActiveQuests ??= new();
        generatedRepeatables.ActiveQuests.InsertRange(0, __state);
        Logger?.Info($"[No Quest Failures] {generatedRepeatables.Name}: {__state.Count} accepted quest(s) "
                     + "kept across the rotation (" + string.Join(", ", __state.Select(r => r.Id.ToString())) + ").");
    }
}
