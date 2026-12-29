using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace NumericalMethods;

public sealed class MenuButton : Button
{
    public MenuButton()
    {
        Click += (_, _) =>
        {
            if (ContextMenu is not { } menu) return;
            menu.PlacementTarget = this;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        };
    }
}
