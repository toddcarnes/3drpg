namespace Engine.Integration.Tests;

using UI.TUI;
using Xunit;

public sealed class ChoiceSelectionTests
{
    [Fact]
    public void ArrowNavigationWrapsAroundChoiceList()
    {
        var selection = new ChoiceSelection(12);
        Assert.Equal(0, selection.SelectedIndex);
        selection.MovePrevious();
        Assert.Equal(11, selection.SelectedIndex);
        selection.MoveNext();
        Assert.Equal(0, selection.SelectedIndex);
        selection.MoveLast();
        Assert.Equal(11, selection.SelectedIndex);
        selection.MoveFirst();
        Assert.Equal(0, selection.SelectedIndex);
    }

    [Fact]
    public void NumericEntrySelectsAndSupportsMultiDigitChoices()
    {
        var selection = new ChoiceSelection(12);
        selection.AppendDigit('9');
        Assert.Equal(8, selection.SelectedIndex);
        Assert.Equal("9", selection.DigitBuffer);

        selection.AppendDigit('9');
        Assert.Equal(8, selection.SelectedIndex);
        Assert.Equal("9", selection.DigitBuffer);

        selection.MoveFirst();
        selection.AppendDigit('1');
        selection.AppendDigit('2');
        Assert.Equal(11, selection.SelectedIndex);
        Assert.Equal("12", selection.DigitBuffer);

        selection.Backspace();
        Assert.Equal(0, selection.SelectedIndex);
        Assert.Equal("1", selection.DigitBuffer);
    }

    [Fact]
    public void InvalidDigitsAndArrowMovementResetTypedBuffer()
    {
        var selection = new ChoiceSelection(5);
        selection.AppendDigit('0');
        selection.AppendDigit('7');
        Assert.Equal(0, selection.SelectedIndex);
        Assert.Equal(string.Empty, selection.DigitBuffer);

        selection.AppendDigit('4');
        Assert.Equal(3, selection.SelectedIndex);
        selection.MoveNext();
        Assert.Equal(4, selection.SelectedIndex);
        Assert.Equal(string.Empty, selection.DigitBuffer);
    }
}
