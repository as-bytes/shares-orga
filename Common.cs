/*
 * Date: 14.06.2015
 * Time: 14:45
 * Version 1.0.0
 */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static SharesOrgaCommon.Common;
using static SharesOrgaCommon.Types;

#pragma warning disable RECS0061 // Warns when a culture-aware 'EndsWith' call is used by default.
#pragma warning disable RECS0083

namespace IngDiBaSharesOrga
{
    /// <summary>
    /// Description of Common.
    /// </summary>
    public static class Common
    {
        private static string lastLogWho = "";

        public static bool DebugOutput { get; set; }

        public static Dictionary<string, string> currency = new Dictionary<string, string> {
            { "EUR", "€" },
            { "USD", "$" },
            { "GBP", "L" }
        };

        public static void Log(LogOptions options)
        {
            activeLogOption = options;

            if (options.Equals(LogOptions.FLUSH))
            {
                Debug.Write(logCache.ToString());
                logCache.Clear();
                activeLogOption = LogOptions.ENABLE;
            }
        }

        public static string Log(List<String> array)
        {
            var text = new StringBuilder();
            for (int i = 0; i < array.Count; i++)
            {
                text.AppendLine(string.Format("array[{0}]:{1}", i, array[i]));
            }

            return LogIt(text.ToString(), false);
        }

        public static string Log(string text, Exception ex)
        {
            var msg = ex.Message;
            if (DebugOutput)
                msg += "\n\n" + ex.StackTrace;

            return Log("{0} due to {1}: , {2} ", new object[] { text, ex.GetType().ToString(), msg });
        }

        public class Timer : System.Timers.Timer
        {
            public string Value { get; set; }

            public Timer(double interval) : base(interval)
            {
                Value = null;
            }
        }

        private static LogOptions activeLogOption = LogOptions.ENABLE;

        public static string GetWhosCalling2([System.Runtime.CompilerServices.CallerMemberNameAttribute]string whosCalling = "Unspecified") => whosCalling;

        public static string Log(string text, object[] args) => LogIt(string.Format(text, args));

        public static string Log(string text, bool inline) => LogIt(text, inline);

        public static string Log(string text) => Log(text, false);

        public static void AddIfNew<T>(List<T> list, T item)
        {
            if (!list.Contains(item))
                list.Add(item);
        }

        private static readonly StringBuilder log = new StringBuilder();

        static Common()
        {
            LogFile = Settings.AppFolder + "IngDibaSharesOrga.log";
            if (File.Exists(LogFile))
                File.Delete(LogFile);
        }

        public static string LogFile { get; }

        public static StringBuilder logCache = new StringBuilder();

        private static string LogIt(string text, bool inline = false, bool includeWhosCalling = false)
        {
            var whosCalling = GetWhosCalling(nameof(LogIt));
            if (!activeLogOption.Equals(LogOptions.DISABLE))
            {
                var whos = "";
                if (includeWhosCalling)
                    whos = (!lastLogWho.Equals(whosCalling) && whosCalling != null) ? whosCalling : "";

                var line = "\t[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] \t" + text;

                if (includeWhosCalling && whos.Length > 0)
                    if (!activeLogOption.Equals(LogOptions.CACHE))
                        logCache.AppendLine(whos);
                    else
                        Debug.WriteLine(whos);

                if (!inline)
                    line += "\n";

                if (!activeLogOption.Equals(LogOptions.CACHE))
                    Debug.Write(line);
                else
                    logCache.Append(line);

                int len = Math.Max(35 - whosCalling.Length, 0);

                if (includeWhosCalling)
                    log.AppendLine(whosCalling.PadRight(len) + line);

                log.Append(line);

                if (includeWhosCalling)
                    lastLogWho = whosCalling;

                if (log.Length > 800 && !activeLogOption.Equals(LogOptions.CACHE))
                    FlushToLog();
            }
            return text;
        }

        public static void FlushToLog()
        {
            File.AppendAllText(LogFile, log.ToString());
            log.Clear();
        }

        public static Window CreateForm(string title, Window owner) => new Window
        {
            Title = title,
            Owner = owner,
            Topmost = true,
            ResizeMode = ResizeMode.NoResize,
            WindowStyle = WindowStyle.SingleBorderWindow,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        public static DateTime? RequestDate(string title, MainWin owner, DateTime dateTime)
        {
            DateTime? retVal = null;
            var inputForm = CreateForm(title, owner);
            var stackPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Margin = new Thickness(5)
            };

            var inputError = new Label
            {
                Width = 200,
                Foreground = Brushes.Red,
                FontSize = 9,
                Content = " "
            };

            var datePicker = new DatePicker { Width = 200 };

            Action ok_handler = () =>
            {
                var enteredDate = datePicker.SelectedDate;
                if (enteredDate == null)
                {
                    inputError.Content = "invalid date";
                }
                else
                {
                    retVal = enteredDate;
                    inputForm.Close();
                }
            };

            var stackPanelButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(5, 5, 5, 30)
            };

            var ok = new Button { Content = "Ok", Width = 100 };
            ok.Click += (o, a) =>
            {
                ok_handler();
            };

            var cancel = new Button { Content = "Cancel", Width = 100 };
            cancel.Click += (object o, RoutedEventArgs rea) =>
            {
                inputForm.Close();
            };

            stackPanelButtons.Children.Add(ok);
            stackPanelButtons.Children.Add(cancel);

            stackPanel.Children.Add(inputError);
            stackPanel.Children.Add(datePicker);
            stackPanel.Children.Add(stackPanelButtons);

            inputForm.Content = stackPanel;
            inputForm.SizeToContent = SizeToContent.WidthAndHeight;
            inputForm.MinWidth = Math.Max(200, (Double.IsNaN(inputForm.MinWidth) ? 1 : inputForm.MinWidth));
            inputForm.Loaded += (object o, RoutedEventArgs rea) =>
            {
                datePicker.Focus();
            };

            inputForm.ShowDialog();
            return retVal;
        }

        public static int? RequestInt(string title, Window owner, int min, int max)
        {
            int? retVal = null;
            var inputForm = CreateForm(title, owner);
            var stackPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Margin = new Thickness(5)
            };

            var inputError = new Label
            {
                Width = 100,
                Foreground = Brushes.Red,
                FontSize = 9,
                Content = " "
            };

            var inputText = new TextBox { Width = 100, HorizontalContentAlignment = HorizontalAlignment.Center };

            Action ok_handler = () =>
            {
                var enteredString = inputText.Text;
                int splitAmount = 0;

                if (!int.TryParse(enteredString, out splitAmount))
                {
                    inputError.Content = "no number";
                }
                else if (splitAmount <= 0)
                {
                    inputError.Content = "no negative";
                }
                else if (splitAmount > max)
                {
                    inputError.Content = "max < " + (max + 1);
                }
                else if (splitAmount < min)
                {
                    inputError.Content = "min >= " + (min);
                }
                else
                {
                    retVal = splitAmount;
                    inputForm.Close();
                }
            };

            var stackPanelButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(5, 5, 5, 30)
            };

            var ok = new Button { Content = "Ok", Width = 50 };
            ok.Click += (o, a) =>
            {
                ok_handler();
            };

            inputText.KeyUp += (sender, keyEventArgs) =>
            {
                if (keyEventArgs.Key.Equals(System.Windows.Input.Key.Return)
                || keyEventArgs.Key.Equals(System.Windows.Input.Key.Enter)
                )
                {
                    ok_handler();
                }
            };

            var cancel = new Button { Content = "Cancel", Width = 50 };
            cancel.Click += (object o, RoutedEventArgs rea) =>
            {
                inputForm.Close();
            };

            stackPanelButtons.Children.Add(ok);
            stackPanelButtons.Children.Add(cancel);

            stackPanel.Children.Add(inputError);
            stackPanel.Children.Add(inputText);
            stackPanel.Children.Add(stackPanelButtons);

            inputForm.Content = stackPanel;
            inputForm.SizeToContent = SizeToContent.WidthAndHeight;
            inputForm.MinWidth = Math.Max(200, (Double.IsNaN(inputForm.MinWidth) ? 1 : inputForm.MinWidth));
            inputForm.Loaded += (object o, RoutedEventArgs rea) =>
            {
                inputText.Focus();
            };

            inputForm.ShowDialog();
            return retVal;
        }

        public static string RequestString(string title, Window owner, string text, string label = null)
        {
            string retVal = null;
            var inputForm = CreateForm(title, owner);
            var stackPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Margin = new Thickness(5)
            };

            var inputError = new Label
            {
                Width = 200,
                Foreground = Brushes.Black,
                FontSize = 9,
                Content = label ?? " "
            };

            var inputText = new TextBox { Width = 200, HorizontalContentAlignment = HorizontalAlignment.Center, Text = text };

            var stackPanelButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(5, 5, 5, 30)
            };

            var ok = new Button { Content = "Ok", Width = 100 };
            ok.Click += (object o, RoutedEventArgs rea) =>
            {
                var enteredString = inputText.Text;

                if (enteredString.Length == 0)
                {
                    inputError.Content = "no text was entered";
                    inputError.Foreground = Brushes.Red;
                }
                else
                {
                    retVal = enteredString;
                    inputForm.Close();
                }
            };

            var cancel = new Button { Content = "Cancel", Width = 100 };
            cancel.Click += (object o, RoutedEventArgs rea) =>
            {
                inputForm.Close();
            };

            stackPanelButtons.Children.Add(ok);
            stackPanelButtons.Children.Add(cancel);

            stackPanel.Children.Add(inputError);
            stackPanel.Children.Add(inputText);
            stackPanel.Children.Add(stackPanelButtons);

            inputForm.Content = stackPanel;
            inputForm.SizeToContent = SizeToContent.WidthAndHeight;
            inputForm.Loaded += (object o, RoutedEventArgs rea) =>
            {
                inputText.Focus();
            };

            inputForm.ShowDialog();
            return retVal;
        }

        public class Popup
        {
            private Window _owner = null;

            public Popup(Window owner)
            {
                _owner = owner;
            }

            public void Html(string title, string htmlBody)
            {
                htmlBody = htmlBody.Replace("\n", "<br>");

                var window = new Window
                {
                    Name = "PopupHtml",
                    Title = title,
                    ResizeMode = ResizeMode.NoResize,
                    SizeToContent = SizeToContent.WidthAndHeight,
                    Topmost = true,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Owner = _owner,
                    WindowStyle = WindowStyle.SingleBorderWindow,
                };

                if (_owner == null)
                    window.WindowStartupLocation = WindowStartupLocation.CenterScreen;

                var defaultCss = "<style type='text/css'>";
                defaultCss += "body, tr, td, span, div, li { font-family: Tahoma; font-size: 8pt; background: #efefef; }";
                defaultCss += "td.bordered { vertical-align: top; }";
                defaultCss += "tr td * { background: #cfcfcf; }";
                defaultCss += "tr.row * { background: #ffffff; }";
                defaultCss += "td.header { font-weight: bold; padding-top: 20px; border: 0px; }";
                defaultCss += "td { padding: 5px; border: 1px solid black; }";
                defaultCss += ".right { text-align: right; }";
                defaultCss += "td.type { text-align: center; }";
                defaultCss += ".warn { color: red; }";
                defaultCss += ".center { text-align: center; }";
                defaultCss += "</style>";


                var browser = new WebBrowser
                {
                    Width = 750,
                    Height = 400,
                    Margin = new Thickness(5, 5, 5, 0)
                };
                browser.NavigateToString($"{defaultCss} <body>{htmlBody}</body>");
                browser.LoadCompleted += (e, o) =>
                {
                    // window.Height = (int)(browser.Document as dynamic).body.scrollHeight + 60;
                };

                var okButton = new Button
                {
                    Height = 30,
                    Content = "Close",
                    Padding = new Thickness(5),
                    Margin = new Thickness(5)
                };
                okButton.Click += (e, o) => window.Close();

                var panel = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch
                };

                panel.Children.Add(browser);
                panel.Children.Add(okButton);

                window.Content = panel;
                window.ShowDialog();
            }
        }

        public static decimal? RequestDecimal(string title, Window owner, decimal min, decimal max = decimal.MaxValue)
        {
            decimal? retVal = null;
            var inputForm = CreateForm(title, owner);
            var stackPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Margin = new Thickness(5)
            };

            var inputError = new Label
            {
                Width = 200,
                Foreground = Brushes.Red,
                FontSize = 9,
                Content = " "
            };

            var inputText = new TextBox { Width = 200, HorizontalContentAlignment = HorizontalAlignment.Center };

            var stackPanelButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(5, 5, 5, 30)
            };

            var ok = new Button { Content = "Ok", Width = 100 };
            ok.Click += (object o, RoutedEventArgs rea) =>
            {
                var enteredString = inputText.Text;
                decimal number = 0;

                if (!decimal.TryParse(enteredString, out number))
                {
                    inputError.Content = "no number";
                }
                else if (number > max)
                {
                    inputError.Content = "max < " + (max);
                }
                else if (number < min)
                {
                    inputError.Content = "min >= " + (min);
                }
                else
                {
                    retVal = number;
                    inputForm.Close();
                }
            };

            var cancel = new Button { Content = "Cancel", Width = 100 };
            cancel.Click += (object o, RoutedEventArgs rea) =>
            {
                inputForm.Close();
            };

            stackPanelButtons.Children.Add(ok);
            stackPanelButtons.Children.Add(cancel);

            stackPanel.Children.Add(inputError);
            stackPanel.Children.Add(inputText);
            stackPanel.Children.Add(stackPanelButtons);

            inputForm.Content = stackPanel;
            inputForm.SizeToContent = SizeToContent.WidthAndHeight;
            inputForm.Loaded += (object o, RoutedEventArgs rea) =>
            {
                inputText.Focus();
            };

            inputForm.ShowDialog();
            return retVal;
        }

        public static double? RequestDouble(string title, Window owner, double min, double max)
        {
            double? retVal = null;
            var inputForm = CreateForm(title, owner);
            var stackPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Margin = new Thickness(5)
            };

            var inputError = new Label
            {
                Width = 100,
                Foreground = Brushes.Red,
                FontSize = 9,
                Content = " "
            };

            var inputText = new TextBox { Width = 100, HorizontalContentAlignment = HorizontalAlignment.Center };

            var stackPanelButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(5, 5, 5, 30)
            };

            var ok = new Button { Content = "Ok", Width = 50 };
            ok.Click += (object o, RoutedEventArgs rea) =>
            {
                var enteredString = inputText.Text;
                double splitAmount = 0;

                if (!double.TryParse(enteredString, out splitAmount))
                {
                    inputError.Content = "no number";
                }
                else if (splitAmount <= 0)
                {
                    inputError.Content = "no negative";
                }
                else if (splitAmount > max)
                {
                    inputError.Content = "max < " + (max);
                }
                else if (splitAmount < min)
                {
                    inputError.Content = "min >= " + (min);
                }
                else
                {
                    retVal = splitAmount;
                    inputForm.Close();
                }
            };

            var cancel = new Button { Content = "Cancel", Width = 50 };
            cancel.Click += (object o, RoutedEventArgs rea) =>
            {
                inputForm.Close();
            };

            stackPanelButtons.Children.Add(ok);
            stackPanelButtons.Children.Add(cancel);

            stackPanel.Children.Add(inputError);
            stackPanel.Children.Add(inputText);
            stackPanel.Children.Add(stackPanelButtons);

            inputForm.Content = stackPanel;
            inputForm.SizeToContent = SizeToContent.WidthAndHeight;
            inputForm.Loaded += (object o, RoutedEventArgs rea) =>
            {
                inputText.Focus();
            };

            inputForm.ShowDialog();
            return retVal;
        }

        public static T IfEqualsTypeReturnAsType<T>(object o)
        {
            if (o == null)
                return default(T);
            return (o.GetType().Equals(typeof(T))) ? (T)o : default(T);
        }

        public static class Assert
        {
            public static void AreEqual(object actual, object expected, string msgOnError = "")
            {
                bool nullAssert = (expected == null || actual == null && expected != actual);
                bool equalAssert = !expected.Equals(actual);

                if (nullAssert || equalAssert)
                    throw new AssertionException(string.Format("expected: {0}, actual: {1}\n{2}", expected, actual, msgOnError));
            }

            public static void IsNumber(object actual, string msgOnError = "")
            {
                int num = 0;
                if (!int.TryParse(actual.ToString(), out num))
                    throw new AssertionException(string.Format("expected a number, actual: {0}\n{1}", actual, msgOnError));
            }

            public static void IsTrue(bool actual, string msgOnError) => AreEqual(actual, true, msgOnError);

            public static void NotEqual(object actual, object notExpected, string msgOnError = "")
            {
                bool nullAssert = (notExpected == null && actual == null);
                bool equalAssert = actual.Equals(notExpected);

                if (nullAssert || equalAssert)
                    throw new AssertionException(string.Format("not expected: {0}, actual: {1}\n{2}", notExpected, actual, msgOnError));
            }

            public static void StringLen(string isin, int i, string msgOnError = "")
            {
                bool sameLen = i == isin.Length;

                if (!sameLen)
                    throw new AssertionException(string.Format("expected {0} with length {1} but is {2}\n{3}", isin, i, isin.Length, msgOnError));
            }

            public static void IsIn(object current, params object[] possibleExpected)
            {
                bool match = false;
                foreach (object possExp in possibleExpected)
                {
                    if (current.Equals(possExp))
                    {
                        match = true;
                        break;
                    }
                }

                if (!match)
                    throw new AssertionException(string.Format("expected {0} in [{1}}", current, string.Join(", ", possibleExpected)));
            }

            internal static void NotNull(decimal? value, string msgOnError)
            {
                bool isNotNull = value != null;

                if (!isNotNull)
                    throw new AssertionException(string.Format("expected not null\n{0}", msgOnError));
            }

            public static void Lower(decimal lower, decimal higher, string msgOnError = "")
            {
                bool lowerAssert = lower < higher;

                if (lowerAssert)
                    throw new AssertionException(string.Format("expected {0} <s {1}\n{2}", lower, higher, msgOnError));
            }

            /// <summary>
            /// To allow VS to break, add to Exception Settings / Common Language Runtime Exceptions / IngDiBaSharesOrga.Common.Assert.AssertionException
            /// </summary>
            public class AssertionException : Exception
            {
                public AssertionException(string str)
                    : base(str)
                {
                }
            }
        }

        public static String ShowInputDialog(string caption, string message)
        {
            System.Drawing.Size size = new System.Drawing.Size(200, 70);

            using (System.Windows.Forms.Form inputBox = new System.Windows.Forms.Form
            {
                FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog,
                ClientSize = size,
                Text = caption
            })
            {
                System.Windows.Forms.TextBox textBox = new System.Windows.Forms.TextBox
                {
                    Size = new System.Drawing.Size(size.Width - 10, 23),
                    Location = new System.Drawing.Point(5, 5),
                    Text = message
                };
                inputBox.Controls.Add(textBox);

                System.Windows.Forms.Button okButton = new System.Windows.Forms.Button
                {
                    DialogResult = System.Windows.Forms.DialogResult.OK,
                    Name = "okButton",
                    Size = new System.Drawing.Size(75, 23),
                    Text = "&OK",
                    Location = new System.Drawing.Point(size.Width - 80 - 80, 39)
                };
                inputBox.Controls.Add(okButton);

                System.Windows.Forms.Button cancelButton = new System.Windows.Forms.Button
                {
                    DialogResult = System.Windows.Forms.DialogResult.Cancel,
                    Name = "cancelButton",
                    Size = new System.Drawing.Size(75, 23),
                    Text = "&Cancel",
                    Location = new System.Drawing.Point(size.Width - 80, 39)
                };
                inputBox.Controls.Add(cancelButton);

                inputBox.AcceptButton = okButton;
                inputBox.CancelButton = cancelButton;

                switch (inputBox.ShowDialog())
                {
                    case System.Windows.Forms.DialogResult.OK:
                        return textBox.Text;

                    default:
                        return null;
                }
            }
        }
    }
}