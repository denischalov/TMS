using System;
using System.Collections;
using System.Globalization;
using System.Windows.Data;

namespace TournamentApp.Converters;

/// <summary>Конвертер списка строк в одну строку через запятую для отображения в таблицах.</summary>
public class ListToStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is IEnumerable list)
        {
            var items = new System.Collections.Generic.List<string>();
            foreach (var item in list)
            {
                if (item != null)
                    items.Add(item.ToString() ?? "");
            }
            return string.Join(", ", items);
        }
        return string.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}