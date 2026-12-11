using Audiometer.Charting;
using Audiometer.Domain;
using Audiometer.Output;
using Audiometer.Presentation;
using Audiometer.Storage;

namespace Audiometer.Tests;

/// <summary>Spec 4A and 4B in simulation.</summary>
public class WorkflowTests
{
    [Fact]
    public void Startup_and_navigation_stay_silent_and_create_no_marks()
    {
        var (c, adapter, _) = Harness.Create();
        Assert.Equal(TestTarget.Initial, c.Target);
        c.FrequencyHigher();
        c.FrequencyLower();
        c.LevelUpKey();
        c.LevelDownKey();
        c.SelectEar(Ear.Left);
        c.SelectFromChart(Ear.Right, 3000, 33);
        Assert.False(adapter.IsRunning);
        Assert.Empty(c.Session.PresentationEvents);
        Assert.Empty(c.Session.Results);
        Assert.Empty(c.Session.ResultEdits);
        Assert.Equal(6, c.Session.SelectionEvents.Count);
    }

    [Fact]
    public void One_point_per_ear_draws_correct_marks()
    {
        var (c, _, clock) = Harness.Create();
        Harness.GoTo(c, Ear.Right, 1000, 35);
        Harness.Present(c, clock);
        Assert.True(c.CommitThreshold().Ok);

        Harness.GoTo(c, Ear.Left, 4000, 60);
        Harness.Present(c, clock);
        Assert.True(c.CommitThreshold().Ok);

        var right = EarChartModel.Build(c.Session, Ear.Right);
        var left = EarChartModel.Build(c.Session, Ear.Left);
        Assert.Equal(new ChartMark(Ear.Right, 1000, 35, MarkKind.Threshold), Assert.Single(right.Marks));
        Assert.Equal(new ChartMark(Ear.Left, 4000, 60, MarkKind.Threshold), Assert.Single(left.Marks));
    }

    [Fact]
    public void S_does_not_play_a_tone_or_infer_a_threshold_without_a_presentation()
    {
        var (c, adapter, _) = Harness.Create();
        var r = c.CommitThreshold();
        Assert.False(r.Ok);
        Assert.False(adapter.IsRunning);
        Assert.Empty(c.Session.Results);
        Assert.Empty(c.Session.PresentationEvents);
    }

    [Fact]
    public void Moving_the_target_prevents_a_stale_save_even_if_moved_back()
    {
        var (c, _, clock) = Harness.Create();
        Harness.Present(c, clock);
        c.LevelDownKey();
        Assert.False(c.CommitThreshold().Ok);
        Assert.False(c.CommitNoResponse().Ok);
        c.LevelUpKey();
        Assert.Equal(TestTarget.Initial, c.Target);

        // Back on the original target: still refused, because the target moved after the presentation.
        Assert.False(c.CommitThreshold().Ok);
        Assert.False(c.HasFreshValidPresentation);
        Harness.Present(c, clock);
        Assert.True(c.CommitThreshold().Ok);
        Assert.Single(c.Session.Results);
    }

    [Fact]
    public void A_presentation_supports_only_one_commit()
    {
        var (c, _, clock) = Harness.Create();
        Harness.Present(c, clock);
        Assert.True(c.CommitThreshold().Ok);
        Assert.False(c.CommitThreshold().Ok);
        Assert.Single(c.Session.ResultEdits);
    }

    [Fact]
    public void Target_is_locked_while_presenting()
    {
        var (c, _, _) = Harness.Create();
        c.SpaceDown(false);
        Assert.False(c.LevelDownKey().Ok);
        Assert.False(c.FrequencyHigher().Ok);
        Assert.False(c.SelectEar(Ear.Left).Ok);
        Assert.False(c.SelectFromChart(Ear.Left, 500, 10).Ok);
        Assert.Equal(TestTarget.Initial, c.Target);
        Assert.False(c.CommitThreshold().Ok);
        c.SpaceUp();
        Assert.True(c.CommitThreshold().Ok);
    }

    [Fact]
    public void N_draws_unconnected_arrow_at_simulated_presented_ceiling()
    {
        var (c, _, clock) = Harness.Create();
        Harness.GoTo(c, Ear.Right, 4000, 40);
        Harness.Present(c, clock);
        c.CommitThreshold();

        var ceiling = SimulatedCeilings.Default[6000];
        Harness.GoTo(c, Ear.Right, 6000, ceiling);
        Harness.Present(c, clock);
        Assert.True(c.CommitNoResponse().Ok);

        Harness.GoTo(c, Ear.Right, 8000, 50);
        Harness.Present(c, clock);
        c.CommitThreshold();

        var r = c.Session.GetResult(Ear.Right, 6000)!;
        Assert.Equal(ResultStatus.NoResponse, r.Status);
        Assert.Equal(ceiling, r.PresentedCeiling);

        var model = EarChartModel.Build(c.Session, Ear.Right);
        Assert.Contains(new ChartMark(Ear.Right, 6000, ceiling, MarkKind.NoResponse), model.Marks);
        Assert.DoesNotContain(model.Segments, s => s.FromHz == 6000 || s.ToHz == 6000);
        Assert.Empty(model.Segments); // 4k and 8k are not joined across the no-response point
        Assert.NotEqual(LevelScale.ChartBottom, ceiling);
    }

    [Fact]
    public void N_below_the_ceiling_is_refused_and_incomplete_is_recorded_separately()
    {
        var (c, _, clock) = Harness.Create();
        Harness.GoTo(c, Ear.Left, 2000, 90);
        Harness.Present(c, clock);
        var n = c.CommitNoResponse();
        Assert.False(n.Ok);
        Assert.Contains("ceiling", n.Message, StringComparison.Ordinal);
        Assert.True(c.MarkIncomplete().Ok);
        var r = c.Session.GetResult(Ear.Left, 2000)!;
        Assert.Equal(ResultStatus.Incomplete, r.Status);
        Assert.Empty(EarChartModel.Build(c.Session, Ear.Left).Marks);
    }

    [Fact]
    public void Blocked_or_untested_is_never_no_response()
    {
        var (c, _, clock) = Harness.Create();
        Harness.GoTo(c, Ear.Right, 125, 75); // above simulated 125 Hz ceiling of 70
        Harness.Present(c, clock);
        Assert.Equal(PresentationOutcome.Blocked, c.Session.PresentationEvents.Single().Outcome);
        Assert.False(c.CommitNoResponse().Ok);
        Assert.False(c.CommitThreshold().Ok);
        Assert.True(c.MarkUnavailable().Ok);
        Assert.Equal(ResultStatus.Unavailable, c.Session.GetResult(Ear.Right, 125)!.Status);

        // Untested frequency has no result at all and the CSV says not_tested.
        Assert.Null(c.Session.GetResult(Ear.Right, 250));
        Assert.Contains("SYNTHETIC," + c.Session.SessionId + ",right,250,not_tested,", CsvExporter.Export(c.Session), StringComparison.Ordinal);
        Assert.Empty(EarChartModel.Build(c.Session, Ear.Right).Marks);
    }

    [Fact]
    public void Output_fault_is_not_no_response_and_can_be_marked_unavailable()
    {
        var (c, adapter, _) = Harness.Create();
        Harness.GoTo(c, Ear.Left, 8000, SimulatedCeilings.Default[8000]);
        c.SpaceDown(false);
        adapter.InjectFault(OutputFaultKind.OutputLost, "Simulated unplug");
        c.SpaceUp();
        Assert.False(c.CommitNoResponse().Ok);
        Assert.True(c.MarkUnavailable().Ok);
    }

    [Fact]
    public void Mark_unavailable_is_refused_after_a_valid_presentation()
    {
        var (c, _, clock) = Harness.Create();
        Harness.Present(c, clock);
        Assert.False(c.MarkUnavailable().Ok);
    }

    [Fact]
    public void Replace_then_undo_restores_previous_record_without_audio()
    {
        var (c, adapter, clock) = Harness.Create();
        Harness.GoTo(c, Ear.Right, 1000, 40);
        Harness.Present(c, clock);
        c.CommitThreshold();
        var original = c.Session.GetResult(Ear.Right, 1000);

        Harness.GoTo(c, Ear.Right, 1000, 30);
        Harness.Present(c, clock);
        var replace = c.CommitThreshold();
        Assert.Contains("replaced threshold 40", replace.Message, StringComparison.Ordinal);
        Assert.Equal(30, c.Session.GetResult(Ear.Right, 1000)!.Level);

        var presentationsBefore = c.Session.PresentationEvents.Count;
        Assert.True(c.Undo().Ok);
        Assert.Equal(original, c.Session.GetResult(Ear.Right, 1000));
        Assert.Equal(presentationsBefore, c.Session.PresentationEvents.Count);
        Assert.False(adapter.IsRunning);

        Assert.True(c.Undo().Ok);
        Assert.Null(c.Session.GetResult(Ear.Right, 1000));
        Assert.False(c.Undo().Ok);

        // Full audit trail retained: two commits and two undos.
        Assert.Equal(4, c.Session.ResultEdits.Count);
    }

    [Fact]
    public void M_is_reserved_with_no_effect()
    {
        var (c, adapter, _) = Harness.Create();
        Assert.False(c.Reserved().Ok);
        Assert.False(adapter.IsRunning);
        Assert.Empty(c.Session.Results);
    }

    [Fact]
    public void Save_and_reopen_preserves_session_undo_and_chart()
    {
        var (c, _, clock) = Harness.Create();
        Harness.GoTo(c, Ear.Right, 500, 20);
        Harness.Present(c, clock);
        c.CommitThreshold();
        Harness.GoTo(c, Ear.Right, 500, 25);
        Harness.Present(c, clock);
        c.CommitThreshold();

        var path = Path.Combine(Path.GetTempPath(), $"aud-{Guid.NewGuid():N}{SessionStore.FileExtension}");
        try
        {
            SessionStore.Save(c.Session, path);
            var reopened = SessionStore.Load(path);
            Assert.Equal(c.Session.SessionId, reopened.SessionId);
            Assert.True(reopened.Synthetic);
            Assert.Equal(CsvExporter.Export(c.Session), CsvExporter.Export(reopened));
            Assert.Equal(EarChartModel.Build(c.Session, Ear.Right).Marks, EarChartModel.Build(reopened, Ear.Right).Marks);
            Assert.Equal(c.Session.PresentationEvents.Count, reopened.PresentationEvents.Count);

            // Undo still works after reopening and restores the replaced value.
            var c2 = new AudiometerController(new SimulationOutputAdapter(), clock, reopened);
            Assert.True(c2.Undo().Ok);
            Assert.Equal(20, reopened.GetResult(Ear.Right, 500)!.Level);

            // Reopening does not carry over a presentation: a new one is required before committing.
            c2.SelectFromChart(Ear.Right, 500, 25);
            Assert.False(c2.CommitThreshold().Ok);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Store_rejects_untagged_sessions()
    {
        var json = SessionStore.Serialize(new SessionDocument { Synthetic = false });
        Assert.Throws<InvalidDataException>(() => SessionStore.Deserialize(json));
    }
}
