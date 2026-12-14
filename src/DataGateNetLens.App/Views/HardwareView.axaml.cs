using Avalonia.Controls;
using DataGateNetLens.App.ViewModels;

namespace DataGateNetLens.App.Views;

public partial class HardwareView : UserControl
{
    public HardwareView()
    {
        InitializeComponent();
        List.PointerEntered += (_, _) => Freeze(true);
        List.PointerExited += (_, _) => Freeze(false);
    }

    private void Freeze(bool frozen)
    {
        if (DataContext is HardwareViewModel model)
            model.Frozen = frozen;
    }
}
