using WinHud.Experiments.Assistant.Probes;

namespace WinHud.Experiments.Assistant.Tests;

public class NoteLinesTests
{
    [Fact]
    public void A_note_goes_before_the_verdict()
    {
        Assert.Equal(
            "experiment: x\na: 1\nremote: no\nverdict: PASS\n",
            NoteLines.Insert("experiment: x\na: 1\nverdict: PASS\n", "remote", "no"));
    }

    [Fact]
    public void Without_a_verdict_the_note_is_appended()
    {
        Assert.Equal("experiment: x\nremote: yes\n", NoteLines.Insert("experiment: x\n", "remote", "yes"));
    }

    [Fact]
    public void The_note_command_rejects_unknown_keys()
    {
        Assert.Equal(Commands.UsageError, Commands.Run(new[] { "note", "--key", "game", "--value", "yes", "--out", "x.txt" }, TextWriter.Null));
    }
}
