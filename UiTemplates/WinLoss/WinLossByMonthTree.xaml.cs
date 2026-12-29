using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace IngDiBaSharesOrga.UiTemplates.WinLoss
{
    /// <summary>
    /// WinLoss By Month
    /// </summary>
    partial class WinLossByMonthTree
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
                var dateRange = new List<DateTime>();
                for (DateTime startDate = new DateTime(2010, 1, 1);
                    startDate <= SharesOrgaCommon.DateUtils.GetFirstOfMonth(DateTime.Now);
                    startDate = startDate.AddMonths(1))
                {
                    dateRange.Add(startDate);
                }
                return dateRange;
            }
        }

        private static Collection<Share> GetShares => ((SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<ContentControl>(MyAnnualGrid).Parent as ContentControl).DataContext as ObservableCollection<Share>);

        public static void RefreshGrid(Collection<Share> shares = null)
        {
            MyAnnualGrid.ItemsSource = null;
            MyAnnualGrid.Items.Clear();

            if (shares == null)
            {
                shares = GetShares;
            }

            GenerateDataStructure(shares);
            MyAnnualGrid.ItemsSource = Annuals.Values.OrderBy(a => a.Year);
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

        private static void GenerateDataStructure(Collection<Share> shares)
        {
            Console.WriteLine("GDS: start");
            var watch = new System.Diagnostics.Stopwatch();
            watch.Start();

            // pack all packages into months
            var mapMonths = new ConcurrentDictionary<DateTime, Month>();
            var minDate = DateTime.Now;
            var maxDate = new DateTime(1, 1, 1);
            Annuals.Clear();

            var allBuyTransactions = shares.SelectMany(s => s.AllTransactions).ToArray();

            foreach (var pack in shares.SelectMany(s => s.Packages))
            {
                minDate = new DateTime(Math.Min(minDate.Ticks, pack.Date.Ticks));
                maxDate = new DateTime(Math.Max(maxDate.Ticks, pack.Date.Ticks));

                var date = new DateTime(pack.Date.Year, pack.Date.Month, 1);
                var eom = new DateTime(date.Year, date.Month, DateTime.DaysInMonth(date.Year, date.Month));

                var year = Annuals.GetOrAdd(date.Year, new Annual { Year = date.Year });
                var month = year.Months.GetOrAdd(date.Month, new Month { Date = date });
                month.Packages.Add(pack);
            }
            Console.WriteLine($"GDS: done months {watch.ElapsedMilliseconds}");

            var lastTotalOpenSaldo = 0.00M;
            foreach (var annual in Annuals.OrderBy(a => a.Key))
            {
                Console.WriteLine($"GDS: start annual {annual.Value.Year} -> {watch.ElapsedMilliseconds}");
                for (int i = 1; i <= 12; i++)
                {
                    var date = new DateTime(annual.Value.Year, i, 1);
                    var month = annual.Value.Months.GetOrAdd(date.Month, new Month { Date = date });

                    var totalOpenSaldo = Transaction.GetOpenInvestUpToThisMonth(month.Date, allBuyTransactions);
                    var saldoDiff = totalOpenSaldo - lastTotalOpenSaldo;

                    lastTotalOpenSaldo = totalOpenSaldo;

                    month.OpenInvests = saldoDiff;
                    month.TotalOpenInvests = totalOpenSaldo;
                }
            }

            Console.WriteLine($"GDS: done annuals {watch.ElapsedMilliseconds}");
        }

        public static ConcurrentDictionary<int, Annual> Annuals { get; set; } = new ConcurrentDictionary<int, Annual>();

        private List<Package> selectedPackages = new List<Package>();

        private void ChangeSelectedPackages(object sender, RoutedEventArgs e)
        {
            var checkBox = sender as CheckBox;
            var package = checkBox.DataContext as Package;

            if (checkBox.IsChecked == true)
                selectedPackages.Add(package);
            else if (checkBox.IsChecked == false)
                selectedPackages.Remove(package);

            //decimal saldo = selectedPackages.Sum(p => p.Saldo);
            //var status = "Selected Packages: " + selectedPackages.Count + ", " + Common.ToCurrency(saldo);
            mainForm.UpdateStatusSummary(selectedPackages); //= "#" + status;
        }

        private void DebugButton_Click(object sender, RoutedEventArgs e)
        {
            // GenerateDataStructure(GetShares);
        }

        private void GoogleIsin_Clicked(object sender, RoutedEventArgs e)
        {
            var isin = ((sender as FrameworkElement).DataContext as Package).Isin;
            var google = $"https://www.google.de/search?q={isin}";
            System.Diagnostics.Process.Start(google);
        }

        private void CopyIsin_Clicked(object sender, RoutedEventArgs e)
        {
            var isin = ((sender as FrameworkElement).DataContext as Package).Isin;
            Clipboard.Clear();
            Clipboard.SetDataObject(isin);
            mainForm.Status = $"\"{isin}\" copied successfully.";
        }
    }

    public class Annual
    {
        public int Year { get; set; }
        public bool Visible { get; set; } = false;
        public decimal WinLoss => Win + Loss;
        public decimal Win => Months.Sum(month => month.Value.Win);
        public decimal Loss => Months.Sum(month => month.Value.Loss);
        public decimal Dividends => Months.Sum(month => month.Value.Dividends);
        public int PackCount => Months.Sum(month => month.Value.Packages.Count);
        public SolidColorBrush Color => (WinLoss < 0) ? Brushes.Red : Brushes.Green;
        public ConcurrentDictionary<int, Month> Months { get; set; } = new ConcurrentDictionary<int, Month>();

        public override string ToString() => $"{Year}";
    }

    public class Quarter
    {
        public int Month { get; set; }
        public decimal WinLoss => Win + Loss;
        public decimal Win { get; set; } = 0.00M;
        public decimal Loss { get; set; } = 0.00M;
        public string Name => "Q" + Math.Ceiling(Month * (1 / 3.0));
        public List<Month> Months { get; set; } = new List<Month>();

        public override string ToString() => Name;
    }

    public class Month
    {
        public TextDecorationCollection Style
        {
            get
            {
                var now = DateTime.Now;
                if (Date.Year == now.Year && Date.Month == now.Month)
                    return TextDecorations.Underline;
                return null;
            }
        }

        public DateTime Date { get; set; }
        public IEnumerable<Package> OrderedPackages => Packages.OrderBy(p => p.Date);
        public List<Package> Unpackaged { get; set; } = new List<Package>();
        public List<Package> Packages { get; set; } = new List<Package>();
        public decimal WinLoss => Win + Loss;
        public decimal Win => Packages.Sum(pack => pack.SaldoPos);
        public decimal Dividends => Packages.Where(pack => pack.IsDividend).Sum(pack => pack.SaldoPos);
        public decimal Loss => Packages.Sum(pack => pack.SaldoNeg);
        /** Total investments up to this month **/
        public decimal TotalOpenInvests { get; set; } = 0.0M;
        /** Investments in this month **/
        public decimal OpenInvests { get; set; } = 0.0M;
        public bool Visible { get; set; } = false;
        public SolidColorBrush Color => (WinLoss < 0) ? Brushes.Red : Brushes.Green;

        public override string ToString() => $"{Date.Year}-{Date.Month}";
    }
}

/*
<ResourceDictionary x:Class="IngDiBaSharesOrga.UiTemplates.Overview"
                    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <StackPanel x:Key="Overview_HeaderPanel"
                Margin="5"
                HorizontalAlignment="Center"
                Orientation="Horizontal">
        <ComboBox Name="cbxDateStart"
                  Width="80"
                  Margin="5"
                  DataContext="{Binding cbxDateEnd}"
                  ItemStringFormat="yyyy-MMM"
                  ItemsSource="{Binding DateRange}"
                  Padding="3"
                  SelectedItem="{Binding DateStart,
                                         UpdateSourceTrigger=PropertyChanged}" />
        <ComboBox Name="cbxDateEnd"
                  Width="80"
                  Margin="5"
                  DataContext="{Binding cbxDateStart}"
                  ItemStringFormat="yyyy-MMM"
                  ItemsSource="{Binding DateRange}"
                  Padding="3"
                  SelectedItem="{Binding DateEnd,
                                         UpdateSourceTrigger=PropertyChanged}" />
        <Button Name="btnStart"
                Height="20"
                Margin="0,0,5,0"
                Content="Go"
                Padding="0" />
    </StackPanel>
</ResourceDictionary>
*/