using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using SudokuPilot.Capture;
using SudokuPilot.Recognition;

namespace SudokuPilot.Gameplay;

internal static class PlayCommand
{
    private const string Usage = "Usage: SudokuPilot play --mode classic|irregular --difficulty DIFFICULTY --count N [--dry-run]"
        + GameTimeouts.Usage;

    public static int Run(string[] args, TextWriter output, TextWriter messages, CancellationToken token, ILogger? logger)
    {
        if (args is ["--help" or "-h"])
        {
            output.WriteLine(Usage);
            output.WriteLine("Start at the Microsoft Sudoku main menu. F8 pauses or resumes, Esc stops.");
            return 0;
        }

        var timer = Stopwatch.StartNew();
        GameMode mode = GameMode.Unknown;
        string? difficulty = null;
        int count = 0;
        List<SingleGameResult> games = [];
        try
        {
            var options = new CliOptions(args, ["--mode", "--difficulty", "--count", GameTimeouts.Option], ["--dry-run"]);
            GameTimeouts timeouts = GameTimeouts.Parse(options);
            mode = BoardReader.ParseMode(options.Value("--mode"));
            if (mode is not (GameMode.Classic or GameMode.Irregular))
                throw new ArgumentException("--mode must be classic or irregular.");
            difficulty = GameScreen.Difficulties.SingleOrDefault(name =>
                name.Equals(options.Value("--difficulty"), StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException($"--difficulty must be one of {string.Join(", ", GameScreen.Difficulties)}.");
            if (!int.TryParse(options.Value("--count"), NumberStyles.None, CultureInfo.InvariantCulture, out count) || count < 1)
                throw new ArgumentException("--count must be a positive integer.");

            var desktop = new WindowsDesktop();
            WindowPosition position = desktop.WaitForGame(timeouts.Foreground, token);
            var text = new GameTextReader();
            string label = mode.ToString();
            if (options.Has("--dry-run"))
            {
                var reader = new GameNavigator(desktop, position.Handle, text, null, timeouts, token);
                GameScreen screen = reader.Read();
                bool menu = screen.MainMenuTarget(label) is not null;
                return Finish("dryRun", menu ? null : "Open the Microsoft Sudoku main menu before starting.",
                    menu ? 0 : 2, menu ? [$"Open {label}, select {difficulty}, and verify {count} wins."] : []);
            }

            messages.WriteLine("F8 pauses or resumes the batch, Esc stops.");
            using var control = new RunControl(messages, token);
            var navigation = new GameNavigator(desktop, position.Handle, text, control, timeouts, token);
            var target = new GameTarget(mode, difficulty, false);
            string? reason = PlayRounds(count, games, PlayRound, ReturnToMenu);
            return reason is null ? Finish("complete", null, 0)
                : Finish("stopped", reason, games[^1].ExitCode == 130 ? 130 : 1);

            SingleGameResult PlayRound()
            {
                navigation.Click(s => s.MainMenuTarget(label), s => s.DifficultyTarget(mode, difficulty) is not null,
                    $"opening {mode} difficulty selection");
                navigation.Click(s => s.DifficultyTarget(mode, difficulty),
                    s => s.HasBoardTitle(mode, difficulty, false), $"starting {mode} {difficulty}");
                logger?.LogInformation("Playing {Mode} {Difficulty}, game {Game} of {Count}.", mode, difficulty, games.Count + 1, count);
                return navigation.Play(target, logger);
            }

            void ReturnToMenu()
            {
                navigation.WaitFor(s => s.Done(GameEnd.Complete, false) is not null, "waiting for the ordinary results");
                navigation.Click(s => s.Done(GameEnd.Complete, false), s => s.MainMenuTarget(label) is not null,
                    "returning to the main menu");
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return Finish("stopped", "Canceled.", 130);
        }
        catch (Exception exception) when (SingleGame.IsRunError(exception))
        {
            messages.WriteLine(exception.Message);
            return Finish("stopped", exception.Message, games.Count == 0 ? 2 : 1);
        }

        int Finish(string status, string? reason, int exitCode, string[]? actions = null)
        {
            var report = new PlayReport(status, mode, difficulty, count,
                games.Count(result => result.End == GameEnd.Complete),
                games.Sum(result => result.Entries), games.Sum(result => result.InputAttempts),
                games.Select(game => new RoundReport(game.End, game.Entries, game.InputAttempts, game.Reason)).ToArray(),
                actions, reason, timer.Elapsed.TotalMilliseconds);
            output.WriteLine(JsonSerializer.Serialize(report, CliJsonContext.Wire.PlayReport));
            return exitCode;
        }
    }

    internal sealed record RoundReport(GameEnd End, int Entries, int InputAttempts, string? Reason);
    internal sealed record PlayReport(string Status, GameMode Mode, string? Difficulty, int RequestedGames, int CompletedGames,
        int Entries, int InputAttempts, RoundReport[] Games, string[]? Actions, string? Reason, double ElapsedMilliseconds);

    internal static string? PlayRounds(int count, List<SingleGameResult> games, Func<SingleGameResult> play, Action returnToMenu)
    {
        while (games.Count < count)
        {
            SingleGameResult result = play();
            games.Add(result);
            if (result.End != GameEnd.Complete) return result.Reason ?? "The ordinary game did not report a win.";
            if (games.Count < count) returnToMenu();
        }
        return null;
    }
}
