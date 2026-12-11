using System.Globalization;
using System.Text;
using Audiometer.Domain;

namespace Audiometer.Storage;

/// <summary>
/// Structured CSV from the same saved results the chart draws. One row per ear and Phase 1 preset,
/// with "not_tested" written explicitly. Tagged synthetic; no calibration is implied.
/// </summary>
public static class CsvExporter
{
    public static readonly string[] Header =
    {
        "data_tag", "session_id", "ear", "frequency_hz", "status", "level", "level_unit",
        "presented_ceiling", "route_id", "presentation_id", "committed_utc", "note",
    };

    public static string Export(SessionDocument session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var sb = new StringBuilder();
        sb.Append(string.Join(',', Header)).Append("\r\n");
        foreach (var ear in new[] { Ear.Right, Ear.Left })
        {
            foreach (var hz in FrequencyPresets.Phase1)
            {
                var r = session.GetResult(ear, hz);
                var fields = new[]
                {
                    session.Synthetic ? "SYNTHETIC" : "UNTAGGED",
                    session.SessionId,
                    ear == Ear.Right ? "right" : "left",
                    hz.ToString(CultureInfo.InvariantCulture),
                    r?.Status.Code() ?? ResultStatusExtensions.NotTestedCode,
                    r?.Level?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    session.LevelUnit,
                    r?.PresentedCeiling?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    r?.RouteId ?? string.Empty,
                    r?.PresentationId?.ToString() ?? string.Empty,
                    r?.CommittedUtc.ToString("o", CultureInfo.InvariantCulture) ?? string.Empty,
                    r?.Note ?? string.Empty,
                };
                sb.Append(string.Join(',', fields.Select(Escape))).Append("\r\n");
            }
        }

        return sb.ToString();
    }

    public static string Escape(string value)
    {
        if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0)
        {
            return value;
        }

        return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
