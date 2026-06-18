using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MagneticDrive.Controls;

public static partial class IntegerTextBoxBehavior
{
    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(IntegerTextBoxBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox textBox)
            return;

        if ((bool)e.NewValue)
        {
            textBox.PreviewTextInput += OnPreviewTextInput;
            DataObject.AddPastingHandler(textBox, OnPaste);
        }
        else
        {
            textBox.PreviewTextInput -= OnPreviewTextInput;
            DataObject.RemovePastingHandler(textBox, OnPaste);
        }
    }

    private static void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox textBox)
            return;

        e.Handled = !IsValidCandidate(textBox, e.Text);
    }

    private static void OnPaste(object sender, DataObjectPastingEventArgs e)
    {
        if (sender is not TextBox textBox || !e.DataObject.GetDataPresent(DataFormats.Text))
        {
            e.CancelCommand();
            return;
        }

        var text = e.DataObject.GetData(DataFormats.Text)?.ToString() ?? "";
        if (!IsValidCandidate(textBox, text))
            e.CancelCommand();
    }

    private static bool IsValidCandidate(TextBox textBox, string input)
    {
        var current = textBox.Text ?? "";
        var start = Math.Min(textBox.SelectionStart, current.Length);
        var length = Math.Min(textBox.SelectionLength, current.Length - start);
        var candidate = current.Remove(start, length).Insert(start, input);

        return candidate.Length == 0 || DecimalPattern().IsMatch(candidate);
    }

    [GeneratedRegex("^-?(\\d+\\.?\\d*|\\.\\d*)?$")]
    private static partial Regex DecimalPattern();
}
