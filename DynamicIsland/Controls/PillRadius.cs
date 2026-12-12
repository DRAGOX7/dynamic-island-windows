using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace DynamicIsland.Controls
{
    /// <summary>
    /// Half the height as a corner radius. A very large fixed radius does not work for pills: WPF shrinks it
    /// separately across and down, which turns a wide button into an oval.
    /// </summary>
    public sealed class PillRadius : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c) => new CornerRadius(value is double h ? h / 2 : 0);
        public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }
}
