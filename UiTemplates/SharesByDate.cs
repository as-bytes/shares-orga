using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace IngDiBaSharesOrga.UiTemplates
{
    partial class SharesByDate
    {
        public static void RefreshGrid(TreeView grid)
        {
            grid.ItemsSource = null;
            grid.Items.Clear();

            var parent = SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<ContentControl>(grid).Parent as ContentControl;
            var shares = parent.DataContext as ObservableCollection<Share>;
            var transactions = shares.SelectMany(s => s.AllTransactions).OrderBy(t => t.Date);
            var groups = transactions.GroupBy(t => t.Date.ToString("yyyy-MM"))
                                 .Select(group => new { Date = group.Key, Transactions = group.ToList() });

            Months.Clear();

            foreach (var group in groups)
            {
                Months.Add(new Monthly { Name = group.Date, Transactions = group.Transactions });
            }

            grid.ItemsSource = Months.OrderByDescending(mon => mon.Name);
        }

        public static List<Monthly> Months = new List<Monthly>();

        private void SharesByDateTree_Loaded(object sender, RoutedEventArgs e)
        {
            var grid = sender as TreeView;
            if (grid.IsVisible)
            {
                RefreshGrid(grid);
            }
        }
    }

    public class Monthly
    {
        public string Name { get; set; }
        public List<Transaction> Transactions { get; set; }
    }
}