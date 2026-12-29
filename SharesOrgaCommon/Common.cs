using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Formatters.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using static SharesOrgaCommon.Types;

namespace SharesOrgaCommon
{
    public static class WpfHelper
    {
        public static T DeepClone<T>(T obj)
        {
            using (var stream = new MemoryStream())
            {
                var formatter = new BinaryFormatter();
                formatter.Serialize(stream, obj);
                stream.Position = 0;
                return (T)formatter.Deserialize(stream);
            }
        }

        public static T GetElement<T>(string name, IEnumerator enumerator)
        {
            while (enumerator.MoveNext())
            {
                var element = (enumerator.Current as Control);
                if (element.GetType().Equals(typeof(T)) && element.Name.Equals(name))
                    return (T)(object)element;
            }

            return default(T);
        }

        public static T TreeWalkerDownwards<T>(FrameworkElement root, string name = null, int maxDepth = 10)
        {
            if (maxDepth < 0)
                return default(T);

            var child = (FrameworkElement)root;

            int childCount = 0;
            try
            {
                while ((childCount = VisualTreeHelper.GetChildrenCount(child)) != 0)
                {
                    if (childCount == 1)
                    {
                        child = (FrameworkElement)VisualTreeHelper.GetChild(child, 0);
                        if (child.GetType().Equals(typeof(T)))
                        {
                            var myObject = (T)(object)child;
                            if (name == null)
                                return myObject;
                            if (myObject.GetType().ToString().Equals("System.Windows.Controls.TextBlock"))
                            {
                                if ((myObject as TextBlock).Name.Equals(name))
                                    return myObject;
                            }
                            if (myObject.GetType().ToString().Equals("System.Windows.Controls.TextBox"))
                            {
                                if ((myObject as TextBox).Name.Equals(name))
                                    return myObject;
                            }
                            if (myObject.GetType().ToString().Equals("System.Windows.Controls.Label"))
                            {
                                if ((myObject as Label).Name.Equals(name))
                                    return myObject;
                            }
                        }
                    }
                    else if (childCount > 1)
                    {
                        for (int i = 0; i < childCount; i++)
                        {
                            var childUnderChild = (FrameworkElement)VisualTreeHelper.GetChild(child, i);
                            if (childUnderChild.GetType().Equals(typeof(T)))
                            {
                                var myObject = (T)(object)childUnderChild;
                                if (name == null)
                                    return myObject;
                                if (myObject.GetType().ToString().Equals("System.Windows.Controls.TextBlock"))
                                {
                                    if ((myObject as TextBlock).Name.Equals(name))
                                        return myObject;
                                }
                                if (myObject.GetType().ToString().Equals("System.Windows.Controls.TextBox"))
                                {
                                    if ((myObject as TextBox).Name.Equals(name))
                                        return myObject;
                                }
                                if (myObject.GetType().ToString().Equals("System.Windows.Controls.Label"))
                                {
                                    if ((myObject as Label).Name.Equals(name))
                                        return myObject;
                                }
                            }

                            T subChild = TreeWalkerDownwards<T>(childUnderChild, name, maxDepth - 1);
                            if ((object)subChild != null)
                                return subChild;
                        }

                        return default(T);
                    }
                }
            }
            catch (Exception ex)
            {
                throw ex;
            }

            return default(T);
        }

        public static T TreeWalkerUpwards<T>(FrameworkElement root)
        {
            var parent = (FrameworkElement)root;

            while (parent != null && !parent.GetType().Equals(typeof(T)))
            {
                parent = (FrameworkElement)VisualTreeHelper.GetParent(parent);
            }

            return (parent == null) ? default(T) : (T)(object)parent;
        }

        public static T FindParentFromContextMenu<T>(MenuItem menuItem)
        {
            DependencyObject parent = menuItem;
            while (parent.GetType() != typeof(T))
            {
                parent = VisualTreeHelper.GetParent(parent);
                if (parent == null)
                {
                    // Common.Log("could not find parent, last element was null");
                    return default(T);
                }
            }

            return (T)(object)parent;
        }
    }

    public static class FileUtils
    {
        /// <summary>
        /// if success, empty string is returned otherwise error message
        /// </summary>
        /// <param name="pathSource"></param>
        /// <param name="pathTarget"></param>
        /// <param name="overwrite"></param>
        public static string SafeCopy(string pathSource, string pathTarget, bool overwrite = true)
        {
            try
            {
                if (!File.Exists(pathSource))
                    return "Source file does not exist at: " + pathSource;

                string targetDir = Path.GetDirectoryName(pathTarget);
                if (!Directory.Exists(targetDir))
                    Directory.CreateDirectory(targetDir);

                if (File.Exists(pathTarget) && overwrite == false)
                    return "";

                File.Copy(pathSource, pathTarget, overwrite);
                return "";
            }
            catch (Exception ex)
            {
                var msg = string.Format("could not copy\nfrom: {0}\nto:{1}", pathSource, pathTarget);
                return msg + "\n" + ex.ToString();
            }
        }
    }

    public static class Convert
    {
        public class SetColorByValue : MarkupExtension, IValueConverter
        {
            #region IValueConverter Members

            public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            {
                try
                {
                    // is currency? convert back to value
                    if (value.ToString().EndsWith("€", StringComparison.Ordinal))
                        value = FromCurrency(value.ToString());

                    if (Nullable.GetUnderlyingType(targetType) == typeof(Boolean))
                        return System.Convert.ToDecimal(value) == 0.0M;

                    Color foreground = Colors.Black;

                    if (value == null)
                        return null;

                    foreground = ((decimal)value < 0) ? Colors.Red : Colors.Green;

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
                                      object parameter, System.Globalization.CultureInfo culture)
            {
                throw new NotImplementedException();
            }

            #endregion IValueConverter Members

            public override object ProvideValue(IServiceProvider serviceProvider) => this;
        }

        public static string ToString(Exception ex) => ex.GetType().Name + "\n" + ex.Message + "\n" + ex.StackTrace;

        public static string ToCurrency(decimal num) => num.ToString("0.00") + " €";

        public static decimal FromCurrency(string val)
        {
            val = val.Split('€').First().Trim();
            if (val.Contains("-.-"))
                val = "0";

            return decimal.Parse(val, new CultureInfo("de-DE").NumberFormat);
        }

        public static decimal ToDecimal(string value)
        {
            if (value.EndsWith("€", StringComparison.Ordinal))
            {
                return FromCurrency(value);
            }

            value = value.Trim('"').Trim(')').Trim('(');
            try
            {
                var posDot = value.LastIndexOf('.');
                var posComma = value.LastIndexOf(',');

                if (string.IsNullOrEmpty(value))
                {
                    value = "0";
                }
                else if (posDot > posComma)
                {
                    value = value.Replace(",", "").Replace('.', ',');
                }


                return System.Convert.ToDecimal(value);
            }
            catch (Exception ex)
            {
                var msg = string.Format("could not parse value '{0}' to decimal: ", value);
                Console.Error.WriteLine(msg + ex.Message);
                throw;
            }
        }

        public static DateTime ToDate(string value, string format = "")
        {
            value = value.Trim('"');
            try
            {
                return (format.Equals("")) ? DateTime.Parse(value)
                    : DateTime.ParseExact(value, format, CultureInfo.InvariantCulture);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("could not parse value '{0}' to integer: {1}", new Object[] { value, ex.Message });
                throw;
            }
        }

        public static TransState ToState(string value)
        {
            value = value.Trim('"');
            if (value.Equals("Ausgeführt") || value.Equals("Executed"))
                return TransState.Executed;
            if (value.Equals("Unknown"))
                return TransState.Unknown;

            throw new NotImplementedException("cannot find type for: " + value);
        }

        public static string ToHex(byte[] bytes, string format = "x2")
        {
            var sb = new StringBuilder();
            foreach (byte b in bytes)
            {
                var hex = b.ToString(format);
                sb.Append(hex);
            }
            return sb.ToString();
        }

        public static bool ToBool(string value)
        {
            value = value.Trim('"', ' ').ToLower();
            try
            {
                return value.Equals("true");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("could not parse value '{0}' to bool: {1}", new Object[] { value, ex.Message });
                throw;
            }
        }

        public static int ToInt(decimal number)
        {
            return System.Convert.ToInt32(Common.MathRnd(number, 0));
        }

        public static int ToInt(string value)
        {
            value = value.Trim('"');
            try
            {
                if (value.EndsWith(",00") || value.EndsWith(".00"))
                {
                    value = value.Substring(0, value.Length - 3);
                }
                return System.Convert.ToInt32(value.Replace(",", "").Replace(".", ""));
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("could not parse value '{0}' to integer: {1}", new Object[] { value, ex.Message });
                throw;
            }
        }

        public static Exchange ToExchange(string value)
        {
            var lower = value.ToLower();
            if (lower.Contains("frankfurt"))
                return Exchange.FRANKFURT;
            if (lower.Contains("stuttgart"))
                return Exchange.STUTTGART;
            if (lower.Contains("tradegate") || lower.Contains("direkthandel"))
                return Exchange.TRADEGATE;
            if (lower.Contains("xetra"))
                return Exchange.XETRA;
            if (lower.Contains("kanada"))
                return Exchange.CANADA;

            throw new NotImplementedException("cannot find exchange for: " + value);
        }

        public static TransType ToType(string value)
        {
            value = value.Trim('"');
            if (value.Equals("Kauf") || value.Equals("Buy"))
                return TransType.Buy;
            if (value.Equals("Eingang"))
                return TransType.SubRights;
            if (value.Equals("Verkauf") || value.Equals("Sell"))
                return TransType.Sell;
            if (value.Equals("Knockout") || value.Equals("Rückzahlung"))
                return TransType.Knockout;
            if (value.Equals("Dividende") || value.Equals("Dividend") || value.Equals("Dividendengutschrift") || value.Equals("Ertragsgutschrift"))
                return TransType.Unknown;

            throw new NotImplementedException("cannot find type for: " + value);
        }
    }

    public static class DateUtils
    {
        public static DateTime GetFirstOfMonth(DateTime datetime) => new DateTime(datetime.Year, datetime.Month, 1);

        public static bool IsInDateRange(DateTime date, DateTime firstOfMonth, DateTime endOfMonth)
        {
            return DateTime.Compare(date, firstOfMonth) > 0
               && DateTime.Compare(date, endOfMonth) < 1;
        }
    }

    public static class Common
    {
        public static decimal MathRnd(decimal x, int decimals = 2) => Math.Round(x, decimals, MidpointRounding.AwayFromZero);

        public static bool IsIn(object current, params object[] possibleExpected) => possibleExpected.Any(current.Equals);

        public static string GetHash(IEnumerable<string> args)
        {
            using (var svc = new MD5CryptoServiceProvider())
            {
                var hash = svc.ComputeHash(Encoding.UTF8.GetBytes(string.Join("", args)));
                var hashString = Convert.ToHex(hash, "x2");
                return hashString;
            }
        }

        public static string GetHash(params object[] args) => GetHash(args.Select(a => a.ToString()));

        public static string GetWhosCalling(String ignore)
        {
            foreach (var frame in new StackTrace().GetFrames())
            {
                var curMeth = frame.GetMethod().Name;
                if (!curMeth.Equals(nameof(ignore)) && !curMeth.Equals(nameof(GetWhosCalling)))
                    return curMeth;
            }

            return string.Empty;
        }

        /// <summary>
        /// Log given text with timestamp (23:59:59.5000) to Console
        /// </summary>
        /// <param name="text"></param>
        /// <param name="args"></param>
        public static void Log(string text, params object[] args)
        {
            var date = DateTime.Now;
            var stamp = $"{date.Hour.ToString("00")}-{date.Minute.ToString("00")}-{date.Second.ToString("00")}-{date.Millisecond.ToString("000")} >";
            Console.WriteLine($"{stamp} {text}", args);
        }

        public static void DebugWriteLine(string text, params object[] args)
        {
#if DEBUG
            Console.WriteLine(text, args);
#endif
        }
    }

    public static class Types
    {
        public enum IngDibaTransaction
        {
            OrderArt,
            AusfuehrungsDatum,
            OrderNummer,
            Isin,
            WertPapierName,
            Stueck,
            Einheitskennzeichen,
            Limit,
            StopLossStartBuy,
            Abstand,
            LimitTyp,
            AusfuehrungsKurs,
            Waehrung,
            Status
        }

        public enum Exchange
        {
            TRADEGATE, FRANKFURT, STUTTGART, XETRA, NONE, CANADA, MUNICH, USA
        }

        public enum Level
        {
            INFO, WARN, ERROR, DEBUG
        }

        public enum LogOptions
        {
            DISABLE, CACHE, FLUSH, ENABLE
        }

        public enum TransState
        {
            Hold,
            Executed,
            Deleted,
            Expired,
            Unknown
        }

        public enum TransType
        {
            Knockout,
            Buy,
            // subscription rights / Bezugsrechte
            SubRights,
            SplitBuy,
            Sell,
            Unknown,
            Dividend
        }

        public enum Changes
        {
            YES, NO, NOSTATUS
        }
    }
}