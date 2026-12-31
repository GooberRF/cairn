using System;
using System.Windows.Controls;
using Cairn.Atx.Ui.ViewModels;

namespace Cairn.Atx.Ui.Views;

/// <summary>
/// The Texture settings panel. The only code here wires the number boxes' gesture events to
/// the document's undo grouping, so a wheel-spin or a held arrow key is a single Ctrl+Z.
/// </summary>
public partial class HeaderView : UserControl
{
    public HeaderView()
    {
        InitializeComponent();
        FrameTimeBox.InteractionStarted += OnSteppingStarted;
        FrameTimeBox.InteractionEnded += OnSteppingEnded;
    }

    private void OnSteppingStarted(object? sender, EventArgs e) => (DataContext as HeaderViewModel)?.BeginStepping();

    private void OnSteppingEnded(object? sender, EventArgs e) => (DataContext as HeaderViewModel)?.EndStepping();
}
