using System.Windows;
using System.Windows.Controls;

namespace DynamicIsland.Controls
{
    /// <summary>A border whose corners follow the look: round, or square where everything is. For borders made in code.</summary>
    public sealed class Box : Border
    {
        public double Round { set => SetResourceReference(CornerRadiusProperty, "R" + value); }
    }
}
