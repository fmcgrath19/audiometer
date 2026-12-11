using Audiometer.Domain;

namespace Audiometer.Storage;

/// <summary>Current recorded result for one ear/frequency.</summary>
public sealed record ResultEntry
{
    public required Ear Ear { get; init; }
    public required int FrequencyHz { get; init; }
    public required ResultStatus Status { get; init; }

    /// <summary>Threshold level, or the actual presented ceiling for no response, or the last presented level for incomplete.</summary>
    public int? Level { get; init; }

    public string LevelUnit { get; init; } = LevelScale.UnitCode;

    /// <summary>Ceiling actually presented (no response) or the simulated ceiling at the time (incomplete).</summary>
    public int? PresentedCeiling { get; init; }

    /// <summary>Presentation this result rests on.</summary>
    public Guid? PresentationId { get; init; }

    public required string RouteId { get; init; }
    public required DateTimeOffset CommittedUtc { get; init; }
    public string? Note { get; init; }
    public bool Synthetic { get; init; } = true;
}

public enum EditKind
{
    Commit,
    Undo,
}

/// <summary>Audit record of a result change. Keeps the previous value so undo can restore it.</summary>
public sealed record ResultEdit
{
    public required Guid Id { get; init; }
    public required EditKind Kind { get; init; }
    public required DateTimeOffset Utc { get; init; }
    public required Ear Ear { get; init; }
    public required int FrequencyHz { get; init; }

    /// <summary>Value after this edit (null means not tested).</summary>
    public ResultEntry? NewValue { get; init; }

    /// <summary>Value before this edit (null means not tested).</summary>
    public ResultEntry? PreviousValue { get; init; }

    /// <summary>For Undo edits: the commit that was reversed.</summary>
    public Guid? UndoesEditId { get; init; }

    /// <summary>For Commit edits: set when later undone.</summary>
    public bool Undone { get; set; }
}

/// <summary>Operator target change. Never plays audio or commits a point.</summary>
public sealed record SelectionEvent(DateTimeOffset Utc, Ear Ear, int FrequencyHz, int Level, string Source);

/// <summary>One test session = one JSON file. All data in this prototype is synthetic.</summary>
public sealed class SessionDocument
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Always true in this prototype.</summary>
    public bool Synthetic { get; set; } = true;

    public string DataNotice { get; set; } = "SYNTHETIC DATA. Engineering prototype, not for patient use. Levels are on a provisional unverified scale, not dB HL or dB SPL.";

    /// <summary>Synthetic identifier only, never a patient name.</summary>
    public string SessionId { get; set; } = NewSyntheticId();

    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public string AppVersion { get; set; } = "0.1.0";
    public string OutputMode { get; set; } = "Simulation — no audio";
    public string RouteId { get; set; } = "SIMULATION-NO-AUDIO";
    public string LevelUnit { get; set; } = LevelScale.UnitCode;

    /// <summary>Simulated per-frequency ceilings used in this session.</summary>
    public Dictionary<int, int> SimulatedCeilings { get; set; } = new();

    public List<SelectionEvent> SelectionEvents { get; set; } = new();
    public List<PresentationRecord> PresentationEvents { get; set; } = new();
    public List<ResultEdit> ResultEdits { get; set; } = new();
    public List<ResultEntry> Results { get; set; } = new();

    public static string NewSyntheticId() => "SYN-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    public ResultEntry? GetResult(Ear ear, int frequencyHz) =>
        Results.FirstOrDefault(r => r.Ear == ear && r.FrequencyHz == frequencyHz);

    /// <summary>Commit or replace the result for one ear/frequency, keeping the previous value for undo.</summary>
    public ResultEdit Commit(ResultEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!FrequencyPresets.IsPhase1Preset(entry.FrequencyHz))
        {
            throw new ArgumentException("Result frequency is not an exact Phase 1 preset.", nameof(entry));
        }

        var previous = GetResult(entry.Ear, entry.FrequencyHz);
        SetResult(entry.Ear, entry.FrequencyHz, entry);
        var edit = new ResultEdit
        {
            Id = Guid.NewGuid(),
            Kind = EditKind.Commit,
            Utc = entry.CommittedUtc,
            Ear = entry.Ear,
            FrequencyHz = entry.FrequencyHz,
            NewValue = entry,
            PreviousValue = previous,
        };
        ResultEdits.Add(edit);
        return edit;
    }

    public bool CanUndo => ResultEdits.Any(e => e.Kind == EditKind.Commit && !e.Undone);

    /// <summary>Reverse the most recent not-yet-undone commit, restoring the replaced record if any.</summary>
    public ResultEdit? Undo(DateTimeOffset utc)
    {
        var last = ResultEdits.LastOrDefault(e => e.Kind == EditKind.Commit && !e.Undone);
        if (last is null)
        {
            return null;
        }

        var current = GetResult(last.Ear, last.FrequencyHz);
        SetResult(last.Ear, last.FrequencyHz, last.PreviousValue);
        last.Undone = true;
        var undo = new ResultEdit
        {
            Id = Guid.NewGuid(),
            Kind = EditKind.Undo,
            Utc = utc,
            Ear = last.Ear,
            FrequencyHz = last.FrequencyHz,
            NewValue = last.PreviousValue,
            PreviousValue = current,
            UndoesEditId = last.Id,
        };
        ResultEdits.Add(undo);
        return undo;
    }

    private void SetResult(Ear ear, int frequencyHz, ResultEntry? value)
    {
        Results.RemoveAll(r => r.Ear == ear && r.FrequencyHz == frequencyHz);
        if (value is not null)
        {
            Results.Add(value);
        }

        Results.Sort((a, b) => a.Ear != b.Ear ? a.Ear.CompareTo(b.Ear) : a.FrequencyHz.CompareTo(b.FrequencyHz));
    }
}
