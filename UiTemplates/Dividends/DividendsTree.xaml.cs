using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace IngDiBaSharesOrga.UiTemplates.Dividends
{
    /// <summary>
    /// WinLoss By Month
    /// </summary>
    partial class DividendsTree
    {
        public static TreeView MyAnnualGrid { get; set; }

        private ConcurrentDictionary<DateTime, List<Package>> DateToPacks = new ConcurrentDictionary<DateTime, List<Package>>();

        // public event PropertyChangedEventHandler PropertyChanged;

        public DateTime DateStart { get; set; } = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).AddMonths(-3);
        public DateTime DateEnd { get; set; } = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);

        // , Content = startDate.ToString("yyyy-MMM") }

        public static List<DateTime> DateRange
        {
            get
            {
                List<DateTime> dateRange = new List<DateTime>();
                for (DateTime startDate = new DateTime(2010, 1, 1);
                    startDate <= SharesOrgaCommon.DateUtils.GetFirstOfMonth(DateTime.Now);
                    startDate = startDate.AddMonths(1))
                {
                    dateRange.Add(startDate);
                }
                return dateRange;
            }
        }

        private static List<Share> GetShares => ((SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<ContentControl>(MyAnnualGrid).Parent as ContentControl).DataContext as ObservableCollection<Share>).ToList();

        public static void RefreshGrid(List<Share> shares = null)
        {
            MyAnnualGrid.ItemsSource = null;
            MyAnnualGrid.Items.Clear();

            if (shares == null)
            {
                shares = GetShares;
            }

            GenerateDataStructure(new List<Share>(shares));
            MyAnnualGrid.ItemsSource = Annuals.Values.OrderByDescending(a => a.Year);
        }

        private MainWin mainForm;

        private void AnnualGrid_Loaded(object sender, RoutedEventArgs e)
        {
            var grid = sender as TreeView;
            MyAnnualGrid = grid;
            if (!grid.IsVisible)
                return;

            RefreshGrid();

            mainForm = SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<MainWin>(grid);
        }

        public void Grid_Clicked(object sender, MouseButtonEventArgs args)
        {
            var grid = sender as DataGrid;

            DependencyObject parent = (DependencyObject)args.OriginalSource;
            while (parent.GetType() != typeof(DataGridRow))
            {
                parent = VisualTreeHelper.GetParent(parent);
                if (parent == null)
                {
                    Common.Log("could not find parent, last element was null");
                    return;
                }
            }

            DataGridRow row = parent as DataGridRow;

            if (row.DetailsVisibility == Visibility.Visible)
                row.DetailsVisibility = Visibility.Collapsed;
            else
                row.DetailsVisibility = Visibility.Visible;

            row.DetailsVisibility = (row.DetailsVisibility == Visibility.Visible)
                ? Visibility.Collapsed : Visibility.Visible;
        }

        private static void GenerateDataStructure(List<Share> shares)
        {
            var packages = shares.SelectMany(s => s.Packages).Where(pack => pack.IsDividend);

            Annuals.Clear();
            foreach (var pack in packages)
            {
                var date = new DateTime(pack.Date.Year, pack.Date.Month, 1);
                var year = Annuals.GetOrAdd(date.Year, new Annual { Year = date.Year });
                var dividendee = year.Dividends.GetOrAdd(pack.Isin, new Dividendee { Date = date });
                dividendee.Packages.Add(pack);
            }

            foreach (var annual in Annuals)
            {
                annual.Value.Update();
            }
        }

        public static ConcurrentDictionary<int, Annual> Annuals { get; set; } = new ConcurrentDictionary<int, Annual>();

        private void GoogleIsin_Clicked(object sender, RoutedEventArgs e)
        {
            var isin = ((sender as FrameworkElement).DataContext as Dividendee).Isin;
            var google = $"https://www.google.de/search?q={isin}";
            System.Diagnostics.Process.Start(google);
        }

        private void CopyIsin_Clicked(object sender, RoutedEventArgs e)
        {
            var isin = ((sender as FrameworkElement).DataContext as Dividendee).Isin;
            Clipboard.Clear();
            Clipboard.SetDataObject(isin);
            mainForm.Status = $"\"{isin}\" copied successfully.";
        }
    }

    public class Annual
    {
        public int Year { get; set; }
        public bool IsExpanded { get; set; } = true;
        public ConcurrentDictionary<String, Dividendee> Dividends { get; set; } = new ConcurrentDictionary<String, Dividendee>();
        public IEnumerable<Dividendee> DividendsSorted => Dividends.Values.OrderByDescending(div => div.Percentage).ThenBy(div => div.Name).ThenByDescending(div => div.Saldo);

        public int PackCount { get; set; } = 0;
        public decimal Saldo { get; set; } = 0.0M;

        public override string ToString() => $"{Year} {Saldo:C} ({PackCount})";

        public void Update()
        {
            foreach (var dividend in Dividends)
            {
                var lastOpenSaldos = 0M;
                var percentages = new List<decimal>();

                foreach (var pack in dividend.Value.Packages)
                {
                    dividend.Value.Saldo += pack.Saldo;
                    var openSaldo = pack.Parent.GetOpenSaldoByDate(pack.Date);
// openSaldo is 0 if share was sold, but then a dividend could have been paid with delay... Dividends should know Ex-Cum :(((
                    lastOpenSaldos = openSaldo;
                    if (openSaldo == 0)
                    {
                        // todo find last pack that was sold before dividend receiveved
                        percentages.Add(0);
                    }
                    else
                    {
                        percentages.Add(Math.Abs((pack.Saldo / openSaldo * 100)));
                    }
                }

                dividend.Value.OpenSaldo = lastOpenSaldos;
                dividend.Value.Percentage = Math.Round(percentages.Sum() / percentages.Count(), 2);
            }

            PackCount = Dividends.Count;
            Saldo = Dividends.Sum(div => div.Value.Saldo);
        }
    }

    public class Dividendee
    {
        public String Name
        {
            get
            {
                var shortName = FullName.Substring(0, Math.Min(FullName.Length, 22));
                shortName += (shortName.Length != FullName.Length) ? "..." : "";
                return $"{shortName} ({Isin})";
            }
        }

        public bool IsExpanded { get; set; } = false;

        public String FullName => Packages.First().Name;
        public String Isin => Packages.First().Isin;

        public DateTime Date { get; set; }
        public List<Package> Packages { get; set; } = new List<Package>();
        public decimal Saldo { get; set; } = 0.0M;

        public decimal OpenSaldo { get; set; }

        public decimal Percentage { get; set; }

        public override string ToString() => $"{Date.Year}-{Date.Month}";
    }
}