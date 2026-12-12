using System.Text.Json;
using System.Text.Json.Serialization;
using SudokuPilot.Capture;
using SudokuPilot.Gameplay;
using SudokuPilot.Recognition;
using SudokuPilot.Solver;

namespace SudokuPilot;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, WriteIndented = true,
    GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(SolveCommand.BoardFile))]
[JsonSerializable(typeof(SolveCommand.SolveReport))]
[JsonSerializable(typeof(CaptureCommand.CaptureReport))]
[JsonSerializable(typeof(RecognizeCommand.CorrectionFile))]
[JsonSerializable(typeof(RecognizeCommand.RecognitionEndReport))]
[JsonSerializable(typeof(RecognizeCommand.RecognitionReport))]
[JsonSerializable(typeof(DigitReader.DigitTemplate[]))]
[JsonSerializable(typeof(RunCommand.RunReport))]
[JsonSerializable(typeof(RunCommand.DryRunReport))]
[JsonSerializable(typeof(PlayCommand.PlayReport))]
[JsonSerializable(typeof(DailyCommand.DailyReport))]
internal sealed partial class CliJsonContext : JsonSerializerContext
{
    internal static CliJsonContext Wire { get; } = new(new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter<SolveStatus>(JsonNamingPolicy.CamelCase),
            new JsonStringEnumConverter<GameMode>(JsonNamingPolicy.CamelCase),
            new JsonStringEnumConverter<GameEnd>(JsonNamingPolicy.CamelCase),
            new JsonStringEnumConverter<DigitState>(JsonNamingPolicy.CamelCase),
            new JsonStringEnumConverter<ChallengeUnit>(JsonNamingPolicy.CamelCase),
            new JsonStringEnumConverter<ChallengeAvailability>(JsonNamingPolicy.CamelCase)
        }
    });
}
