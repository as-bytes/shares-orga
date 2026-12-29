/*
 * Date: 10.06.2015
 * Time: 19:43
 */

using System;
using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;

/*
#pragma warning disable RECS0061 // Warns when a culture-aware 'EndsWith' call is used by default.
#pragma warning disable RECS0063 // Warns when a culture-aware 'StartsWith' call is used by default.
#pragma warning disable RECS0083
#pragma warning disable RECS0091 // Use 'var' keyword when possible
*/

namespace IngDiBaSharesOrga
{
    public class SetColorByValue : MarkupExtension, IValueConverter
    {
        #region IValueConverter Members

        public object Convert(object obj, Type targetType, object parameter, CultureInfo culture)
        {
            if (obj == null)
                return null;

            var value = "";
            var number = 0.0M;
            try
            {
                if (Nullable.GetUnderlyingType(targetType) == typeof(Boolean))
                    return System.Convert.ToDecimal(value) == 0.0M;

                if (obj as TextBlock != null)
                {
                    value = (obj as TextBlock).Text;
                }
                else if (obj as Label != null)
                {
                    value = (obj as Label).Content?.ToString();
                }

                if (!string.IsNullOrEmpty(value))
                {
                    number = SharesOrgaCommon.Convert.ToDecimal(value);
                }
                else if (obj is decimal || obj is double || obj is int || obj is float)
                {
                    decimal.TryParse($"{obj}", out number);
                }
                else
                {
                    number = SharesOrgaCommon.Convert.FromCurrency($"{obj}");
                }

                var foreground = number < 0 ? Colors.Red : Colors.Green;
                if (targetType == typeof(Color))
                    return foreground;

                return new SolidColorBrush(foreground);
            }
            catch (Exception)
            {
                return Colors.Black;
            }
        }

        public object ConvertBack(object value, Type targetType,
                                  object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }

        #endregion IValueConverter Members

        public override object ProvideValue(IServiceProvider serviceProvider) => this;
    }
}