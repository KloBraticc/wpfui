using System;

namespace Wpf.Ui.Controls;

public sealed class BreadcrumbStep
{
    public BreadcrumbStep(string text, Action open)
    {
        Text = text;
        Open = open;
    }

    public string Text { get; }

    public Action Open { get; }
}
