using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Drawing;
using System.Text.Json;
using SudokuPilot.Capture;
using SudokuPilot.Recognition;

namespace SudokuPilot.Gameplay;

internal static class DailyCommand
{
    private const string Usage = "Usage: SudokuPilot daily --all-unfinished [--dry-run]" + GameTimeouts.Usage;
    private static readonly GameMode[] Modes = [GameMode.Classic, GameMode.Irregular, GameMode.IceBreaker];

    internal sealed record Result(DateOnly Date, GameMode Mode, string? Difficulty, string Status,
        int Entries = 0, int InputAttempts = 0, string? Reason = null);

    public static int Run(string[] args, TextWriter output, TextWriter messages, CancellationToken token, ILogger? logger)
    {
        if (args is ["--help" or "-h"])
        {
            output.WriteLine(Usage);
            output.WriteLine("Start at the main menu, Daily Challenges overview, or Calendar. F8 pauses or resumes, Esc stops.");
            return 0;
        }

        var timer = Stopwatch.StartNew();
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        var first = new DateOnly(today.Year, today.Month, 1);
        DateOnly[] dates = Enumerable.Range(0, DateTime.DaysInMonth(today.Year, today.Month)).Select(first.AddDays).ToArray();
        HashSet<DateOnly> scanned = [];
        List<Result> results = [];
        CalendarDay[]? overview = null;
        try
        {
            var options = new CliOptions(args, [GameTimeouts.Option], ["--all-unfinished", "--dry-run"]);
            GameTimeouts timeouts = GameTimeouts.Parse(options);
            if (!options.Has("--all-unfinished")) throw new ArgumentException("--all-unfinished is required.");

            var desktop = new WindowsDesktop();
            WindowPosition position = desktop.WaitForGame(timeouts.Foreground, token);
            var text = new GameTextReader();
            if (options.Has("--dry-run"))
            {
                var reader = new GameNavigator(desktop, position.Handle, text, null, timeouts, token);
                GameScreen screen = reader.Read();
                overview = ChallengeCalendar.ReadDays(screen, today);
                bool entry = overview is not null || ChallengeCalendar.CalendarTab(screen) is not null
                    || ClosingNotice(screen) is not null || WelcomeNotice(screen) is not null
                    || screen.MainMenuTarget("Daily Challenges") is not null;
                var visible = dates.Take(today.Day).Select(date => (Date: date, Cards: ChallengeCalendar.ReadCards(screen, date, today)))
                    .FirstOrDefault(day => day.Cards is not null);
                if (visible.Cards is { } cards)
                {
                    foreach (ChallengeCard card in cards)
                        results.Add(new(visible.Date, card.Mode, card.Difficulty, card.Availability.ToString().ToLowerInvariant()));
                    if (cards.All(card => card.Availability != ChallengeAvailability.Unknown)) scanned.Add(visible.Date);
                }
                return Finish("dryRun", entry ? null : "Open the main menu or the Daily Challenges calendar.", entry ? 0 : 2);
            }

            messages.WriteLine("F8 pauses or resumes the batch, Esc stops.");
            using var control = new RunControl(messages, token);
            var navigation = new GameNavigator(desktop, position.Handle, text, control, timeouts, token);
            GameScreen screenAtStart = navigation.Read();
            if (screenAtStart.MainMenuTarget("Daily Challenges") is not null)
                screenAtStart = navigation.Click(s => s.MainMenuTarget("Daily Challenges"),
                    s => HasDailyTabs(s) || ClosingNotice(s) is not null || WelcomeNotice(s) is not null, "opening Daily Challenges");
            if (ClosingNotice(screenAtStart) is not null)
                screenAtStart = navigation.Click(ClosingNotice, s => HasDailyTabs(s) || WelcomeNotice(s) is not null,
                    "dismissing the previous month's notice");
            if (WelcomeNotice(screenAtStart) is not null)
                navigation.Click(WelcomeNotice, HasDailyTabs, "dismissing the new month's notice");
            overview = ShowCalendar();

            foreach (CalendarDay day in overview)
            {
                EnsureSameDate();
                switch (day.Availability)
                {
                    case ChallengeAvailability.Completed:
                        foreach (GameMode mode in Modes) results.Add(new(day.Date, mode, null, "alreadyComplete"));
                        break;
                    case ChallengeAvailability.Unavailable:
                        foreach (GameMode mode in Modes) results.Add(new(day.Date, mode, null, "unavailable"));
                        break;
                    case ChallengeAvailability.Pending:
                        PlayDate(day.Date);
                        break;
                    default:
                        throw new InvalidOperationException($"The calendar state of {day.Date:yyyy-MM-dd} could not be confirmed.");
                }
                scanned.Add(day.Date);
            }

            CalendarDay[] final = ShowCalendar();
            int remaining = final.Count(day => day.Availability is ChallengeAvailability.Pending or ChallengeAvailability.Unknown);
            bool failed = results.Any(result => result.Status == "failed");
            return remaining == 0 && !failed ? Finish("complete", null, 0)
                : Finish("stopped", $"{remaining} date(s) still have unfinished or unverified challenges.", 1);

            void PlayDate(DateOnly date)
            {
                ChallengeCard[] cards = OpenDate(date);
                foreach (GameMode mode in Modes)
                {
                    EnsureSameDate();
                    ChallengeCard card = cards.Single(card => card.Mode == mode);
                    if (card.Availability is ChallengeAvailability.Completed or ChallengeAvailability.Unavailable)
                    {
                        results.Add(new(date, mode, card.Difficulty,
                            card.Availability == ChallengeAvailability.Completed ? "alreadyComplete" : "unavailable"));
                        continue;
                    }
                    if (card.Availability != ChallengeAvailability.Pending || card.Difficulty is null)
                        throw new InvalidOperationException($"Could not confirm the {mode} challenge on {date:yyyy-MM-dd}.");

                    string difficulty = card.Difficulty;
                    navigation.Click(s => CardFor(s, date, mode) is { Availability: ChallengeAvailability.Pending } current
                            && current.Difficulty == difficulty ? current.Target : null,
                        s => s.HasBoardTitle(mode, difficulty, true), $"opening {date:yyyy-MM-dd} {mode}");
                    logger?.LogInformation("Playing daily challenge {Date:yyyy-MM-dd}, {Mode} {Difficulty}.", date, mode, difficulty);
                    SingleGameResult game = navigation.Play(new GameTarget(mode, difficulty, true), logger);
                    if (game.End is not (GameEnd.Complete or GameEnd.Failed))
                    {
                        results.Add(new(date, mode, difficulty, "stopped", game.Entries, game.InputAttempts, game.Reason));
                        token.ThrowIfCancellationRequested();
                        throw new InvalidOperationException(game.Reason ?? "The challenge outcome was not confirmed.");
                    }

                    string status = game.End == GameEnd.Failed ? "failed" : "winUnverified";
                    int resultIndex = results.Count;
                    results.Add(new(date, mode, difficulty, status, game.Entries, game.InputAttempts, game.Reason));
                    navigation.WaitFor(s => s.Done(game.End, true) is not null, "waiting for the challenge results");
                    navigation.Click(s => s.Done(game.End, true), HasDailyTabs, "returning from the challenge");
                    // The next date can be visible while the completion animation still owns the input.
                    control.Wait(850);
                    CalendarDay readback = ShowCalendar().Single(item => item.Date == date);

                    if (readback.Availability == ChallengeAvailability.Completed)
                        cards = cards.Select(item => item with { Availability = ChallengeAvailability.Completed }).ToArray();
                    else
                    {
                        cards = OpenDate(date);
                        if (game.End == GameEnd.Complete)
                        {
                            GameScreen confirmation = navigation.WaitFor(
                                s => CardFor(s, date, mode)?.Availability == ChallengeAvailability.Completed,
                                $"verifying the completion mark on {date:yyyy-MM-dd}");
                            cards = ChallengeCalendar.ReadCards(confirmation, date, today)!;
                        }
                    }

                    if (game.End == GameEnd.Complete)
                    {
                        results[resultIndex] = results[resultIndex] with { Status = "completed" };
                        logger?.LogInformation("Confirmed daily challenge {Date:yyyy-MM-dd}, {Mode}.", date, mode);
                    }
                }
                ShowCalendar();
            }

            ChallengeCard? CardFor(GameScreen screen, DateOnly date, GameMode mode)
            {
                EnsureSameDate();
                return ChallengeCalendar.ReadCards(screen, date, today)?.Single(card => card.Mode == mode);
            }

            CalendarDay[]? ReadDays(GameScreen screen)
            {
                EnsureSameDate();
                return ChallengeCalendar.ReadDays(screen, today);
            }

            ChallengeCard[] OpenDate(DateOnly date)
            {
                EnsureSameDate();
                GameScreen details = navigation.Click(
                    s => ReadDays(s)?.Single(day => day.Date == date) is
                        { Availability: ChallengeAvailability.Pending or ChallengeAvailability.Completed } item ? item.Target : null,
                    s => ChallengeCalendar.ReadCards(s, date, today) is not null, $"opening calendar date {date:yyyy-MM-dd}");
                return ChallengeCalendar.ReadCards(details, date, today)!;
            }

            CalendarDay[] ShowCalendar()
            {
                EnsureSameDate();
                GameScreen screen = navigation.Read();
                if (ReadDays(screen) is { } visibleDays) return visibleDays;
                screen = navigation.Click(ChallengeCalendar.CalendarTab,
                    s => ReadDays(s) is not null, "opening the calendar", retryTab: true);
                return ReadDays(screen)!;
            }

            bool HasDailyTabs(GameScreen screen)
                => ClosingNotice(screen) is null && WelcomeNotice(screen) is null
                    && (ChallengeCalendar.CalendarTab(screen) is not null || ReadDays(screen) is not null);

            void EnsureSameDate()
            {
                if (DateOnly.FromDateTime(DateTime.Now) != today)
                    throw new InvalidOperationException("The local date changed during the calendar batch. Start a new scan.");
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return Finish("stopped", "Canceled.", 130);
        }
        catch (Exception exception) when (SingleGame.IsRunError(exception))
        {
            messages.WriteLine(exception.Message);
            return Finish("stopped", exception.Message, results.Count == 0 ? 2 : 1);
        }

        int Finish(string status, string? reason, int exitCode)
        {
            var report = new DailyReport(status, first.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture),
                results.Count(result => result.Status == "completed"),
                results.Count(result => result.Status == "alreadyComplete"),
                results.Count(result => result.Status == "failed"),
                results.Count(result => result.Status == "unavailable"),
                results.Sum(result => result.Entries), results.Sum(result => result.InputAttempts), results,
                status == "dryRun" ? overview?.Select(day => new CalendarEntry(day.Date, day.Availability)).ToArray() : null,
                dates.Where(date => !scanned.Contains(date)).ToArray(), reason, timer.Elapsed.TotalMilliseconds);
            output.WriteLine(JsonSerializer.Serialize(report, CliJsonContext.Wire.DailyReport));
            return exitCode;
        }
    }

    internal sealed record CalendarEntry(DateOnly Date, ChallengeAvailability Availability);
    internal sealed record DailyReport(string Status, string Month, int Completed, int AlreadyComplete, int Failed,
        int Unavailable, int Entries, int InputAttempts, IReadOnlyList<Result> Results, CalendarEntry[]? Calendar,
        DateOnly[] Unscanned, string? Reason, double ElapsedMilliseconds);

    private static Rectangle? ClosingNotice(GameScreen screen) => ChallengeCalendar.MonthNotice(screen, welcome: false);
    private static Rectangle? WelcomeNotice(GameScreen screen) => ChallengeCalendar.MonthNotice(screen, welcome: true);
}
