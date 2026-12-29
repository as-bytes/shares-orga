/*
 * Date: 10.06.2015
 * Time: 19:43
 */

using FluentAssertions;
using IngDiBaSharesOrga.Langs;
using Microsoft.Win32;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Timers;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml.Serialization;
using static SharesOrgaCommon.Common;
using static SharesOrgaCommon.Types;

/*
#pragma warning disable RECS0061 // Warns when a culture-aware 'EndsWith' call is used by default.
#pragma warning disable RECS0063 // Warns when a culture-aware 'StartsWith' call is used by default.
#pragma warning disable RECS0083
#pragma warning disable RECS0091 // Use 'var' keyword when possible
*/

namespace IngDiBaSharesOrga
{
    /// <summary>
    /// Interaction logic for Window1.xaml
    /// </summary>
    public partial class MainWin : Window, INotifyPropertyChanged
    {
        private readonly Settings CONFIG = new Settings();
        private readonly IStrings GetText;
        private List<string> Dirtyness = new List<string>();
        private Changes hasChanged = Changes.NO;

        public string XmlDataFile { get; set; }

        public MainWin()
        {
            Common.DebugOutput = true;

            var version = Assembly.GetExecutingAssembly().GetName().Version;
            Title = $"IngDiBaSharesOrga v{version}";

            InitializeComponent();

            HasChanges = Changes.NO;

            txtStatus.DataContext = this;
            txtSummary.DataContext = this;
            DataList.DataContext = this;
            this.DataContext = this;

            GetText = new En();

            try
            {
                XmlDataFile = CONFIG.GetOrDefault(CONFIG.XmlFilePath, @".\SharesOrga.xml");
                Common.Log("loading settings: " + XmlDataFile);
                CONFIG.Save();
            }
            catch (Exception ex)
            {
                MessageBox.Show(Common.Log("Could not load XML, exiting", ex));
                this.Close();
            }
        }

        public WatchableCollectchable<string> GroupsAvailable { get; set; } = new WatchableCollectchable<string>();

        public Changes HasChanges
        {
            get
            {
                return hasChanged;
            }
            set
            {
                if (hasChanged == value)
                {
                    return;
                }

                hasChanged = value;

                Application.Current.Dispatcher.Invoke((Action)(() =>
                {
                    MenuSaveChanges.IsEnabled = !value.Equals(Changes.NO);
                    if (!value.Equals(Changes.NO) && !Title.EndsWith("*", StringComparison.Ordinal))
                        Title += "*";
                    if (value.Equals(Changes.NO))
                        Title = Title.TrimEnd('*');
                }));

                if (value.Equals(Changes.YES))
                {
                    Status = "#Unsaved changes.";
                }
                else if (value.Equals(Changes.NO))
                {
                    Dirtyness.Clear();
                }
            }
        }

        public ObservableCollection<Share> ShareCollection { get; set; } = new ObservableCollection<Share>();

        public String Summary { get; set; }

        private static bool HasLoaded { get; set; } = false;

        public static void ConvertedPdf2Transaction(ref ImportResult result, string filePath, string originalFilePath)
        {
            String lastLine = "", prevline = "", transCurrency = "", isin = "";
            decimal? invest = null, investWithoutFee = null, exchangeRate = null;
            var trans = new Transaction { File = originalFilePath };

            try
            {
                result.Logging.Add("reading converted file: " + filePath);
                var fileLines = File.ReadAllLines(filePath, Encoding.Default).ToList()
                    .Where(line => line.Length > 0).Select(line => line.TrimStart(' ').Trim('"', ' ')).ToList();

                /* detect if transaction is not in EUR @TODO check if every property was found and filled? */
                for (int i = 0; i < fileLines.Count; i++)
                {
                    var fileLine = fileLines[i].Trim();

                    if (TryParseType(fileLine, trans))
                    {
                        continue;
                    }
                    else if (fileLine.Contains("Ordernummer") && trans.Id.Length == 0)
                        trans.Id = fileLine.Split(null)[1];
                    else if (isin.Equals("") && fileLine.Contains("ISIN (WKN)"))
                        isin = fileLine.Split(null)[2];
                    else if (fileLine.Contains("Wertpapierbezeichnung"))
                    {
                        trans.ShareName = fileLine.Substring(fileLine.IndexOf(' ') + 1);
                        if (trans.ShareName.EndsWith("ING Bank N.V."))
                        {
                            fileLine = fileLines[++i].Trim();
                            trans.ShareName = fileLine;
                        }
                    }
                    else if (fileLine.Contains("Nominale Stück"))
                        trans.Amount = SharesOrgaCommon.Convert.ToInt(fileLine.Split(null)[2]);
                    else if (fileLine.StartsWith("Nominale") && fileLine.EndsWith("Stück"))
                        trans.Amount = SharesOrgaCommon.Convert.ToInt(fileLine.Split(null)[1]);
                    else if (fileLine.Contains("Kurswert"))
                    {
                        var possCurrency = fileLine.Split(null);
                        if (possCurrency.Length < 2)
                        {
                            result.Errors.TryAdd(filePath, Common.Log("Line has no currency tag :( " + filePath));
                            return;
                        }

                        transCurrency = possCurrency[1].ToUpper();
                        if (transCurrency.Length != 3)
                        {
                            result.Errors.TryAdd(filePath, Common.Log("Could not determine currency"));
                            return;
                        }

                        result.Logging.Add("trans currency is: " + transCurrency);
                    }
                    else if (ParseDate(fileLine, trans))
                    {
                        continue;
                    }
                }

                if (trans.Type == TransType.SubRights)
                {
                    /*
                     * "20,00 Stück 06.06.2018 0013157452"
                     * "ISIN (WKN): DE000BAY1BR7 (BAY1BR)"
                    */
                    const String amountPattern = "(\\d+,\\d+) Stück";
                    const String datePattern = "(\\d\\d\\.\\d\\d\\.\\d{4})";
                    const String orderNoPattern = "(\\d{5,})";

                    var amountLine = fileLines.Last(line => line.Contains("Stück"));
                    var amountMatch = Regex.Match(amountLine, amountPattern, RegexOptions.Multiline).Groups;
                    var dateMatch = Regex.Match(amountLine, datePattern, RegexOptions.Multiline).Groups;
                    var orderNoMatch = Regex.Match(amountLine, orderNoPattern, RegexOptions.Multiline).Groups;

                    trans.Amount = SharesOrgaCommon.Convert.ToInt(amountMatch[1].Value);
                    trans.Date = SharesOrgaCommon.Convert.ToDate(dateMatch[1].Value);
                    trans.Id = orderNoMatch[1].Value;

                    transCurrency = "EUR";
                    investWithoutFee = 0.0M;
                }

                Common.Assert.NotEqual(trans.Date, new DateTime(1, 1, 1), "Date could not be found");

                if (trans.IsDividend)
                {
                    transCurrency = "EUR";
                    investWithoutFee = 0.0M;
                }

                /* foreign currency, calc rate from invested */
                var isForeignCurrency = !transCurrency.Equals("EUR");
                foreach (var fLine in fileLines)
                {
                    if (fLine.Contains("Endbetrag zu Ihren"))
                        invest = SharesOrgaCommon.Convert.ToDecimal(fLine.Split(null)[5]);
                    else if (fLine.Contains("Endbetrag"))
                        invest = SharesOrgaCommon.Convert.ToDecimal(fLine.Split(null)[2]);
                    else if (fLine.Contains("Provision EUR"))
                        trans.Fee -= SharesOrgaCommon.Convert.ToDecimal(fLine.Split(null)[2]);
                    else if (fLine.Contains("Börsenentgelt") && !fLine.EndsWith("MwSt.") && !fLine.Contains("www."))
                        trans.Fee -= SharesOrgaCommon.Convert.ToDecimal(fLine.Split(null)[2]);
                    else if (fLine.Contains("Handelsplatzgebühr EUR"))
                        trans.Fee -= SharesOrgaCommon.Convert.ToDecimal(fLine.Split(null)[2]);
                    else if (fLine.Contains("Courtage EUR"))
                        trans.Fee -= SharesOrgaCommon.Convert.ToDecimal(fLine.Split(null)[2]);
                    else if (!trans.IsDividend && fLine.Contains("Kapitalertragsteuer") || fLine.Contains("Solidaritätszuschlag"))
                        trans.Fee -= SharesOrgaCommon.Convert.ToDecimal(fLine.Split(null)[4]);

                    /* special for foreign currency */
                    else if (fLine.Contains("Devisenkurs") && isForeignCurrency)
                    {
                        var indexOfCurrency = fLine.LastIndexOf(transCurrency, StringComparison.Ordinal);
                        var splittedString = fLine.Substring(indexOfCurrency).Split(null);
                        exchangeRate = SharesOrgaCommon.Convert.ToDecimal(splittedString.Last());
                    }
                    else if (fLine.Contains("Kurswert EUR") && !isForeignCurrency)
                        investWithoutFee = SharesOrgaCommon.Convert.ToDecimal(fLine.Split(null)[2]);
                    else if (prevline.Contains("zum Devisenkurs") && isForeignCurrency && fLine.StartsWith("EUR"))
                        investWithoutFee = SharesOrgaCommon.Convert.ToDecimal(fLine.Split(null)[1]);
                    //else if (trans.Type.Equals(TransType.Dividend) && fLine.Contains("Gesamtbetrag zu Ihren Gunsten"))
                    else if (trans.Type.Equals(TransType.Dividend) && fLine.Contains("Gesamtbetrag"))
                    {
                        investWithoutFee = SharesOrgaCommon.Convert.ToDecimal(fLine.Split(null).Last());
                        trans.Rate = MathRnd(investWithoutFee.Value / trans.Amount, 6);
                    }
                    else if (fLine.Contains("Rabatt EUR") && !isForeignCurrency)
                        trans.Discount = SharesOrgaCommon.Convert.ToDecimal(fLine.Split(null)[3]); // space between - and xx.xx
                    else if (!isForeignCurrency && trans.Rate == 0.0M)
                    {
                        if (fLine.Contains("Einlösung zum Kurs von"))
                        {
                            trans.Rate = SharesOrgaCommon.Convert.ToDecimal(fLine.Split(null)[4]);
                        }
                        else if ((fLine.Contains("Kurs EUR") || fLine.Contains("Kurswert EUR")) && !trans.IsDividend)
                        {
                            trans.Rate = SharesOrgaCommon.Convert.ToDecimal(fLine.Split(null)[2]);
                        }
                        else if ((fLine.Contains("Kurs") || fLine.Contains("Kurswert")) && !trans.IsDividend)
                        {
                            var lineSplit = fLine.Split(null);
                            /* previously else checked for EUR already so a match means it's not EUR */
                            if (lineSplit.Length > 2)
                            {
                                Match match = null;
                                if ((match = Regex.Match(lineSplit[1], "[A-Z]{3}")).Success)
                                {
                                    throw new ArgumentException("Currency not recognized: " + lineSplit[1]);
                                }
                                throw new ArgumentException("Could not parse line: " + fLine);
                            }
                            trans.Rate = SharesOrgaCommon.Convert.ToDecimal(fLine.Split(null)[1]);
                        }
                    }
                    prevline = fLine;
                }

                if (trans.Type != TransType.SubRights)
                {
                    Common.Assert.NotNull(investWithoutFee, "invested without fee could not be found, special divided payout?");
                }

                if (isForeignCurrency)
                    trans.Rate = investWithoutFee.Value / trans.Amount;

                if (trans.Type != TransType.Knockout && trans.Type != TransType.Dividend)
                {
                    Common.Assert.NotEqual(trans.Id, string.Empty);
                    if (trans.Type == TransType.SubRights)
                    {
                        Common.Assert.IsNumber(trans.Id);
                    }
                    else
                    {
                        var orderNrSplit = trans.Id.Split('.');
                        Common.Assert.AreEqual(orderNrSplit.Length, 2);
                        Common.Assert.IsNumber(orderNrSplit[0]);
                        Common.Assert.IsNumber(orderNrSplit[1]);
                    }
                }
            }
            catch (Exception ex)
            {
                var error = "Could not add transaction: " + trans.Id + ", of isin: " + isin + ", due to line: " + lastLine + "\n" + ex;
                result.Errors.TryAdd(filePath, error);
                result.Logging.Add(error);
                return;
            }

            try
            {
                result.Logging.Add("File successfully parsed, validating results");

                /* verify values are logically correct */
                Common.Assert.AreEqual(trans.Fee > -300, true, "Fee is too high: " + trans.Fee);
                Common.Assert.IsIn(trans.Type, TransType.Buy, TransType.SubRights, TransType.Sell, TransType.Knockout, TransType.Dividend);
                Common.Assert.StringLen(isin, 12, "Isin length unexpected");

                decimal calcInvest = -1;
                if (trans.IsBuy)
                {
                    calcInvest = MathRnd(investWithoutFee.Value - trans.Fee - trans.Discount) * -1;
                }
                else if (trans.IsSellOrKnockout)
                {
                    calcInvest = MathRnd(investWithoutFee.Value + trans.Fee);
                }
                else if (trans.IsDividend)
                {
                    calcInvest = trans.Amount * trans.Rate;
                    trans.Id = "div." + trans.Hash;
                }

                if (trans.Type.Equals(TransType.Knockout))
                    trans.Id = "kno." + trans.Hash;

                Common.Assert.AreEqual(MathRnd(trans.Amount * trans.Rate), investWithoutFee, "invest without fee not matching");
                Common.Assert.AreEqual(MathRnd(calcInvest), trans.Invested, "invest not matching");

                /* create transaction object */
                trans.State = TransState.Executed;

                if (trans.Type.Equals(TransType.Dividend))
                {
                    if (!result.Dividends.ContainsKey(isin))
                        result.Dividends.TryAdd(isin, new ConcurrentDictionary<string, Dividend>());

                    result.Dividends[isin].TryAdd(trans.Id, new Dividend(trans));
                }
                else
                {
                    if (!result.Transactions.ContainsKey(isin))
                        result.Transactions.TryAdd(isin, new ConcurrentDictionary<string, Transaction>());

                    if (result.Transactions[isin].ContainsKey(trans.Id))
                    {
                        MessageBox.Show($"Transaction was already added, may be selected a copy? Ignoring for now:\n{trans.Id} in {originalFilePath}");
                    }
                    else
                    {
                        result.Transactions[isin].TryAdd(trans.Id, trans);
                    }
                }
            }
            catch (Exception ex)
            {
                result.Errors.TryAdd(filePath, Common.Log("could not add transaction: " + trans.Id + ", of isin: " + isin, ex));
            }
        }

        public static bool ParseDate(string fileLine, Transaction trans)
        {
            const string dateFormat = "dd.MM.yyyy";
            bool dateIsDefault = trans.Date.Equals(new DateTime(1, 1, 1));

            var mapIdentifierToIndex = new Dictionary<string, int>
            {
                { "Ausführungstag / -zeit", 3 },
                { "Schlusstag / -zeit", 3 },
                { "Letzte Fälligkeit", 2 },
                { "Valuta", 1 },
                { "Ex-Tag", 1 },
                { "Zahltag", 1 }
            };

            foreach (var pair in mapIdentifierToIndex)
            {
                if (fileLine.Contains(pair.Key))
                {
                    if (dateIsDefault)
                    {
                        trans.Date = SharesOrgaCommon.Convert.ToDate(fileLine.Split(null)[pair.Value], dateFormat);
                    }

                    return true;
                }
            }

            return false;
        }

        public void Share_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            var property = typeof(Share).GetProperty(e.PropertyName);
            if (HasLoaded && !property.CustomAttributes.Any(c => c.GetType() == typeof(XmlIgnoreAttribute)))
                SetDirty("Share property has changed: " + e.PropertyName);
        }

        public static bool TryParseType(string fileLine, Transaction trans)
        {
            bool typeIsDefault = trans.Type.Equals(TransType.Unknown);

            var mapIdentifierToIndex = new Dictionary<string, TransType>
            {
                { "Dividendengutschrift", TransType.Dividend },
                { "Ertragsgutschrift", TransType.Dividend },
                { "Wertpapierabrechnung Kauf", TransType.Buy },
                { "Wertpapier Eingang", TransType.SubRights },
                { "Wertpapierabrechnung Verkauf", TransType.Sell },
                { "Rückzahlung", TransType.Knockout },
                { "Einlösung", TransType.Knockout },
                { "Ertragsthesaurierung", TransType.Dividend }
            };

            foreach (var pair in mapIdentifierToIndex)
            {
                if (fileLine.Contains(pair.Key))
                {
                    if (typeIsDefault)
                        trans.Type = pair.Value;

                    return true;
                }
            }

            return false;
        }

        public void AddToGroup(Share share)
        {
            if (share == null)
                share = GetSelectedShare();

            if (share == null)
                MessageBox.Show("No share was selected.");
            else
            {
                int prevSelected = DataList.SelectedIndex;

                var setBase = new UiTemplates.AddToGroupDialog(share, ShareCollection, this);
                // @TODO might be obsolete due to property firing objectchanged
                if (setBase.HasChanges)
                {
                    SetDirty("UnderlyingBase has changed for " + share);
                    FireShareCollectionChanged();
                }

                DataList.SelectedIndex = prevSelected;
            }
        }

        public static ImportResult File2Transactions(string filePath, int countSeparator = 14, Encoding encoding = null)
        {
            var result = new ImportResult();
            try
            {
                Common.Log("importing " + filePath);
                string[] fileLines = File.ReadAllLines(filePath, encoding ?? Encoding.Default);

                // filter data and
                List<string[]> splittedLines = fileLines
                    .Select(line => line.Split(';'))
                    .Where(lineArray => lineArray.Length == countSeparator).ToList();

                var transactions = new List<Dictionary<IngDibaTransaction, string>>();
                for (int i = 1; i < splittedLines.Count(); i++)
                {
                    var tmp = new Dictionary<IngDibaTransaction, string>();
                    string[] entry = splittedLines[i];

                    foreach (IngDibaTransaction column in Enum.GetValues(typeof(IngDibaTransaction)))
                    {
                        string data = entry[(int)column];
                        tmp.Add(column, data.Trim('\'', '"'));
                    }
                    transactions.Add(tmp);
                }

                foreach (var transaction in transactions)
                {
                    try
                    {
                        string isin = transaction[IngDibaTransaction.Isin].ToUpper();

                        // get isin related share

                        var id = transaction[IngDibaTransaction.OrderNummer];
                        if (id.IndexOf('.') == -1)
                            id = id + ".001";

                        var trans = new Transaction
                        {
                            Amount = SharesOrgaCommon.Convert.ToInt(transaction[IngDibaTransaction.Stueck]),
                            Currency = transaction[IngDibaTransaction.Waehrung],
                            Date = SharesOrgaCommon.Convert.ToDate(transaction[IngDibaTransaction.AusfuehrungsDatum]),
                            ShareName = transaction[IngDibaTransaction.WertPapierName],
                            Rate = SharesOrgaCommon.Convert.ToDecimal(transaction[IngDibaTransaction.AusfuehrungsKurs]),
                            State = SharesOrgaCommon.Convert.ToState(transaction[IngDibaTransaction.Status]),
                            Type = SharesOrgaCommon.Convert.ToType(transaction[IngDibaTransaction.OrderArt]),
                            Id = id
                        };

                        result.Transactions.GetOrAdd(isin, new ConcurrentDictionary<string, Transaction>()).TryAdd(trans.Id, trans);
                    }
                    catch (Exception ex)
                    {
                        result.Errors.TryAdd(filePath, Common.Log("Could not add transaction:\n" +
                                                     string.Join(",", transaction.Values.ToList()), ex));
                    }
                }
            }
            catch (Exception ex)
            {
                Common.Log("Could not import file: " + filePath, ex);
            }

            return result;
        }

        public void FireShareCollectionChanged()
        {
            Common.Log("Firing collection changed");

            var groups = ShareCollection.Where(s => !string.IsNullOrEmpty(s.UnderlyingBase)).Select(s => s.UnderlyingBase).Distinct().OrderBy(g => g);
            // GroupsAvailable.Reset(groups);
            Share.UnderlayingBases.Reset(groups);

            FirePropertyChanged(nameof(ShareCollection));

            var grid = DataList;
            grid.Items.SortDescriptions.Clear();

            var cols = grid.Columns.ToList();
            cols.ForEach(col => col.SortDirection = null);

            // 1st sort by closed
            // 2nd sort by name
            var sortCol = cols.First(col => col.Header != null && col.Header.Equals("Closed"));
            grid.Items.SortDescriptions.Add(new SortDescription(sortCol.SortMemberPath, ListSortDirection.Ascending));
            sortCol.SortDirection = ListSortDirection.Ascending;
            sortCol = cols.First(col => col.Header != null && col.Header.Equals("Name"));
            grid.Items.SortDescriptions.Add(new SortDescription(sortCol.SortMemberPath, ListSortDirection.Ascending));
            sortCol.SortDirection = ListSortDirection.Ascending;
            grid.Items.Refresh();

            // sort transactions of each share by date?

            // grid.UpdateLayout();
        }

        public bool IfDupeRequestChange(bool valuesAreEqual, string valueName, object oldValue, object newValue, ref List<string> dupeReport)
        {
            if (!valuesAreEqual)
            {
                //if (valueName.Equals("Name")) return false;
                var dupeMsg = $"Different {valueName}\nOld:\t{oldValue}\nNew:\t{newValue}\n\n";

                var userAction = MessageBox.Show(
                    $"{dupeMsg}Overwrite old value with new value?\n{newValue}",
                    $"Dupe with different {valueName}",
                    MessageBoxButton.YesNoCancel, MessageBoxImage.Question,
                    MessageBoxResult.Yes);

                dupeReport.Add(dupeMsg);

                return (userAction.Equals(MessageBoxResult.Yes));
            }

            return false;
        }

        public void ImportManualTrans()
        {
            /*
         try{
            // verify values are logically correct
            Common.AssertEqual(trans.Fee < 300, true, "Fee is too high: " + trans.Fee);
            Common.AssertIsIn(trans.Type, TransType.Buy, TransType.Sell);
            Common.AssertStringLen(trans.Isin, 12, "Isin length unexpected");

            double calcInvest = -1;
            if (trans.Type.Equals(TransType.Buy)) {
               calcInvest = Math.Round(trans.Rate * trans.Amount + trans.Fee, 2);
            } else if (trans.Type.Equals(TransType.Sell)) {
               calcInvest = Math.Round(trans.Rate * trans.Amount - trans.Fee, 2);
            } else {
               // dividend? what to doooooo
            }

            // if (discount != null)
            //	calcInvest -= discount.Value;

            Common.AssertEqual(Math.Round(calcInvest, 2), trans.Invested, "invest not matching");
            var calcInvested = trans.Amount * trans.Rate - trans.Fee;
            Common.AssertEqual(trans.Invested, calcInvested);

            // create transaction object
            trans.Currency = "EUR";
            trans.State = TransState.Unknown;
            trans.ShareName = null;

            var importList = new Dictionary<string, Dictionary<string, Transaction>>();

            importList.Add(trans.Isin, new Dictionary<string, Transaction>());
            importList[trans.Isin].Add(trans.Id, trans);

            ImportTransaction(importList, result);
         }
         catch (Exception ex)
         {
            result.Errors.Add(Common.Log("could not add transaction: " + id + ", of isin: " + isin, ex));
         }
         */
        }

        /**
         * try to parse Date out of current line, primarily use "Ausführungstag" then "Valuta"
         */

        public void MarkAsPackage(Share share)
        {
            if (share == null)
                MessageBox.Show("No share was selected.");
            else
            {
                //TODO save packages automatically, but on import, dont save import automatically?!?!?
                int prevSelected = DataList.SelectedIndex;
                SetPackage_Clicked(null, null, share);
                DataList.SelectedIndex = prevSelected;
            }
        }

        public void SaveChanges(object sender = null, RoutedEventArgs e = null)
        {
            if (!HasChanges.Equals(Changes.NO))
            {
                Status = "#Saving changes...";

                try
                {
                    if (!File.Exists(XmlDataFile))
                    {
                        var sfd = new SaveFileDialog
                        {
                            CheckFileExists = false,
                            CheckPathExists = true,
                            DefaultExt = ".xml",
                            CreatePrompt = true,
                            OverwritePrompt = true,
                            Title = "Select data XML file:"
                        };
                        sfd.ShowDialog(this);

                        if (string.IsNullOrEmpty(sfd.FileName))
                        {
                            return;
                        }

                        XmlDataFile = sfd.FileName;
                        CONFIG.Set(CONFIG.XmlFilePath, XmlDataFile).Save();
                    }

                    IsEnabled = false;
                    var saving = Stopwatch.StartNew();

                    var sharesToSum = ShareCollection.AsEnumerable<Share>();
                    var unsoldTrans = sharesToSum.SelectMany(s => s.AllTransactions.Where(t => t.IsBuy && !t.SoldBy.Any())).ToList();
                    var openInvest = unsoldTrans.Sum(t => t.Invested);

                    var totalDividends = ShareCollection.Sum(s => s.DividendSaldo);
                    var totalPackageSaldo = ShareCollection.Sum(s => s.PackSaldo);

                    Xml.Serialize(new XmlSerializerStructure
                        {
                            Shares = ShareCollection.ToList(),
                            OpenInvest = openInvest,
                            WinLoss = (totalPackageSaldo)
                        },
                        XmlDataFile);
                    saving.Stop();
                    IsEnabled = true;

                    Status = "#Changes saved after " + saving.ElapsedMilliseconds + " ms";
                    HasChanges = Changes.NO;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(Common.Log("Error when saving", ex),
                        "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                return;
            }

            Status = "No changes to save";
        }

        public void SetDirty(string reason, Changes state = Changes.YES)
        {
            HasChanges = state;
            Dirtyness.Insert(0, reason);
        }

        public void SetStatus(string status, int showAfterTimeOut = 0, bool resetToDefaultAfter = true)
        {
            if (!resetToDefaultAfter)
                status = "#" + status;

            if (showAfterTimeOut > 0)
            {
                timer = new Common.Timer(showAfterTimeOut)
                {
                    Value = status
                };
                timer.Elapsed += ResetStatus;
                timer.Start();
            }
            else
            {
                Status = status;
            }
        }

        /// <summary>
        /// If selectedShares is set, display total of selection.
        /// If no selectedShares, then display total of all.
        /// </summary>
        /// <param name = "selectedShares"></param>
        public void UpdateStatusSummary(IEnumerable<Share> selectedShares = null)
        {
            try
            {
                if (selectedShares != null)
                {
                    UpdateStatusSummary(selectedShares.Cast<object>().Count(), selectedShares.Sum(pack => pack.Saldo), "Shares", true);
                }
                else
                {
                    IEnumerable<Share> sharesToSum = ShareCollection.AsEnumerable<Share>();
                    var unsoldTrans = sharesToSum.SelectMany(s => s.AllTransactions.Where(t => t.IsBuy && !t.SoldBy.Any())).ToList();
                    var openInvestedCash = unsoldTrans.Sum(t => t.Invested);
                    var totalDividends = sharesToSum.Sum(s => s.DividendSaldo);
                    var totalPackageSaldo = sharesToSum.Sum(s => s.PackSaldo);
                    var openShares = sharesToSum.Count(s => !s.IsClosed);

                    Summary = $"Open {openShares}, Invested {openInvestedCash:C0}, Dividends: {totalDividends:C0}, Win/Loss {totalPackageSaldo:C0}";
                    FirePropertyChanged(nameof(Summary));
                }
            }
            catch (Exception ex)
            {
                Common.Log("Exception during summary update", ex);
            }
        }

        public void UpdateStatusSummary(int count, decimal totalSaldo, string pluralItemText, bool selected = false)
        {
            try
            {
                Summary = (!selected) ? string.Format(pluralItemText + ": {0}, Total: {1:C}", count, totalSaldo)
                    : string.Format(pluralItemText + ": {0}/{1}, Selected Total: {2:C}", count, ShareCollection.Count, totalSaldo);
                FirePropertyChanged(nameof(Summary));
            }
            catch (Exception ex)
            {
                Common.Log("Exception during summary update", ex);
            }
        }

        public void UpdateStatusSummary(IEnumerable<Package> selectedPacks)
        {
            try
            {
                UpdateStatusSummary(selectedPacks.Cast<object>().Count(), selectedPacks.Sum(pack => pack.Saldo), "Packs");
            }
            catch (Exception ex)
            {
                Common.Log("Exception during summary update", ex);
            }
        }

        private static TextBlock AddTextBlock(TextAlignment align, string text, int row, int col, int maxlen = -1)
        {
            var uiElement = new TextBlock
            {
                FontSize = 10,
                Padding = new Thickness(2),
                VerticalAlignment = VerticalAlignment.Center
            };

            if (align.Equals(TextAlignment.Center))
                uiElement.FontWeight = FontWeights.Bold;

            uiElement.Margin = new Thickness(4, 2, 4, 2);
            uiElement.TextAlignment = align;

            if (maxlen != -1 && text.Length > maxlen)
            {
                uiElement.ToolTip = text;
                text = text.Substring(0, 20) + "...";
            }

            uiElement.Text = text;

            Grid.SetRow(uiElement, row);
            Grid.SetColumn(uiElement, col);
            return uiElement;
        }

        private void ContextMenu_Clicked(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;

            var contextMenu = SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<ContextMenu>(menuItem);
            /*
         DependencyObject parent = menuItem;
         while (parent != null && parent.GetType() != typeof(ContextMenu))
         {
            parent = VisualTreeHelper.GetParent(parent);
            if (parent == null)
            {
               Common.Log("could not find parent, last element was null");
               return;
            }
         }
         */
            if (contextMenu != null)
            {
                ///var contextMenu = parent as ContextMenu;

                /*
            if (contextMenu.PlacementTarget.GetType().ToString().Equals("System.Windows.Controls.TextBlock"))
               selectedText = (contextMenu.PlacementTarget as TextBlock).Text;
            else
               Common.Log("Placement target of context menu is not a textbox: "
                        + contextMenu.PlacementTarget.GetType().ToString());
            */

                var share = menuItem.DataContext as Share;
                var row = contextMenu.PlacementTarget as DataGridRow;

                switch (menuItem.Name)
                {
                    case "PredictWin":
                        var openSaldo = Math.Abs(share.OpenSaldo);
                        var amount = share.Amount;
                        var percentages = new List<decimal> { 0.0M, 1.0M, 1.5M, 2.0M, 3.0M, 5.0M, 7.5M, 10.0M, 12.0M };
                        var message = new StringBuilder();

                        message.AppendLine("Winnings by percentage:");
                        percentages.ForEach(percent =>
                        {
                            var newSaldo = SharesOrgaCommon.Common.MathRnd(openSaldo * (1 + percent / 100), 2);
                            var newSaldoRate = SharesOrgaCommon.Common.MathRnd(newSaldo / amount, 4);

                            message.Append($"{percent.ToString("0.0").PadLeft(4)}% => {newSaldo.ToString("C").PadLeft(10)}");
                            message.Append($": +{(newSaldo - openSaldo).ToString("0").PadLeft(7)} €");
                            message.Append($" -> {newSaldoRate.ToString("0.0000").PadLeft(10)} x {amount.ToString()}");
                            message.AppendLine("");

                        });

                        MessageBox.Show(message.ToString(), "Win-Calculations", MessageBoxButton.OK, MessageBoxImage.Information);

                        break;
                    case "CapitalAction":
                        if (MessageBoxResult.Yes == MessageBox.Show("Do you wish close this share and reopen an new position after a capital action (Kapitalmaßnahme)?", "Capital Action", MessageBoxButton.YesNo, MessageBoxImage.Question))
                        {
                            var newIsin = Common.RequestString("Enter new ISIN", this, "", "Enter new ISIN:");
                            if (newIsin?.Length != 12 || newIsin.Equals(share.Isin))
                            {
                                MessageBox.Show("Invalid ISIN, excected new 12 characters.", "Capital Action", MessageBoxButton.OK, MessageBoxImage.Exclamation);
                                return;
                            }

                            var newAmount = Common.RequestInt("Enter new amount", this, 1, share.Amount);
                            if (newAmount == null)
                            {
                                MessageBox.Show("Invalid Amount, expecting greater 0.", "Capital Action", MessageBoxButton.OK, MessageBoxImage.Exclamation);
                                return;
                            }

                            var newDate = Common.RequestDate("Enter date of action", this, DateTime.Now);
                            if (newDate == null || newDate.Value > DateTime.Today)
                            {
                                MessageBox.Show("Invalid Date, expecting before tomorrow.", "Capital Action", MessageBoxButton.OK, MessageBoxImage.Exclamation);
                                return;
                            }

                            var oldSaldo = Common.RequestDecimal("Enter left-over factional shares saldo", this, 0);
                            if (oldSaldo == null)
                            {
                                MessageBox.Show("Invalid saldo, expecting 0 or greater 0.", "Capital Action", MessageBoxButton.OK, MessageBoxImage.Exclamation);
                                return;
                            }

                            var newShare = share.CapitalAction(newIsin, newAmount.Value, newDate.Value, oldSaldo.Value);
                            if (newShare != null && share.IsClosed)
                            {
                                ShareCollection.Add(newShare);
                                MessageBox.Show("Share was closed. Capital action was successful.", "Capital Action", MessageBoxButton.OK, MessageBoxImage.Information);
                                FireShareCollectionChanged();
                            }
                        }
                        break;

                    case "CloseShare":
                        if (MessageBoxResult.Yes == MessageBox.Show("Do you wish to close this share and mark all open shares as sold?", "Close Share", MessageBoxButton.YesNo, MessageBoxImage.Question))
                        {
                            // request final value
                            var finalSaldo = Common.RequestDecimal("Enter final saldo", this, 0.00M);
                            if (finalSaldo == null)
                            {
                                MessageBox.Show("Invalid saldo", "Close Share", MessageBoxButton.OK, MessageBoxImage.Exclamation);
                                return;
                            }

                            var finalDate = Common.RequestDate("Enter date of closure", this, new DateTime());
                            if (finalDate == null)
                            {
                                MessageBox.Show("Invalid date", "Close Share", MessageBoxButton.OK, MessageBoxImage.Exclamation);
                                return;
                            }

                            var orderId = Common.RequestString("Order Id", this, "If there is an order id, enter it, otherwise leave blank or cancel.");
                            // create final transaction
                            share.Close(finalSaldo.Value, finalDate.Value, orderId);
                            if (share.IsClosed)
                            {
                                MessageBox.Show("Share was closed successfully.", "Close Share", MessageBoxButton.OK, MessageBoxImage.Information);
                                FireShareCollectionChanged();
                            }
                        }

                        break;

                    case "OpenUrl":
                        if (share.Url == "")
                            MessageBox.Show("No URL found");
                        else
                            Process.Start(share.Url);
                        break;

                    case nameof(AddToGroup):
                        AddToGroup(share);
                        break;

                    case "ResetPackages":
                        share.RemoveAllPackages();
                        Status = "All packaged transactions have been reset.";
                        break;

                    case "UpdatePackages":
                        share.UpdatePackages();
                        Status = "All packaged transactions have been updated.";
                        break;

                    case "CalcInvest":
                        double? newRate = Common.RequestDouble("New rate", this, 0.00, 9999.9);
                        if (newRate != null)
                        {
                            MessageBox.Show("New invest without fee:\n"
                                + (share.Amount * newRate.Value).ToString("0.00 €")
                                + "\nPrevious Invest:\n"
                                + share.Saldo.ToString("0.00 €"));
                        }
                        break;

                    case "RenameShare":
                        var textBox = SharesOrgaCommon.WpfHelper.TreeWalkerDownwards<TextBox>(row, "ShareName");
                        TextBox_MouseDoubleClick(textBox, null);
                        break;

                    case "SetPackage":
                        MarkAsPackage(share);
                        break;

                    case "CopyToClipboard":
                        var isin = (menuItem.DataContext as Share).Isin;
                        Clipboard.Clear();
                        Clipboard.SetDataObject(isin.ToString());
                        Status = $"\"{isin}\" copied successfully.";
                        break;

                    case "GetQuote":
                        var quote = new Quote(share.Isin).ByIngDiBa();

                        if (!quote.Errors.Any())
                        {
                            new GenPop().ShowQuoteResults(share, quote, this);
                        }
                        else
                        {
                            var tmp = new Popup("Errors", "Quote for " + share.Isin + ": " +
                                string.Join("\n", quote.Errors), this);
                        }
                        break;

                    default:
                        Common.Log("Could not find parent from context menu");
                        break;
                }
            }
            else
            {
                Common.Log("Could not find parent from context menu");
            }
        }

        private void ContextMenuMarkAsPackage_Click(object sender, RoutedEventArgs e)
        {
            var transDataGrid = (((MenuItem)e.OriginalSource).Parent as ContextMenu).PlacementTarget as DataGrid;
            var selectedTrans = transDataGrid.SelectedItems;
            var sellTrans = new List<Transaction>();
            var buyTrans = new List<Transaction>();
            foreach (Transaction trans in selectedTrans)
            {
                //TODO handle dividend
                if (trans.IsBuy)
                    buyTrans.Add(trans);
                else if (trans.IsSellOrKnockout)
                    sellTrans.Add(trans);
            }

            if (sellTrans.Count != 1)
            {
                MessageBox.Show(this, "Found " + sellTrans.Count + " sell transactions.\nA package can only contain 1 sell transaction", "Too much sell trans selected", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            else
            {
                buyTrans.ForEach(b => b.SoldBy.AddRange(sellTrans.Select(s => s.Id)));

                var amountSell = sellTrans.Single().SplitOrTotalAmount;
                var amountBuy = buyTrans.Sum(trans => trans.SplitOrTotalAmount);

                if (amountSell != amountBuy)
                    MessageBox.Show(this, $"Found {amountSell} sold, but {amountBuy} bought.\nA package must contain same amount in buy and sold shares.", "Sold share amount invalid", MessageBoxButton.OK, MessageBoxImage.Error);
                else
                {
                    SetStatus("Transactions bundled.");
                    // alternative fire collection changed, reopen details of share and display the bundled version
                    HasChanges = Changes.NOSTATUS;
                }
            }
        }

        private void DataList_DragEnter(object sender, DragEventArgs e)
        {
            e.Effects = DragDropEffects.Copy;
        }

        private void DataList_Drop(object sender, DragEventArgs e)
        {
            var files = (string[])e.Data.GetData("FileDrop");
            IEnumerable<string> list = files.ToList().Where(file => File.Exists(file) && file.EndsWith(".pdf", StringComparison.Ordinal));
            ImportTransPdf(list.ToList());
        }

        /// <summary>
        /// Trigger if UI of datagrid is loaded. Then grid is populated
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void DataList_Loaded(object sender, RoutedEventArgs e)
        {
            var isInitialLoad = DataList.Items.Count == 0;

            if (isInitialLoad)
            {
                Status = Common.Log("Loading grid...");

                try
                {
                    if (!File.Exists(XmlDataFile))
                    {
                        var ofd = new OpenFileDialog
                        {
                            CheckFileExists = true,
                            CheckPathExists = true,
                            DefaultExt = ".xml",
                            Multiselect = false,
                            Title = "Select data XML file:"
                        };

                        ofd.ShowDialog(this);

                        if (string.IsNullOrEmpty(ofd.FileName))
                        {
                            return;
                        }

                        XmlDataFile = ofd.FileName;
                        CONFIG.Set(CONFIG.XmlFilePath, XmlDataFile).Save();
                    }

                    var xmlDataObject = Xml.Deserialize<XmlSerializerStructure>(XmlDataFile);

                    ShareCollection.Clear();
                    foreach (var share in xmlDataObject.Shares)
                    {
                        ShareCollection.Add(share);
                        share.ReParentChildren();
                        share.PropertyChanged += Share_PropertyChanged;
                        share.UpdateShareSummary();
                    }

                    var sharesToSum = ShareCollection.AsEnumerable<Share>();
                    var unsoldTrans = sharesToSum.SelectMany(s => s.AllTransactions.Where(t => t.IsBuy && !t.SoldBy.Any())).ToList();
                    var openInvest = unsoldTrans.Sum(t => t.Invested);

                    var totalDividends = ShareCollection.Sum(s => s.DividendSaldo);
                    var totalPackageSaldo = ShareCollection.Sum(s => s.PackSaldo);

                    if (MathRnd(openInvest) != MathRnd(xmlDataObject.OpenInvest) || MathRnd(totalPackageSaldo) != MathRnd(xmlDataObject.WinLoss))
                    {
                        var msg = "The OpenSaldo and WinLoss of the selected data file does not equal the calculated OpenSaldo or Winloss.\n\n";
                        msg += $"OpenSaldo (Calculated/Stored):\n{openInvest} <-> {xmlDataObject.OpenInvest}\n";
                        msg += $"WinLoss (Calculated/Stored):\n{totalPackageSaldo} <-> {xmlDataObject.WinLoss}\n";
                        MessageBox.Show(msg, "Different Calculations", MessageBoxButton.OK, MessageBoxImage.Information);
                    }

                    UpdateStatusSummary();

                    Status = Common.Log("Ready.");
                    HasLoaded = true;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(Common.Log("Error when loading data grid", ex), "Exception", MessageBoxButton.OK, MessageBoxImage.Error);
                    Status = Common.Log("Error.");
                    HasLoaded = false;
                }
                finally
                {
                    FireShareCollectionChanged();
                }

            }
        }

        private void Debug_Show_Trans_Click(object sender, RoutedEventArgs e)
        {
            var transId = Common.ShowInputDialog("Enter transaction ID", "ID?");
            if (transId != null)
            {
                var trans = ShareCollection.SelectMany(s => s.AllTransactions).FirstOrDefault(t => t.Id.Contains(transId));
                var message = trans == null ? $"No transaction found with Id: {transId}" : trans.ToJson();
                var tmp = new Popup(message, $"Transaction {transId}", this);
            }
        }

        private void Debug_Show_Xml_Click(object sender, RoutedEventArgs e)
        {
            var xml = CONFIG.GetOrDefault(CONFIG.XmlFilePath, "");
            if (xml.Length > 0)
            {
                Process.Start(xml);
            }
        }

        private void Debug_Show_AppDataFile_Click(object sender, RoutedEventArgs e)
        {
            if (CONFIG.SettingsPath.Length > 0)
            {
                Process.Start("notepad.exe", CONFIG.SettingsPath);
            }
        }

        private void DebugProgram_Click(object sender, RoutedEventArgs e)
        {
            StartDebug();
        }

        private void ExitProgram_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void ExportDepot_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                AddExtension = true,
                CheckPathExists = true,
                FileName = Path.GetTempPath() + "depotexport.csv",
                Filter = "CSV files (*.csv)|*.csv",
                InitialDirectory = Path.GetTempPath(),
                Title = "Select file for export"
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            var format = CultureInfo.CreateSpecificCulture("de-DE");
            format.NumberFormat.CurrencyDecimalSeparator = ",";
            format.NumberFormat.CurrencyGroupSeparator = ".";
            format.NumberFormat.CurrencySymbol = "";
            format.NumberFormat.NumberDecimalSeparator = ",";
            format.NumberFormat.NumberGroupSeparator = ".";

            // header
            var csvLine = new List<string>();
            csvLine.Add("ISIN");
            csvLine.Add("Wertpapiername");
            csvLine.Add("Stück/Nominale");
            csvLine.Add("Einheitskennzeichen");
            csvLine.Add("Einstandskurs");
            csvLine.Add("Währung");
            csvLine.Add("Einstandswert");
            csvLine.Add("Währung");
            csvLine.Add("Bewertungskurs");
            csvLine.Add("Währung");
            csvLine.Add("Zeit");
            csvLine.Add("Handelsplatz");
            csvLine.Add("Kurswert");
            csvLine.Add("Währung");
            csvLine.Add("Gewinn/Verlust");
            csvLine.Add("Währung");
            csvLine.Add("Gewinn/Verlust (%)");

            var csvData = new List<string>();
            csvData.Add("\"" + string.Join("\";\"", csvLine) + "\"");

            // for csv export i required :D
            foreach (var share in ShareCollection.OrderBy(share => share.Isin).Where(share => !share.IsClosed))
            {
                csvLine.Clear();
                csvLine.Add(share.Isin);
                csvLine.Add(share.Name);
                csvLine.Add(share.Amount.ToString("N0", format));
                csvLine.Add("Stück");
                csvLine.Add(share.Rate.ToString("C", format).TrimEnd(' '));
                csvLine.Add("EUR");
                csvLine.Add("0,00");
                csvLine.Add("EUR");
                csvLine.Add("0,00");
                csvLine.Add("EUR");
                csvLine.Add("00:00 Uhr");
                csvLine.Add("Direkthandel");
                csvLine.Add("0,00");
                csvLine.Add("EUR");
                csvLine.Add("0,00");
                csvLine.Add("EUR");
                csvLine.Add("0,00%");
                csvData.Add("\"" + string.Join("\";\"", csvLine) + "\"");
            }

            if (File.Exists(dialog.FileName))
            {
                File.Delete(dialog.FileName);
            }

            using (TextWriter tw = new StreamWriter(dialog.FileName, false, Encoding.GetEncoding(1252)))
            {
                tw.WriteLine(string.Join("\n", csvData));
            }

            if (File.Exists(dialog.FileName))
            {
                MessageBox.Show("Depot was successfully exported", "CSV-Export");
            }
            else
            {
                MessageBox.Show("Depot was could NOT be successfully exported", "CSV-Export");
            }
        }

        /// <summary>
        /// TODO export bei AU000000PRW9 zeigt Rate 0.00
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ExportSharesJson_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                AddExtension = true,
                CheckPathExists = true,
                FileName = Path.GetTempPath() + "openshares.json",
                Filter = "JSON files (*.json)|*.json",
                InitialDirectory = Path.GetTempPath(),
                Title = "Select file for export"
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            var format = CultureInfo.CreateSpecificCulture("de-DE");
            format.NumberFormat.CurrencyDecimalSeparator = ".";
            format.NumberFormat.CurrencyGroupSeparator = "";
            format.NumberFormat.CurrencySymbol = "";
            format.NumberFormat.NumberDecimalSeparator = ".";
            format.NumberFormat.NumberGroupSeparator = "";

            var jsonArray = new JArray();
            foreach (var share in ShareCollection.OrderBy(share => share.Isin).Where(share => !share.IsClosed))
            {
                jsonArray.Add(new JObject(
                    new JProperty("Name", share.Name),
                    new JProperty("Isin", share.Isin),
                    new JProperty("Amount", share.Amount.ToString("N0", format)),
                    new JProperty("Rate", share.Rate.ToString("N5", format).TrimEnd(' ')))
                );
            }

            if (File.Exists(dialog.FileName))
            {
                File.Delete(dialog.FileName);
            }

            using (TextWriter tw = new StreamWriter(dialog.FileName, false, Encoding.UTF8))
            {
                tw.WriteLine(jsonArray);
            }

            if (File.Exists(dialog.FileName))
            {
                MessageBox.Show("JSON was successfully exported", "JSON Export");
            }
            else
            {
                MessageBox.Show("JSON was could NOT be successfully exported", "JSON Export");
            }
        }

        private void GetAllOpenBuys_Click(object sender, RoutedEventArgs e)
        {
            var builder = new StringBuilder();
            foreach (var share in ShareCollection.Where(s => !s.IsClosed))
            {
                builder.AppendLine($"{share.Isin} ({share.Name})");
                var totalAmount = 0;
                var totalInvest = 0.0M;

                foreach (Transaction trans in share.UnPackagedTrans)
                {
                    totalAmount += trans.Amount;
                    totalInvest += trans.Invested;
                    builder.AppendLine($"{trans.Invested.ToString().PadLeft(5, ' ')} = { trans.SplitOrTotalAmount} x {trans.Rate}");
                }

                builder.AppendLine("".PadRight(80, '-'));
                builder.AppendLine($"{totalInvest.ToString().PadLeft(5, ' ')} = {totalAmount} x {MathRnd(totalInvest / totalAmount, 3)}");
                builder.AppendLine("");
            }

            var path = Path.GetTempFileName() + ".txt";
            File.WriteAllText(path, builder.ToString());
            Process.Start(path);
        }

        private Share GetSelectedShare() => DataList.SelectedItem as Share;

        // selection klappt nicht richtig, nur wenn selection change,
        private List<Transaction> GetSelectedTransactions()
        {
            var transSelected = new List<Transaction>();
            var share = GetSelectedShare();
            // @TODO can be null -.- when transactions are selected using CTRL -.-
            // its gets unfocused

            if (share != null)
            {
                transSelected.AddRange(share.AllTransactions.Where(trans => trans.IsSelected));
            }
            else
            {
                MessageBox.Show("No share selection found", "internal error");
            }

            return transSelected;
        }

        /* Share static GroupsAvailable, fill initially
         * [ ] - initially set combobox content to UnderlyingBase
         * [ ] - handle drop-down changes via Click
         * [ ] - handle drop-down changes via keydown
         *
         *  if old item, update UnderlyingBase
         *  if new item, add to GroupsAvailable and update all comboboxes
         *      only update combobox with GroupsAvailable if the combobox is activated?
         */

        private bool UpdateGroupOfShare(ComboBox box)
        {
            var text = (box.IsDropDownOpen && box.SelectedValue != null) ? box.SelectedValue?.ToString() : box.Text?.Trim();
            var share = box.DataContext as Share;
            if (share.UnderlyingBase != null && share.UnderlyingBase.Equals($"{text}"))
            {
                share.UnderlyingBase = text;
                var newEntry = !GroupsAvailable.Any(entry => entry.ToLower().Trim() == text.ToLower());
                if (newEntry)
                {
                    GroupsAvailable.Add(text);
                }
                FireShareCollectionChanged();
                return true;
            }
            return false;
        }

        private void GroupSelectedChange(object sender, SelectionChangedEventArgs evt)
        {
            return;
#pragma warning disable CS0162 // Unreachable code detected
            if (UpdateGroupOfShare(sender as ComboBox))
#pragma warning restore CS0162 // Unreachable code detected
            {
                SetDirty("New group was added via SelectionChange on group dropdown");
            }
        }

        private void GroupSelectedChange_KeyDown(object sender, KeyEventArgs e)
        {
            return;
#pragma warning disable CS0162 // Unreachable code detected
            if (e.Key.Equals(Key.Enter) || e.Key.Equals(Key.Return))
#pragma warning restore CS0162 // Unreachable code detected
            {
                if (UpdateGroupOfShare(sender as ComboBox))
                {
                    SetDirty("New group was added via Return on group dropdown");
                }
            }
        }

        private void GroupSelectLostFocus(object sender, RoutedEventArgs e)
        {
            return;
#pragma warning disable CS0162 // Unreachable code detected
            Common.Log("GroupSelectLostFocus...");
#pragma warning restore CS0162 // Unreachable code detected
            var prvValue = ((e.Source as Control)?.DataContext as Share)?.UnderlyingBase;
            var nowValue = (sender as ComboBox).Text;
            if (prvValue == nowValue)
                return;
        }

        private void GroupSelectSourceUpdate(object sender, DataTransferEventArgs e)
        {
        }

        private void GroupSelectTargetUpdate(object sender, DataTransferEventArgs e)
        {
        }

        private void Highlight_Click(object sender, RoutedEventArgs e)
        {
            var textBox = SharesOrgaCommon.WpfHelper.FindParentFromContextMenu<ContextMenu>(sender as MenuItem).PlacementTarget as TextBox;
            textBox.Background = System.Windows.Media.Brushes.Orange;
        }

        private void ImportDepotCsv_Click(object sender, RoutedEventArgs e)
        {
            var prevPath = CONFIG.GetOrDefault(CONFIG.LastPathImport, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));

            var openFileDialog = new OpenFileDialog
            {
                Filter = GetText.ImportDepotCsvFileType,
                Title = GetText.ImportDepotCsvTitle,
                Multiselect = true,
                RestoreDirectory = true,
                InitialDirectory = prevPath ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
            };

            if (openFileDialog.ShowDialog(this) != true)
            {
                Common.Log("dialog was not confirmed");
                return;
            }

            var fileNames = openFileDialog.FileNames;

            if (fileNames.Length == 0)
            {
                Common.Log("no files selected for import");
                return;
            }

            var lastPath = Path.GetDirectoryName(fileNames[0]);
            if (!prevPath.Equals(lastPath))
                CONFIG.Set(CONFIG.LastPathImport, lastPath).Save();

            for (int i = 0; i < fileNames.Length; i++)
            {
                var fileName = fileNames[i];
                var result = File2Transactions(fileName);
                ImportTransaction(result);

                var html = "";

                html += "<table>";
                html += "<tr>";
                html += $"<td>total: {result.TotalTransactions}</td>";
                html += $"<td>new: {result.Added.Count}</td>";
                html += $"<td>changed: {result.Modified.Count}</td>";
                html += $"<td>duplicates: {result.Dupes.Count}</td>";
                html += $"<td>errorneous: {result.Errors.Count}</td>";
                html += "</tr>";

                html += "<tr>";
                html += $"<td></td>";
                html += $"<td>{string.Join("<br>", result.Added)}</td>";
                html += $"<td>{string.Join("<br>", result.Modified)}</td>";
                html += $"<td>{string.Join("<br>", result.Dupes)}</td>";
                html += $"<td>{string.Join("<br>", result.Errors)}</td>";
                html += "</tr>";

                if (result.Added.Count > 0)
                    SetDirty("Imported transaction");
                if (result.Modified.Count > 0)
                    SetDirty("Modified transaction");

                new Common.Popup(this).Html($"Imported PDF ({i + 1}/{fileNames.Length}: {Path.GetFileName(fileName)})", html);

                // back up imported file
                var importFileBackup = Settings.AppFolder + "Imported\\" + Path.GetFileName(fileName);
                SharesOrgaCommon.FileUtils.SafeCopy(fileName, importFileBackup, false);
            }

            if (!HasChanges.Equals(Changes.NO))
            {
                FireShareCollectionChanged();
                UpdateStatusSummary();
            }
        }

        private void ImportTransaction(ImportResult result)
        {
            foreach (KeyValuePair<string, ConcurrentDictionary<string, Dividend>> toImport in result.Dividends)
            {
                var isin = toImport.Key;
                var share = ShareCollection.FirstOrDefault(s => s.Isin.Equals(isin));
                if (share == null)
                {
                    // isin is new, create share object and add all transactions
                    Common.Log($"found new share {isin}, creating and adding new transactions");
                    share = new Share { Isin = isin };
                    foreach (var trans in toImport.Value)
                    {
                        if (string.IsNullOrEmpty(share.Name))
                        {
                            share.Name = Common.RequestString($"Enter Name", this, trans.Value.ShareName, $"For {isin}:");
                            if (string.IsNullOrEmpty(share.Name))
                            {
                                share.Name = trans.Value.ShareName;
                            }
                        }

                        result.Added.Add(trans.Value);
                        trans.Value.Parent = share;
                        share.Dividends.Add(trans.Value);


                    }

                    share.UpdateShareSummary();
                    ShareCollection.Add(share);
                }

                // check if dividends exist that are not "hashed"
                foreach (var div in share.Dividends.Where(div => div.Id == ""))
                {
                    div.Id = "div." + div.Hash;
                }

                Common.Log("found old share, checking dupes");
                foreach (var newDivForIsin in toImport.Value)
                {
                    var orderIdToImport = newDivForIsin.Key;
                    var dividendForImport = newDivForIsin.Value;

                    var duplicateTrans = share.Dividends.FirstOrDefault(d => d.Hash.Equals(newDivForIsin.Value.Hash));
                    if (duplicateTrans != null)
                    {
                        duplicateTrans.Errors.Add("Transaction already exists");
                        result.Dupes.Add(duplicateTrans);
                    }
                    else
                    {
                        dividendForImport.ShareName = share.Name;
                        result.Added.Add(dividendForImport);
                        Common.Log("no dividend {0} found stored for isin {1}", new object[] {
                                       orderIdToImport,
                                       share.Isin
                                    });
                        dividendForImport.Parent = share;
                        share.Dividends.Add(dividendForImport);
                        share.UpdateShareSummary();
                    }
                }
            }

            foreach (KeyValuePair<string, ConcurrentDictionary<string, Transaction>> toImport in result.Transactions)
            {
                var isin = toImport.Key;

                var share = ShareCollection.FirstOrDefault(s => s.Isin.Equals(isin));
                // check if isin exists in collection
                if (share == null)
                {
                    // isin is new, create share object and add all transactions
                    Common.Log("found new share " + isin + ", creating and adding new transactions");
                    share = new Share { Isin = isin };
                    foreach (var trans in toImport.Value)
                    {
                        result.Added.Add(trans.Value);
                        trans.Value.Parent = share;
                        share.Transactions.Add(trans.Value);

                        if (string.IsNullOrEmpty(share.Name))
                        {
                            share.Name = Common.RequestString($"Enter Name", this, trans.Value.ShareName, $"For {isin}:");
                            if (string.IsNullOrEmpty(share.Name))
                            {
                                share.Name = trans.Value.ShareName;
                            }
                        }
                    }

                    share.UpdateShareSummary();
                    ShareCollection.Add(share);
                }
                // isin is old, check for dupes
                else
                {
                    Common.Log("found old share, checking dupes");
                    foreach (var newTranForIsin in toImport.Value)
                    {
                        var orderIdToImport = newTranForIsin.Key;
                        var transactionForImport = newTranForIsin.Value;

                        // handle duplicate dividends
                        if (newTranForIsin.Value.IsDividend)
                        {
                            var duplicateTrans = share.Dividends.FirstOrDefault(d => d.Hash.Equals(newTranForIsin.Value.Hash));
                            if (duplicateTrans != null)
                            {
                                duplicateTrans.Errors.Add("Transaction already exists");
                                result.Dupes.Add(duplicateTrans);
                            }
                            else
                            {
                                transactionForImport.ShareName = share.Name;
                                result.Added.Add(transactionForImport);
                                Common.Log("no dividend {0} found stored for isin {1}", new object[] {
                                        orderIdToImport,
                                        share.Isin
                                       });
                                transactionForImport.Parent = share;
                                share.Dividends.Add(new Dividend(transactionForImport));
                                share.UpdateShareSummary();
                            }
                            continue;
                        }

                        if (share.Transactions.Any(t => t.Id == orderIdToImport))
                        {
                            var dupeReport = new List<string>();
                            var transactionStored = share.GetTransById(orderIdToImport);

                            var ratesEqual = Math.Abs(transactionForImport.Rate - transactionStored.Rate) == 0;
                            if (IfDupeRequestChange(ratesEqual, "Rate",
                               transactionStored.Rate, transactionForImport.Rate, ref dupeReport))
                            {
                                transactionStored.Rate = transactionForImport.Rate;
                                share.UpdateShareSummary();
                                if (!result.Modified.Any(t => t.Id.Equals(transactionForImport.Id)))
                                    result.Modified.Add(transactionForImport);
                            }
                            // check if full dupe
                            else if (!ratesEqual)
                            {
                                dupeReport.Add($"Rate differs\nOld: {transactionStored.Rate}, New: {transactionForImport.Rate}\n\n");
                            }

                            var dateDiff = transactionStored.Date.CompareTo(transactionForImport.Date);
                            if (dateDiff != 0)
                            {
                                // if import date is older as stored -> store
                                var updateDate = (dateDiff == 1);
                                if (!updateDate)
                                {
                                    var dateText = Common.Log("Old date {0}, new date {1}", new[] { transactionStored.DateAsString,
                                        transactionForImport.DateAsString });
                                    var answer = MessageBox.Show("Transaction exists, but with older date. Use new Date?\n" + dateText,
                                        "Transactions differ in date", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes);
                                    updateDate = answer.Equals(MessageBoxResult.Yes);
                                }

                                if (updateDate)
                                {
                                    var transStored = share.GetTransById(transactionForImport.Id);
                                    dupeReport.Add($"Date differs\nOld: {transactionForImport.DateAsString}, New: {transactionStored.DateAsString}\n\n");
                                    transStored.Date = transactionForImport.Date;
                                    if (!result.Modified.Any(t => t.Id.Equals(transactionForImport.Id)))
                                        result.Modified.Add(transactionForImport);
                                }
                                else
                                {
                                    dupeReport.Add($"Date differs\nOld: {transactionForImport.DateAsString}, New: {transactionStored.DateAsString}\n\n");
                                }
                            }

                            if (Math.Abs(transactionForImport.Invested - transactionStored.Invested) > 0)
                            {
                                dupeReport.Add($"Invested differs\nOld: {transactionForImport.Invested:C}, New: {transactionStored.Invested:C}\n\n");
                            }

                            if (Math.Abs(transactionForImport.Amount - transactionStored.Amount) > 0)
                            {
                                dupeReport.Add($"Amount differs\nOld: {transactionForImport.Amount}, New: {transactionStored.Amount}\n\n");
                            }

                            if (transactionForImport.Type != transactionStored.Type)
                            {
                                dupeReport.Add($"Type differs\nOld: {transactionForImport.Type}, New: {transactionStored.Type}\n\n");
                            }

                            if (IfDupeRequestChange(Math.Abs(transactionForImport.Fee - transactionStored.Fee) == 0, "Fee", "" + transactionStored.Fee, "" + transactionForImport.Fee, ref dupeReport))
                            {
                                var transStored = share.GetTransById(transactionForImport.Id);
                                transStored.Fee = transactionForImport.Fee;
                                share.UpdateShareSummary();
                                if (!result.Modified.Any(t => t.Id.Equals(transactionForImport.Id)))
                                    result.Modified.Add(transactionForImport);
                            }

                            /* Too annoying and never used anyway
                            if (IfDupeRequestChange(transactionForImport.ShareName.Equals(share.Name), "Name", share.Name, transactionForImport.ShareName, ref dupeReport))
                            {
                                share.Name = transactionForImport.ShareName;
                                share.UpdateShareSummary();
                                if (!result.Modified.Any(t => t.Id.Equals(transactionForImport.Id)))
                                    result.Modified.Add(transactionForImport);
                            }
                            */

                            transactionForImport.Errors.Add("Transaction already exists");
                            if (dupeReport.Count == 0)
                            {
                                var msg = Common.Log("found order {0} already stored for isin {1} and 100% dupe", new object[] {
                                            orderIdToImport, share.Isin });
                                transactionForImport.Errors.Add(msg);
                            }
                            else
                            {
                                var msg = Common.Log("found order {0} already stored for isin {1} but NOT 100% dupe", new object[] {
                                            orderIdToImport, share.Isin}) + "\n" + string.Join("\n   ", dupeReport);
                                transactionForImport.Errors.Add(msg);
                            }
                            result.Dupes.Add(transactionForImport);
                        }
                        else
                        {
                            result.Added.Add(transactionForImport);
                            Common.Log($"no order {orderIdToImport} found stored for isin {share.Isin}");
                            transactionForImport.Parent = share;
                            transactionForImport.ShareName = share.Name;
                            share.Transactions.Add(transactionForImport);
                            share.UpdateShareSummary();
                        }
                    }
                }
            }
        }

        private static ImportResult RunPdf2Text(ref ImportResult result, FileInfo pdf2text, String tempFilePath)
        {
            var pdf2textProcessInfo = new ProcessStartInfo(pdf2text.FullName)
            {
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                Arguments = $"-raw \"{tempFilePath}\"",
                WorkingDirectory = Path.GetDirectoryName(tempFilePath)
            };

            String stderr = "", stdout = "";
            var convertedFilePath = tempFilePath.Replace(".pdf", ".txt");
            using (Process pdf2textProcess = new Process())
            {
                pdf2textProcess.StartInfo = pdf2textProcessInfo;
                if (pdf2textProcess.Start())
                {
                    DebugWriteLine($"{pdf2textProcess.Id} starting pdf2text: {pdf2textProcessInfo.FileName + " " + pdf2textProcessInfo.Arguments}.");
                    pdf2textProcess.ErrorDataReceived += (sender, e) => { stderr += e.Data; };
                    pdf2textProcess.OutputDataReceived += (sender, e) => { stdout += e.Data; };
                    pdf2textProcess.BeginErrorReadLine();
                    pdf2textProcess.BeginOutputReadLine();
                    if (!pdf2textProcess.WaitForExit(11000))
                    {
                        throw new TimeoutException($"{pdf2textProcess.Id} pdf2text timeout for file: {tempFilePath} and process {pdf2textProcessInfo.FileName + " " + pdf2textProcessInfo.Arguments}");
                    }
                    if (pdf2textProcess.ExitCode == 1)
                    {
                        DebugWriteLine($"{pdf2textProcess.Id} ExitCode is 1, pdf2text did not exit cleanly.");
                    }
                }
                else
                {
                    DebugWriteLine($"{pdf2textProcess.Id} pdf2text process didn't start with: " + pdf2textProcessInfo.FileName + " " + pdf2textProcessInfo.Arguments);
                    result.Errors.TryAdd("pdf2text process didn't start with: " + pdf2textProcessInfo.FileName + " " + pdf2textProcessInfo.Arguments, null);
                }

                if (stderr.Length > 0)
                {
                    DebugWriteLine($"{pdf2textProcess.Id} pdf2text encountered an error: " + stderr);
                    result.Errors.TryAdd("pdf2text encountered an error: " + stderr, null);
                }

                if (stdout.Length > 0)
                {
                    DebugWriteLine($"{pdf2textProcess.Id} pdf2text output: " + stdout);
                    result.Logging.Add("pdf2text output: " + stdout);
                }

                if (!File.Exists(convertedFilePath))
                {
                    DebugWriteLine($"{pdf2textProcess.Id} pdf2text process didn't create converted .txt:\n" + convertedFilePath + " for:\n" + tempFilePath + ", as process:\n" + pdf2textProcessInfo.FileName + " " + pdf2textProcessInfo.Arguments);
                    result.Errors.TryAdd("pdf2text process didn't create converted .txt (" + convertedFilePath + ") for: " + tempFilePath + ", as process: " + pdf2textProcessInfo.FileName + " " + pdf2textProcessInfo.Arguments, null);
                }
            }
            return result;
        }

        private static ImportResult ParseFilesToResult(List<string> fileNames)
        {
            var result = new ImportResult();

            var pdf2textInfo = new FileInfo(".\\Tools\\pdftotext.exe");
            if (!pdf2textInfo.Exists)
            {
                MessageBox.Show(Common.Log("Cannot continue without pdf2text which was not found at: " + pdf2textInfo.FullName),
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return result;
            }
            else if (fileNames.Count == 0)
            {
                Common.Log("no files selected for import");
                return result;
            }

            Parallel.ForEach(fileNames, fileName =>
            {
                //foreach (var fileName in fileNames)
                //{
                var tempFilePath = Path.GetTempPath() + Path.GetFileName(fileName);
                var convertedFilePath = tempFilePath.Replace(".pdf", ".txt");

                if (!new FileInfo(fileName).CopyTo(tempFilePath, true).Exists)
                {
                    result.Errors.TryAdd(Common.Log("could not copy file: " + fileName + ", to: " + tempFilePath), null);
                }
                else
                {
                    RunPdf2Text(ref result, pdf2textInfo, tempFilePath);

                    if (File.Exists(convertedFilePath))
                    {
                        var importFileBackup = Settings.AppFolder + "Imported\\" + Path.GetFileName(fileName);

                        // store transactions by isin in result.Transactions dictionary
                        ConvertedPdf2Transaction(ref result, convertedFilePath, importFileBackup);
                        // back up imported file
                        SharesOrgaCommon.FileUtils.SafeCopy(fileName, importFileBackup, false);
                    }
                }
            });

            fileNames.ForEach(fileName =>
            {
                var tempFilePath = Path.GetTempPath() + Path.GetFileName(fileName);
                var convertedFilePath = tempFilePath.Replace(".pdf", ".txt");
                if (File.Exists(tempFilePath))
                    File.Delete(tempFilePath);
                if (File.Exists(convertedFilePath))
                    File.Delete(convertedFilePath);
            });

            Common.Log(result.Logging);
            Common.Log(result.Errors.Keys.ToList());
            return result;
        }

        /// <summary>
        /// 2013 - 116 PDF's 3800-4000ms
        /// </summary>
        /// <param name="fileNames"></param>
        private void ImportTransPdf(List<string> fileNames)
        {
            var result = ParseFilesToResult(fileNames);

            ImportTransaction(result);

            var header = new List<String> { "Isin / Name", "Id", "Type", "Amount x Rate", "Saldo" };

            var map = new Dictionary<String, List<ITransaction>>();
            map.Add($"New ({result.Added.Count})", result.Added);
            map.Add($"Changed ({result.Modified.Count})", result.Modified);
            map.Add($"Duplicates ({result.Dupes.Count})", result.Dupes);

            var html = new StringBuilder();

            html.Append("<table width='90%'>");

            foreach (var set in map)
            {
                html.Append($"<tr><th class='header' style='align:left;' colspan='5'>{set.Key}</th></tr>");
                html.Append("<tr>");
                header.ForEach(h => html.Append($"<td>{h}</td>"));
                html.Append("</tr>");

                if (!set.Value.Any())
                {
                    html.Append("<tr class='row'><td>-</td><td>-</td><td>-</td><td>- x -,--</td><td class='right'>----,--</td></tr>");
                }
                else
                {
                    set.Value.ForEach(t =>
                        {
                            html.Append("<tr class='row'>");
                            html.Append($"<td>{t.Isin} ({t.ShareName})");
                            if (t.Errors.Any())
                            {
                                html.Append($"<br><span class='warn'>{string.Join(", ", t.Errors)}</span>");
                            }
                            html.Append($"</td>");
                            html.Append($"<td>{t.Id}</td><td>{t.Type}</td><td>{t.Amount} x {t.Rate}</td>");
                            html.Append($"<td class='right'>{t.Invested}</td>");
                            html.Append("</tr>");
                        }
                    );
                }
            }

            html.Append($"<tr><th class='header' colspan='5'>Errors ({result.Errors.Count})</th></tr>");
            result.Errors.Keys.ToList().ForEach(f =>
                {
                    var msg = result.Errors[f];
                    html.Append("<tr class='row'>");
                    html.Append($"<td colspan='5'>{msg}<br><a href='{f}'>{f}</a></td>");
                    html.Append("</tr>");
                }
            );

            if (!result.Errors.Keys.Any())
            {
                html.Append("<tr class='row'><td colspan='5'>-</td></tr>");
            }

            html.Append("</table>");

            if (result.Added.Count > 0)
                SetDirty("Imported transaction");
            if (result.Modified.Count > 0)
                SetDirty("Modified transaction");

            new Common.Popup(this).Html($"Imported {fileNames.Count} PDF(s)", html.ToString());

            if (!HasChanges.Equals(Changes.NO))
            {
                FireShareCollectionChanged();
                UpdateStatusSummary();
            }

            // request to bundle transactions if unpackaged sell was included
            var addedSellTrans = result.Added.Where(trans => trans.IsSellOrKnockout);
            if (addedSellTrans.Any() && MessageBox.Show("Unpackaged sell transactions imported,\ndo you want to open bundle dialog?",
                "Unbundled Sell", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes)
                .Equals(MessageBoxResult.Yes))
            {
                addedSellTrans.Select(trans => trans.Parent).Distinct().ToList()
                    .ForEach(parent => MarkAsPackage(parent as Share));
            }
        }

        private void LoadXml_Click(object sender, RoutedEventArgs e)
        {
            RequestSaveOnChanges();

            if (MessageBox.Show("Do you wish to load another data XML?",
                "Load different XML", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes)
                .Equals(MessageBoxResult.Yes))
            {
                var openFileDialog = new OpenFileDialog
                {
                    Filter = "data file (*.xml)|*.xml",
                    Title = "Please select data xml",
                    Multiselect = false,
                    RestoreDirectory = true,
                    InitialDirectory = XmlDataFile
                };

                if (openFileDialog.ShowDialog(this) == true)
                {
                    XmlDataFile = openFileDialog.FileName;
                    if (!File.Exists(XmlDataFile))
                    {
                        MessageBox.Show($"File {XmlDataFile} was not found", "Error loading data", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                    else
                    {
                        Common.Log("loading settings: " + XmlDataFile);
                        ShareCollection.Clear();
                        FireShareCollectionChanged();
                        HasLoaded = false;
                        DataList_Loaded(sender, e);

                        if (MessageBox.Show("Do you wish to make the current data XML the default data XML?",
                            "Set default XML", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes)
                            .Equals(MessageBoxResult.Yes))
                        {
                            CONFIG.Set(CONFIG.XmlFilePath, XmlDataFile).Save();
                        }
                    }
                }
            }
        }

        private void ImportTransPdf_Click(object sender, RoutedEventArgs e)
        {
            var prevPath = CONFIG.GetOrDefault(CONFIG.LastPathImport, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));

            while (prevPath != null && !Directory.Exists(prevPath) && !prevPath.Equals(Path.GetPathRoot(prevPath)))
            {
                prevPath = Path.GetFullPath(Path.Combine(prevPath, ".."));
            }

            var openFileDialog = new OpenFileDialog
            {
                Filter = GetText.ImportDepotPdfFileType,
                Title = GetText.ImportDepotPdfTitle,
                Multiselect = true,
                RestoreDirectory = true,
                InitialDirectory = prevPath ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
            };

            if (openFileDialog.ShowDialog(this) != true)
            {
                Common.Log("dialog was not confirmed");
                return;
            }

            var fileNames = openFileDialog.FileNames;
            if (fileNames.Length > 0)
            {
                var lastPath = Path.GetDirectoryName(fileNames[0]);
                if (prevPath == null || !prevPath.Equals(lastPath))
                    CONFIG.Set(CONFIG.LastPathImport, lastPath).Save();
            }

            ImportTransPdf(fileNames.ToList());
        }

        private void RequestSaveOnChanges(CancelEventArgs e = null)
        {
            if (!HasChanges.Equals(Changes.NO))
            {
                Common.Log("Unsaved changes, request discard confirmation");
                var userAction = MessageBox.Show("It seems you have unsaved changes, do you wish to save them", "Save before exit",
                                                 MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel, MessageBoxOptions.DefaultDesktopOnly);

                if (userAction.Equals(MessageBoxResult.Cancel) && e != null)
                {
                    e.Cancel = true;
                }
                else if (userAction.Equals(MessageBoxResult.Yes))
                {
                    SaveChanges();
                }
            }
        }

        private void MainForm_Closing(object sender, CancelEventArgs e)
        {
            RequestSaveOnChanges(e);
            Common.Log("app is exiting");
        }

        private void MarkUnsaved_Click(object sender, RoutedEventArgs e)
        {
            SetDirty("Manual triggered");
        }

        public static Dictionary<string, GetCurrentRates.Quote> QuoteShares(params Share[] shares) => QuoteShares(new List<Share>(shares));

        public static Dictionary<string, GetCurrentRates.Quote> QuoteShares(List<Share> shares)
        {
            var request = new Dictionary<string, string>();

            foreach (var share in shares)
                request.Add(share.Isin, (share.Url == "") ? null : share.Url);

            var responses = GetCurrentRates.Quote.GetQuotes(request);

            var errors = responses.SelectMany(r => r.Value.Errors);
            if (errors.Any())
            {
                MessageBox.Show(string.Join("\n - ", errors), "Could not quote all shares");
            }

            foreach (var response in responses)
            {
                var quote = response.Value;
                var share = shares.Single(s => s.Isin.Equals(response.Key));

                if (!quote.Errors.Any())
                {
                    // fallback for exchange priority first tradegate then check for others if known don't exist use first given
                    var rate = quote.Rates.FirstOrDefault(r => r.Exchange.Contains("Direkthandel"));
                    if (rate == null)
                        rate = quote.Rates.FirstOrDefault(r => r.Exchange.Contains("Frankfurt"));
                    if (rate == null)
                        rate = quote.Rates.FirstOrDefault(r => r.Exchange.Contains("Stuttgart"));
                    if (rate == null)
                        rate = quote.Rates.FirstOrDefault();

                    //share.MarketValString = Common.Convert.ToDecimal(rate.Ask);

                    if (share.Url != quote.Url)
                    {
                        share.Url = quote.Url;
                        share.FirePropertyChanged("Url");
                        share.FirePropertyChanged("HasUrl");
                    }

                    if (share.MarketValRate != rate.Bid)
                    {
                        share.MarketValRate = rate.Bid;
                        share.MarketValDate = DateTime.Now;
                        share.FirePropertyChanged("WinLoss");
                        share.FirePropertyChanged("MarketValRate");
                        share.FirePropertyChanged("MarketValDate");
                        share.FirePropertyChanged("WinLossTotal");
                    }
                }

                //share.FirePropertyChanged("MarketValString");
            }

            return responses;
        }

        private void QuoteByTradegateButton_Click(object sender, RoutedEventArgs e)
        {
            (sender as Button).IsEnabled = false;
            object prevCap = (sender as Button).Content;
            (sender as Button).Content = "quoting...";
            var share = (sender as Button).DataContext as Share;
            //share.FirePropertyChanged("MarketValString");

            QuoteShares(share);
            Status = "Quote(s) received.";

            (sender as Button).Content = prevCap;
            (sender as Button).IsEnabled = true;
        }

        private void RefreshMarketVal_Click(object sender, MouseButtonEventArgs e)
        {
            (sender as TextBlock).IsEnabled = false;
            var share = (sender as TextBlock).DataContext as Share;
            //share.MarketValString = "<quoting>";
            //share.FirePropertyChanged("MarketValString");

            //TODO immplement marketval
            var quoting = new Quote(share.Isin);
            var quote = quoting.ByTradegate();
            if (quote.Errors.Any())
            {
                MessageBox.Show("could not quote due to: " + string.Join("\n", quote.Errors));
                //share.MarketValString = "-.-- €";
            }
            else
            {
                //share.MarketValString = Common.Convert.ToCurrency(quote.Ask);
            }

            /*
         quote = quoting.QuoteByIngDiba(share.Isin);
         if (quote.Error.Any())
         {
            MessageBox.Show("could not quote due to: " + string.Join("\n", quote.Error));
         }
         */

            Status = "Quote finished after: " + quote.Duration + " msec";

            share.MarketValRate = quote.Ask;
            share.FirePropertyChanged("MarketVal");
            share.FirePropertyChanged("WinLoss");
            //share.FirePropertyChanged("MarketValString");
            (sender as TextBlock).IsEnabled = true;
        }

        private void SearchBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            var textBox = sender as TextBox;
            textBox.Foreground = new SolidColorBrush(Colors.Black);
            if (textBox.Text.Equals(AutomationProperties.GetAutomationId(textBox)))
                textBox.Text = "";
        }

        private void SearchBox_LostFocus(object sender, RoutedEventArgs e)
        {
            var textBox = sender as TextBox;
            string lookup = textBox.Text;
            string defaultText = AutomationProperties.GetAutomationId(textBox);

            if (lookup == "")
            {
                textBox.Foreground = new SolidColorBrush(Colors.LightGray);
                textBox.Text = defaultText;
            }
            else if (!lookup.Equals(defaultText))
            {
                DataList.UnselectAll();
                // filter - ItemCollection rows = DataList.ItemContainerGenerator.ContainerFromItem;
                textBox.Foreground = new SolidColorBrush(Colors.Black);

                foreach (var item in DataList.ItemsSource)
                {
                    var share = item as Share;
                    if (share.Name.ToLower().Contains(lookup.ToLower()) || share.Isin.ToLower().Contains(lookup.ToLower()))
                    {
                        DataList.ScrollIntoView(item);
                        var row = (DataGridRow)DataList.ItemContainerGenerator.ContainerFromItem(item);
                        if (row != null)
                            row.IsSelected = true;
                        else
                            Status = "Error: row null - cannot highlight";
                        return;
                    }
                }

                Status = $"{lookup} was not found.";
            }
        }

        private void SearchBoxFilter_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key.Equals(Key.Return) || e.Key.Equals(Key.Enter) || e.Key.Equals(Key.Tab))
            {
                DataList.Focus();
            }
            else if (e.Key.Equals(Key.Escape))
            {
                var textBox = sender as TextBox;
                textBox.Foreground = new SolidColorBrush(Colors.LightGray);
                textBox.Text = AutomationProperties.GetAutomationId(textBox);
                DataList.Focus();
            }
        }

        private void SetPackage_Clicked(object sender, RoutedEventArgs e)
        {
            SetPackage_Clicked(sender, e, null);
        }

        private void SetPackage_Clicked(object sender, RoutedEventArgs e, Share share)
        {
            if (share == null)
            {
                if (sender.GetType() == typeof(Button))
                {
                    var btn = sender as Button;
                    if (btn.DataContext.GetType() == typeof(Share))
                    {
                        share = btn.DataContext as Share;
                    }
                }
            }

            if (share == null)
                share = GetSelectedShare();

            var hashBefore = share.Hash;
            var setPack = new UiTemplates.SetPackages(share);

            var sameAsHashBefore = setPack.BoundShare.Hash;

            if (setPack.HasChanges)
            {
                var cloneHash = setPack.CloneShare.Hash;
                hashBefore.Should().NotBe(cloneHash);

                Share.SyncShares(setPack.CloneShare, share);

                var hashNow = share.Hash;
                hashNow.Should().Be(cloneHash);

                SetDirty("Packs or splits have been created for " + share);
            }
        }

        private void ShareNameTextBox_SourceUpdated(object sender, DataTransferEventArgs e)
        {
            SetDirty("Share name was changed of " + (sender as Control)?.DataContext);
        }

        private void ShowDirtyness_Click(object sender, RoutedEventArgs e)
        {
            new Common.Popup(this).Html("Show Dirtiness",
                "<center>" + string.Join("<br>- ", Dirtyness) + "<br>" + HasChanges + "</center>");
        }

        private void StartDebug()
        {
            new Common.Popup(this).Html("Test Title", "<br><b>Share:</b><p><ul><li>500x30</li></ul></p>");

            /*
            var share = GetSelectedShare();

            var x = share.Saldo;
            SaveChanges();
            x = share.Saldo;
            */
        }

        private void TabGroups_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!e.Source.GetType().Equals(typeof(TabItem)) && !(e.Source as FrameworkElement).Parent.GetType().Equals(typeof(TabItem)))
                return;

            UiTemplates.ByGroupTree.RefreshGrid(ShareCollection.ToList());
            Common.Log("ByGroupTree loaded.");
        }

        private void TabItem_Loaded(object sender, RoutedEventArgs e)
        {
            Common.Log("Bundled Tab loaded...");
            /*
          * recognize packages by checking bought vs. sell and accumulate orders until amount of bought is reached and mark as package.
            this should be done via context menu and not automatically.
            then user can confirm it and the relationship is stored in the buy order as:
            <transaction id="2" type="Buy" ...>
               ...
               <sold>
                 <transaction id="4" />
                 <transaction id="9" />
               </sold>
          */
            foreach (Share share in ShareCollection)
            {
                var shareTreeItem = new TreeViewItem { Header = share.Name };

                foreach (Transaction trans in share.AllTransactions.OrderBy(order => order.Date))
                {
                    var stackPanel = new StackPanel { Orientation = Orientation.Horizontal };
                    var textDate = new TextBlock { Text = trans.DateAsString, Width = 60, Margin = new Thickness(5, 0, 5, 0) };
                    stackPanel.Children.Add(textDate);

                    var amountSign = new TextBlock { Width = 10, Margin = new Thickness(5, 0, 5, 0) };
                    if (trans.IsBuy)
                    {
                        amountSign.Foreground = new SolidColorBrush(Colors.Green);
                        amountSign.Text = "+";
                    }
                    else
                    {
                        amountSign.Foreground = new SolidColorBrush(Colors.Red);
                        amountSign.Text = "-";
                    }
                    stackPanel.Children.Add(amountSign);

                    var textAmount = new TextBlock
                    {
                        Width = 100,
                        Text = "" + trans.SplitOrTotalAmount,
                        TextAlignment = TextAlignment.Right,
                        Margin = new Thickness(5, 0, 5, 0)
                    };
                    stackPanel.Children.Add(textAmount);

                    shareTreeItem.Items.Add(new TreeViewItem { Header = stackPanel });
                }

                // treeBundled.Items.Add(shareTreeItem);
            }
        }

        private void TabOverview_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!e.Source.GetType().Equals(typeof(TabItem)))
                return;
            /*
          var tabItem = (sender as TabItem);
          // tabItem.Padding = new Thickness(5);
          tabItem.Content = new UiTemplates.Overview(ShareCollection);
          */
            UiTemplates.WinLoss.WinLossByMonthTree.RefreshGrid(ShareCollection);
            Common.Log("Overview loaded.");
        }

        private void TabDividends_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!e.Source.GetType().Equals(typeof(TabItem)))
                return;

            UiTemplates.Dividends.DividendsTree.RefreshGrid(ShareCollection.ToList());
            Common.Log("Dividends loaded.");
        }

        private void TabOverviewGraph_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!e.Source.GetType().Equals(typeof(TabItem)))
                return;

            var historical = new List<Package>();
            foreach (Share share in ShareCollection)
            {
                historical.AddRange(share.Packages);
            }

            var html = new StringBuilder();
            html.Append("<HTML><HEAD>");
            html.Append("<style type='text/css'>");
            html.Append(".pos { border: 1px solid green; } ");
            html.Append(".neg { border: 1px solid red; text-align: right; } ");
            html.Append(".neg, .pos { font-size: 8pt; font-family: Verdana; } ");
            html.Append("</style>");
            html.Append("<meta charset='UTF - 8'></HEAD><BODY><table>");

            foreach (Package pack in historical.OrderByDescending(pack => pack.Date))
            {
                var row = "<tr><td align='right'>{0}</td><td>{1}</td></tr>";
                const string tempDiv = "<div style='width: {0}px' class='{1}'>{2}</div>";

                var className = "neg";
                var posDiv = "";
                var negDiv = "";

                int width = Math.Max(20, Convert.ToInt32(MathRnd(Math.Abs(pack.Saldo))));

                if (pack.Saldo > 0)
                {
                    className = "pos";
                    posDiv = string.Format(tempDiv, width, className, pack.Saldo);
                }
                else
                {
                    negDiv = string.Format(tempDiv, width, className, pack.Saldo);
                }

                row = string.Format(row, negDiv, posDiv);

                html.Append(row);
            }

            html.Append("</tr></table></BODY></HTML>");
            // webBrowser.NavigateToString(html.ToString());

            /*
          var tabItem = (sender as TabItem);
          // tabItem.Padding = new Thickness(5);
          tabItem.Content = new UiTemplates.Overview(ShareCollection);
          */
            // UiTemplates.Overview.RefreshGrid(ShareCollection.ToList());
            Common.Log("Overview Graph loaded.");
        }

        private void TabMarketVal_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            // AllMarketVal

            /*
            var parentType = (e.Source as FrameworkElement).Parent.GetType();
            if (!e.Source.GetType().Equals(typeof(TabItem)) && !parentType.Equals(typeof(TabItem)))
                return;

            var tabi = e.Source as TabItem ?? (e.Source as FrameworkElement)?.Parent as TabItem;
            var ctrl = tabi.Content as ContentControl;
            var dctx = ctrl.DataContext;
            // get contentcontrol datacontext
            if ((dctx as Share)?.GetType() == typeof(Share))
                UiTemplates.MarketVal.UpdateDataStructure(new List<Share> { dctx as Share });
            else if (dctx as ObservableCollection<Share> != null)
                UiTemplates.MarketVal.UpdateDataStructure((dctx as ObservableCollection<Share>).ToList());
            Common.Log("MarketVal loaded.");
            */
        }

        private void TabUnpackaged_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            var clickedType = e.Source.GetType();
            var parentType = (e.Source as FrameworkElement).Parent.GetType();
            if (!clickedType.Equals(typeof(TabItem)) && !parentType.Equals(typeof(TabItem)))
                return;

            var tab = sender as TabItem;
            var scroll = new ScrollViewer();
            tab.Content = scroll;

            var tree = new TreeView { Width = 500 };
            scroll.Content = tree;

            foreach (var share in ShareCollection)
            {
                share.UpdatePackages();
                var packaged = share.Packages.SelectMany(p => p.AllTransactions);
                var unpackaged = share.AllTransactions.Except(packaged);

                if (unpackaged.Any(t => t.IsSellOrKnockout))
                {
                    var shareItem = new TreeViewItem { Padding = new Thickness(2) };

                    var stack = new StackPanel { Orientation = Orientation.Horizontal, Width = 300 };
                    shareItem.Header = stack;

                    stack.Children.Add(new Label { Content = share.Name + " (" + share.Isin + ")" });
                    var btn = new Button { Content = "...", DataContext = share };
                    btn.Click += SetPackage_Clicked;
                    stack.Children.Add(btn);

                    tree.Items.Add(shareItem);

                    foreach (var unpack in unpackaged.OrderBy(p => p.Date).ThenBy(p => p.Type))
                    {
                        var transItem = new TreeViewItem
                        {
                            Padding = new Thickness(2),
                            Header = unpack.Type + ", " + unpack
                        };
                        shareItem.Items.Add(transItem);
                    }
                }
            }
        }

        private void ToggleButton_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as ToggleButton;

            DependencyObject parent = button;
            while (parent.GetType() != typeof(DataGridRow))
            {
                parent = VisualTreeHelper.GetParent(parent);
                if (parent == null)
                    return;
            }

            var row = parent as DataGridRow;
            row.DetailsVisibility = (button.IsChecked == true) ?
                Visibility.Visible : Visibility.Collapsed;
        }

        private void TransList_Clicked(object sender, MouseButtonEventArgs e)
        {
            // types that should reacted on click event
            var typeClickedOn = e.OriginalSource.GetType();
            var tco = e.OriginalSource.ToString();

            // check if parent is DataGridRow
            var parentRow = SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<DataGridRow>((FrameworkElement)e.OriginalSource);
            if (parentRow == null)
                return;

            var dataGrid = SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<DataGrid>((FrameworkElement)parentRow);
            if (!dataGrid.Name.Equals("DetailsRowTransactions"))
                return;

            var current = ((KeyValuePair<string, Transaction>)parentRow.Item).Value;
            current.IsSelected = !current.IsSelected;
            current.FirePropertyChanged("IsSelected");
        }

        private void TransList_Loaded(object sender, RoutedEventArgs e)
        {
            var transList = (DataGrid)sender;
            // .ItemBindingGroup
            // create grouping
        }

        private void TransList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var transGrid = (DataGrid)sender;

            var selIds = new List<string>();
            var selectedTrans = transGrid.SelectedItems;
            foreach (Transaction trans in selectedTrans)
                selIds.Add(trans.Id);

            foreach (Transaction trans in transGrid.Items)
            {
                bool before = trans.IsSelected;
                bool after = selIds.Any(trans.Id.Equals);
                trans.IsSelected = after;
                if (before != after)
                    trans.FirePropertyChanged("IsSelected");
            }

            if (GetSelectedShare() == null && selectedTrans.Count > 0)
            {
                var isin = ((Transaction)selectedTrans[0]).Isin;
                foreach (var item in DataList.Items)
                {
                    if (((Share)item).Isin.Equals(isin))
                    {
                        var row = (DataGridRow)DataList.ItemContainerGenerator.ContainerFromItem(item);
                        row.IsSelected = true;
                        return;
                    }
                }

                throw new Exception("could not select share of transaction");
            }
        }

        private void TransList_SelectionChanged2(object sender, SelectionChangedEventArgs e)
        {
            var transGrid = (DataGrid)sender;

            var selectedTrans = transGrid.SelectedItems.Cast<Transaction>().ToList();
            var selIds = selectedTrans.Select(trans => trans.Id).ToList();

            foreach (Transaction trans in transGrid.Items)
            {
                bool before = trans.IsSelected;
                bool after = selIds.Any(trans.Id.Equals);

                trans.IsSelected = after;
                if (before != after)
                    trans.FirePropertyChanged("IsSelected");
            }

            if (GetSelectedShare() == null && selectedTrans.Count > 0)
            {
                var isin = selectedTrans[0].Isin;
                foreach (var item in DataList.Items)
                {
                    if (((Share)item).Isin.Equals(isin))
                    {
                        var row = (DataGridRow)DataList.ItemContainerGenerator.ContainerFromItem(item);
                        row.IsSelected = true;
                        return;
                    }
                }

                throw new Exception("could not select share of transaction");
            }
        }

        /*
      public Quoting.Quote Isin2Quote(string isin)
      {
         Common.Log("quoting isin:" + isin);

         //const string ingDibaUrl = "https://www.ing-diba.de";
         //// const By xPathSearchField = By.XPath("//input[@name='suchbegriff']");
         //const string xPathExchangeLink = "";
         return new Quote();
         /*
         var quote = new Quote();

         var optionsIe = new InternetExplorerOptions();
         optionsIe.AddAdditionalCapability("user-agent", "Mozilla/5.0 (compatible; MSIE 9.0; Windows Phone OS 7.5");
         optionsIe.InitialBrowserUrl = ingDibaUrl;
         optionsIe.RequireWindowFocus = false;
         optionsIe.IgnoreZoomLevel = true;

         InternetExplorerDriver driver = null;

         try
         {
            using (driver = new InternetExplorerDriver(optionsIe)) {
               IWebElement searchBox = driver.FindElement(xPathSearchField);
               searchBox.SendKeys(isin);
               Common.AssertEqual(searchBox.Text, isin);
               searchBox.Submit();

               WaitUntil(() => driver.Url.Contains(isin));

               IWebElement exchangeList = driver.FindElement(By.LinkText("Börsenplätze"));
               exchangeList.Click();

               var list = driver.FindElement(By.ClassName("single_row_performance"));
               var cells = list.FindElements(By.XPath("//table//tr/td"));
               foreach (var cell in cells) {
                  Common.Log("cell: " + cell.Text);
               }

            // <a class="page-header__navigation-item" href="/DE/Showpage.aspx?pageID=27&amp;ISIN=DE0008232125&amp;">BÃ¶rsen</a>
            if (!driver.Url.Contains(isin))
            {
               Common.Log("url does not contain isin: " + driver.Url);
               Common.Log("html: " + driver.PageSource);
            }
            else
            {
               var linkBoerse = driver.FindElement(By.LinkText("Börsen"));
               linkBoerse.Click();

               var linkTradeGateRow = driver.FindElement(By.XPath("//td[.='Direkthandel']/.."));
               var bid = linkTradeGateRow.FindElement(By.XPath("//span[@field='bid']")).Text;
               var ask = linkTradeGateRow.FindElement(By.XPath("//span[@field='ask']")).Text;
               quote.Error = null;
               quote.Timestamp = DateTime.Now;
               quote.Bid = Common.ToDouble(bid);
               quote.Ask = Common.ToDouble(ask);
            }

            driver.Quit();
         }
         }
         catch(Exception ex)
         {
            quote.Error = Common.Log("Browser navigation failed", ex);
         }
         finally
         {
            if (driver != null)
            {
               driver.Quit();
               driver.Dispose();
            }
         }

         return quote;

  /*
         var hap = new HtmlWeb();
         string url = string.Format(urls.First(), isin);
         Common.Log("parsing HTML of url: " + url);
         var doc = hap.Load(url);
         var root = doc.DocumentNode;
         var html = root.InnerHtml;

  /*			var tmpFile = Path.GetTempPath() + "\\temp.ingdibasharesorga.html";
         if (File.Exists(tmpFile))
            File.Delete(tmpFile);

         doc.Save(tmpFile);
         System.Diagnostics.Process.Start(tmpFile);
         var exchanges = root.SelectNodes("//td[@headers='boersenplatz']");

         foreach(var exchange in exchanges)
         {
            var exName = exchange.InnerText;
            if (exName.Contains("Tradegate") || exName.Contains("Direkthandel"))
            {
               var bid = exchange.NextSibling.NextSibling.InnerText;
               bid = bid.Replace("&nbsp;", "").Replace("&euro;", "");
               return Common.ToDouble(bid);
            }
         }

  /*
               var htmlLines = html1.Split('\n');
               var bidLine = htmlLines.FirstOrDefault(line => line.Contains("strong id=\"bid\""));

               XDocument htmlDoc = XDocument.Parse(bidLine);

               var bid = htmlDoc.XPathSelectElement("//body//div[@id='page']/div[@id='main']//div[@id='ListRight']//strong[@id='bid']");
               if (bid != null)
               {
                  double bidRate = Common.ToDouble(bid.Value);

                  var shareToQuote = ShareCollection.First(share => share.Isin.Equals(Isin));
               }
      }
      */

        #region status bar

        private const string defaultStatus = "Ready.";
        private string status = "";
        private Common.Timer timer;

        public static Changes HasPropertyChanged { get; private set; } = Changes.NO;

        /// <summary>
        /// strings starting with '#' will do not cause a reset timer
        /// </summary>
        public string Status
        {
            get
            {
                return status;
            }
            set
            {
                // check if a previous timer is active
                if (timer != null && timer.Enabled)
                    timer.Close();

                if (value == null)
                    value = defaultStatus;

                if (value != defaultStatus && !value.StartsWith("#", StringComparison.Ordinal))
                {
                    timer = new Common.Timer(5000)
                    {
                        Value = null
                    };
                    timer.Elapsed += ResetStatus;
                    timer.Start();
                }

                status = value.TrimStart('#');
                FirePropertyChanged(nameof(Status));
            }
        }

        public void ResetStatus(Object source, ElapsedEventArgs e)
        {
            var textToSet = timer.Value;
            timer.Close();

            if (textToSet == null)
            {
                if (HasChanges.Equals(Changes.NO))
                    Status = defaultStatus;
                else
                    HasChanges = Changes.YES;
            }
            else
                Status = textToSet;
        }

        public string Url2Html(string url)
        {
            Common.Log("download html from url: " + url);
            string html = "";
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.UserAgent = "Mozilla/5.0 (Windows NT 6.1; WOW64; rv:25.0) Gecko/20100101 Firefox/25.0";
                request.MaximumAutomaticRedirections = 11;
                request.AllowAutoRedirect = true;

                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                {
                    using (Stream htmlStream = response.GetResponseStream())
                    {
                        using (StreamReader streamReader = new StreamReader(htmlStream, true))
                        {
                            html = streamReader.ReadToEnd();
                        }
                    }
                }

                if (html.Length != 0)
                    return html;
            }
            catch (Exception ex)
            {
                Common.Log("Could not parse HTML.", ex);
                Status = ex.Message;
            }

            Common.Log("Failed to download html");
            return null;
        }

        #endregion status bar

        #region implementation INotifyPropertyChanged

        private string textBoxValue;

        public event PropertyChangedEventHandler PropertyChanged;

        private void DataList_LoadingRowDetails(object sender, DataGridRowDetailsEventArgs e)
        {
            if (!e.DetailsElement.IsVisible)
                return;

            // upon loading details, sort child datagrid by the colum date
            var transDataGrid = (DataGrid)e.DetailsElement.FindName("DetailsRowTransactions");
            transDataGrid.Items.SortDescriptions.Clear();

            var detailsDateColumn = (DataGridColumn)e.DetailsElement.FindName("DetailsDateCol");
            transDataGrid.Items.SortDescriptions.Add(new SortDescription(detailsDateColumn.SortMemberPath, ListSortDirection.Descending));
            detailsDateColumn.SortDirection = ListSortDirection.Descending;
            transDataGrid.Items.Refresh();
        }

        private void DataList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            //TODO repair?
            var selectedShares = new List<Share>();
            /*
         if (!((DataGrid)sender).Name.Equals(DataList.Name))
            return;

         List<string> newSelectedShares = e.AddedItems.Cast<Share>().Select(share => share.Isin).ToList();
         List<string> newRemovedShares = e.RemovedItems.Cast<Share>().Select(share => share.Isin).ToList();

         foreach (Share share in ShareCollection)
         {
            // share is selected but now removed
            if (share.IsSelected && newRemovedShares.Contains(share.Isin))
               share.IsSelected = false;
            // share is selected and not removed
            else if (share.IsSelected)
               selectedShares.Add(share);
            // share is not selected but now added
            else if (!share.IsSelected && newSelectedShares.Contains(share.Isin))
            {
               selectedShares.Add(share);
               share.IsSelected = true;
            }
         }
         */
            UpdateStatusSummary((selectedShares.Count == 0) ? null : selectedShares);
        }

        private void FirePropertyChanged(string property)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }

        private void OpenLog_Click(object sender, RoutedEventArgs e)
        {
            Common.FlushToLog();
            Popup.Show(File.ReadAllText(Common.LogFile), nameof(Log), this);
        }

        private void TextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            var textbox = sender as TextBox;
            textbox.IsReadOnly = true;
            textbox.Focusable = false;
            textbox.Cursor = Cursors.Arrow;
            textbox.Background = Brushes.Transparent;

            if (textbox.Text == "" || textbox.Text == " ")
            {
                Common.Log("Text box lost focus, but text is empty or just a space");
                textbox.Text = textBoxValue;
            }
            else if (textbox.Text.Equals(textBoxValue))
            {
                Common.Log("Text box lost focus, but text did not change");
            }
            else
            {
                Common.Log("Text box lost focus, and text did change");
                textbox.GetBindingExpression(TextBox.TextProperty).UpdateSource();
            }
        }

        private void TextBox_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            var textbox = sender as TextBox;

            if (textbox?.Name == "ShareName")
            {
                textBoxValue = textbox.Text;
                textbox.IsReadOnly = false;
                textbox.Focusable = true;
                textbox.Cursor = Cursors.IBeam;
                textbox.Background = System.Windows.Media.Brushes.Khaki;
                textbox.Focus();
            }
            else if (textbox?.Name == "Isin")
            {
                var isin = textbox.Text;
                Clipboard.SetText(isin);
                Status = $"\"{isin}\" copied to clipboard.";
            }
        }

        #endregion implementation INotifyPropertyChanged

        /*
        private void SummaryTest_Click(object sender, RoutedEventArgs e)
        {
           new GenPop().createSummary(ShareCollection, this);
        }
        */
    }
}