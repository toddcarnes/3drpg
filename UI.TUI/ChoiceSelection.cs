// <copyright file="ChoiceSelection.cs" company="toddcarnes">
// Copyright c 2026
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Globalization;
using System.Text;

/// <summary>
/// Keyboard selection state for numbered terminal choice lists, supporting arrow navigation and numeric entry.
/// </summary>
internal sealed class ChoiceSelection
{
    private readonly int count;
    private readonly StringBuilder digits = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ChoiceSelection"/> class.
    /// </summary>
    /// <param name="count">Number of selectable choices.</param>
    public ChoiceSelection(int count)
    {
        if (count <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Choice count must be positive.");
        }

        this.count = count;
    }

    /// <summary>Gets the currently highlighted zero-based choice index.</summary>
    public int SelectedIndex { get; private set; }

    /// <summary>Gets the currently typed numeric buffer.</summary>
    public string DigitBuffer => this.digits.ToString();

    /// <summary>Moves the highlight down one choice, wrapping at the end.</summary>
    public void MoveNext()
    {
        this.digits.Clear();
        this.SelectedIndex = (this.SelectedIndex + 1) % this.count;
    }

    /// <summary>Moves the highlight up one choice, wrapping at the start.</summary>
    public void MovePrevious()
    {
        this.digits.Clear();
        this.SelectedIndex = (this.SelectedIndex + this.count - 1) % this.count;
    }

    /// <summary>Moves the highlight to the first choice.</summary>
    public void MoveFirst()
    {
        this.digits.Clear();
        this.SelectedIndex = 0;
    }

    /// <summary>Moves the highlight to the last choice.</summary>
    public void MoveLast()
    {
        this.digits.Clear();
        this.SelectedIndex = this.count - 1;
    }

    /// <summary>Appends a typed digit when it still forms a valid one-based choice number.</summary>
    /// <param name="digit">Typed character.</param>
    public void AppendDigit(char digit)
    {
        if (digit is < '0' or > '9')
        {
            return;
        }

        var candidate = this.digits.ToString() + digit;
        if (!int.TryParse(candidate, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ||
            number < 1 ||
            number > this.count)
        {
            return;
        }

        this.digits.Clear();
        this.digits.Append(candidate);
        this.SelectedIndex = number - 1;
    }

    /// <summary>Removes the last typed digit and updates the highlight to the remaining valid prefix.</summary>
    public void Backspace()
    {
        if (this.digits.Length == 0)
        {
            return;
        }

        this.digits.Length--;
        if (this.digits.Length == 0)
        {
            return;
        }

        if (int.TryParse(this.digits.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) &&
            number >= 1 &&
            number <= this.count)
        {
            this.SelectedIndex = number - 1;
        }
    }
}
