using IngDiBaSharesOrga.UiTemplates.WinLoss;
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

namespace IngDiBaSharesOrga.UiTemplates
{
    partial class ByGroupTree
    {
        public static TreeView MyByGroupTreeView { get; set; }

        private ConcurrentDictionary<DateTime, List<Package>> DateToPacks = new ConcurrentDictionary<DateTime, List<Package>>();

        public static ConcurrentDictionary<int, Annual> Annuals { get; set; } = new ConcurrentDictionary<int, Annual>();

        private List<Package> selectedPackages = new List<Package>();

        private MainWin MainForm { get; set; } = null;

        private static List<Share> GetShares => ((SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<ContentControl>(MyByGroupTreeView).Parent as ContentControl).DataContext as ObservableCollection<Share>).ToList();

        public static void RefreshGrid(List<Share> shares = null)
        {
            MyByGroupTreeView.ItemsSource = null;
            MyByGroupTreeView.Items.Clear();
            MyByGroupTreeView.ItemsSource = GenerateDataStructure(new List<Share>(shares ?? GetShares));
        }

        private void BaseGrid_Loaded(object sender, RoutedEventArgs e)
        {
            if ((MyByGroupTreeView = sender as TreeView)?.IsVisible == true && MainForm != null)
                MainForm = SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<MainWin>(MyByGroupTreeView);
        }

        private static IEnumerable<ShareGroup> GenerateDataStructure(List<Share> shares)
        {
            var groupList = new List<ShareGroup>();
            var groups = shares.Where(s => s.UnderlyingBase != null && s.UnderlyingBase != string.Empty).Select(s => s.UnderlyingBase).Distinct().OrderBy(g => g);

            foreach (var group in groups)
            {
                var subShares = shares.Where(s => s.UnderlyingBase == group).OrderBy(s => s.Name).ThenBy(s => s.Isin);
                if (subShares.Count() == 0)
                    continue;

                var shareGroup = new ShareGroup { Name = group };

                foreach (var subShare in subShares.Where(s => s.Packages.Any()))
                {
                    var shareOfGroup = new SubShare { TheShare = subShare, OrderedPackages = subShare.Packages.OrderBy(p => p.Date).ToList() };
                    shareGroup.SubShares.Add(shareOfGroup);
                }

                if (shareGroup.SubShares.Any())
                    groupList.Add(shareGroup);
            }

            return groupList.OrderBy(s => s.Name);
        }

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
            MainForm.UpdateStatusSummary(selectedPackages); //= "#" + status;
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
        }
    }

    public class ShareGroup
    {
        public string Name { get; set; }
        public decimal WinLoss => SubShares.Sum(sub => sub.WinLoss);
        public int PackCount => SubShares.Sum(sub => sub.OrderedPackages.Count);
        public bool Visible { get; set; } = false;
        public SolidColorBrush Color => (WinLoss < 0) ? Brushes.Red : Brushes.Green;
        public List<SubShare> SubShares { get; set; } = new List<SubShare>();
    }

    public class SubShare
    {
        public Share TheShare { get; set; }
        public List<Package> OrderedPackages { get; set; }
        public decimal WinLoss => OrderedPackages.Sum(pack => pack.Saldo);
        public decimal WinLossPos => OrderedPackages.Sum(pack => pack.SaldoPos);
        public decimal WinLossNeg => OrderedPackages.Sum(pack => pack.SaldoNeg);
        /** Total investments up to this month **/
        public decimal TotalOpenInvests { get; set; } = 0.0M;
        /** Investments in this month **/
        public decimal OpenInvests { get; set; } = 0.0M;
        public bool Visible { get; set; } = false;
        public SolidColorBrush Color => (WinLoss < 0) ? Brushes.Red : Brushes.Green;
    }
}