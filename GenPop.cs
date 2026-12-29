using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static SharesOrgaCommon.Common;
using static SharesOrgaCommon.Types;

#pragma warning disable RECS0091 // Use 'var' keyword when possible
#pragma warning disable RECS0083

namespace IngDiBaSharesOrga
{
    internal class GenPop
    {
        public bool HasChanged { get; set; }
        private ListBox packagedTrans = new ListBox();
        private ListBox unpackagedTrans = new ListBox();
        private MenuItem mniSplit = null;
        private Window owner;

        private readonly Button buttonPack = new Button();
        private Share share;

        public static DateTime GetFirstOfMonth(DateTime datetime) => new DateTime(datetime.Year, datetime.Month, 1);

        /*
        public static StackPanel createSummaryTree(ObservableCollection<Share> shares)
        {
           #region DatePanel

           var dateStartComboBox = new ComboBox
           {
              Margin = new Thickness(5),
              Padding = new Thickness(3),
              Width = 80
           };

           var dateEndComboBox = new ComboBox
           {
              Margin = new Thickness(5),
              Padding = new Thickness(3),
              Width = 80
           };

           var dateRange = new Dictionary<DateTime, List<Package>>();

           // fill combo boxes with dates
           for (DateTime startDate = new DateTime(2010, 1, 1); startDate <= Common.GetFirstOfMonth(DateTime.Now); startDate = startDate.AddMonths(1))
           {
              dateRange.Add(startDate, new List<Package>());
              dateStartComboBox.Items.Add(new ComboBoxItem { DataContext = startDate, Content = startDate.ToString("yyyy-MMM") });
              dateEndComboBox.Items.Add(new ComboBoxItem { DataContext = startDate, Content = startDate.ToString("yyyy-MMM") });
           }

           // fill map with packages by dates
           foreach (var share in shares)
           {
              foreach (var pack in share.Packages)
                 dateRange[new DateTime(pack.Date.Year, pack.Date.Month, 1)].Add(pack);
           }

           // set range to last 3 months by default
           dateStartComboBox.SelectedIndex = dateStartComboBox.Items.Count - 4;
           dateEndComboBox.SelectedIndex = dateEndComboBox.Items.Count - 1;

           // handle max and min selections depending on selected start and end date
           dateStartComboBox.SelectionChanged += (object o, SelectionChangedEventArgs scea) =>
           {
              dateEndComboBox.SelectedIndex = Math.Max(dateStartComboBox.SelectedIndex, dateEndComboBox.SelectedIndex);
           };
           dateEndComboBox.SelectionChanged += (object o, SelectionChangedEventArgs scea) =>
           {
              dateStartComboBox.SelectedIndex = Math.Min(dateStartComboBox.SelectedIndex, dateEndComboBox.SelectedIndex);
           };

           var btnStart = new Button { Content = " Go ", Height = 20, Margin = new Thickness(0, 0, 5, 0), Padding = new Thickness(0) };

           // arrange combo boxes into panel
           var datePanel = new StackPanel
           {
              Orientation = Orientation.Horizontal,
              HorizontalAlignment = HorizontalAlignment.Center
           };
           datePanel.Children.Add(dateEndComboBox);
           datePanel.Children.Add(btnStart);

           #endregion DatePanel

           // create tree view
           var treeView = new TreeView { Width = 420, Height = 350, Padding = new Thickness(0), Margin = new Thickness(0) };
           ScrollViewer.SetCanContentScroll(treeView, true);
           ScrollViewer.SetHorizontalScrollBarVisibility(treeView, ScrollBarVisibility.Auto);
           ScrollViewer.SetVerticalScrollBarVisibility(treeView, ScrollBarVisibility.Visible);

           var totalTransPerMonth = new Dictionary<DateTime, List<Transaction>>();

           foreach (var share in shares.Where(s => !s.IsClosed))
           {
              foreach (var trans in share.Transactions)
              {
                 // ensure that transactions is not part of a package if it was packaged be
                 // var trans = share.Packages.Where(pack => pack.BuyTransactions.Contains(trans) || pack.SellTransactions.Contains(trans));
                 if (true)
                 {
                    var mapKey = Common.GetFirstOfMonth(trans.Date);

                    if (!totalTransPerMonth.ContainsKey(mapKey))
                       totalTransPerMonth.Add(mapKey, new List<Transaction>());

                    totalTransPerMonth[mapKey].Add(trans);
                 }
              }
           }

           btnStart.Click += (object o, RoutedEventArgs rea) =>
           {
              treeView.Items.Clear();

              var dateStart = (DateTime)(dateStartComboBox.SelectedItem as ComboBoxItem).DataContext;
              var dateEnd = (DateTime)(dateEndComboBox.SelectedItem as ComboBoxItem).DataContext;

              var totalInvested = decimal.Zero;

              var annualItems = new Dictionary<int, TreeViewItem>();
              for (int year = dateStart.Year; year <= dateEnd.Year; year++)
              {
                 var annualSaldo = decimal.Zero;
                 var annualTreeItem = new CustomControls.StretchedTreeViewItem("y" + year);
                 annualItems.Add(year, annualTreeItem);

                 int startMonthOfCurrentYear = (year == dateStart.Year) ? dateStart.Month : 1;
                 int endMonthOfCurrentYear = (year == dateEnd.Year) ? dateEnd.Month : 12;

                 var quarterSaldo = decimal.Zero;

                 TreeViewItem currentQuarter = new TreeViewItem();

                 for (int month = startMonthOfCurrentYear; month <= endMonthOfCurrentYear; month++)
                 {
                    var dateOfMonth = new DateTime(year, month, 1);

                    // get total invest of all unpacked transactions for this month of unclosed shares
                    if (totalTransPerMonth.ContainsKey(dateOfMonth))
                       totalInvested += totalTransPerMonth[dateOfMonth].Sum(t => t.Invested);

                    decimal monthlySaldo = decimal.Zero;

                    var monthlyTreeItem = new CustomControls.StretchedTreeViewItem("m" + month);

                    foreach (var package in dateRange[dateOfMonth].OrderByDescending(pack => pack.Date).ThenByDescending(pack => pack.LastSoldTrans.Id))
                    {
                       var dateTag = package.Date.ToString("dd.MM.");

                       var packagePanel = new StackPanel { Orientation = Orientation.Horizontal };
                       packagePanel.Children.Add(new Label { Width = 50, Content = package.Saldo, Padding = new Thickness(0), Margin = new Thickness(10, 0, 0, 0), HorizontalContentAlignment = HorizontalAlignment.Right });
                       packagePanel.Children.Add(new Label { Width = 230, Content = dateTag + " " + package.Name, Padding = new Thickness(0), Margin = new Thickness(10, 0, 0, 0) });

                       var packTreeItem = new CustomControls.StretchedTreeViewItem
                       {
                          Background = (package.Saldo > 0) ? Brushes.LightGreen : Brushes.LightSalmon,
                          BorderThickness = new Thickness(1, (monthlySaldo == decimal.Zero) ? 1 : 0, 1, 1),
                          BorderBrush = Brushes.Black,
                          Header = packagePanel
                       };

                       List<ITransaction> packTrans = new List<ITransaction>(package.SellTransactions);
                       packTrans.AddRange(package.BuyTransactions);

                       foreach (var trans in packTrans.OrderByDescending(t => t.Date))
                       {
                          var labelName = new Label { Content = trans.ToString(), Margin = new Thickness(0) };

                          var labelInvest = new Label
                          {
                             Content = Common.ToCurrency(trans.Invested).PadLeft(13, ' '),
                             Margin = new Thickness(0),
                             HorizontalContentAlignment = HorizontalAlignment.Right,
                             VerticalContentAlignment = VerticalAlignment.Center,
                             Padding = new Thickness(0, 0, 5, 0)
                          };

                          var transPanel = new StackPanel { Orientation = Orientation.Horizontal };
                          transPanel.Children.Add(labelInvest);
                          transPanel.Children.Add(labelName);

                          var transTreeItem = new CustomControls.StretchedTreeViewItem
                          {
                             Header = transPanel,
                             Background = trans.Type.Equals(TransType.Buy) ? Brushes.LightSalmon : Brushes.LightGreen,
                             BorderBrush = Brushes.Black,
                             BorderThickness = new Thickness(1, (packTreeItem.Items.Count == 0) ? 1 : 0, 1, 1),
                             ToolTip = trans.DateAsString
                          };

                          packTreeItem.Items.Add(transTreeItem);
                       }

                       monthlySaldo += package.Saldo;

                       monthlyTreeItem.Items.Add(packTreeItem);
                    }

                    var labelMonthlyName = new Label { Width = 31, Content = dateOfMonth.ToString("MMM"), Padding = new Thickness(0) };
                    var labelMonthlySaldo = new Label
                    {
                       Content = Common.ToCurrency(monthlySaldo),
                       Padding = new Thickness(0),
                       Margin = new Thickness(0, 0, 10, 0),
                       HorizontalContentAlignment = HorizontalAlignment.Right,
                       HorizontalAlignment = HorizontalAlignment.Right
                    };

                    var expander = new Button
                    {
                       Content = "+",
                       DataContext = monthlyTreeItem,
                       BorderBrush = Brushes.Black,
                       BorderThickness = new Thickness(1),
                       Width = 15,
                       Padding = new Thickness(0),
                       FontSize = 9,
                       Margin = new Thickness(0, 0, 5, 0)
                    };
                    expander.Click += Expander_Click;

                    var monthlyPanel = new DockPanel();
                    monthlyPanel.Children.Add(expander);
                    monthlyPanel.Children.Add(labelMonthlyName);
                    monthlyPanel.Children.Add(labelMonthlySaldo);

                    monthlyTreeItem.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                    monthlyTreeItem.Header = monthlyPanel;

                    quarterSaldo += monthlySaldo;
                    currentQuarter.Items.Add(monthlyTreeItem);

                    if (!annualTreeItem.Items.Contains(currentQuarter))
                       annualTreeItem.Items.Add(currentQuarter);

                    if ((month) % 3 == 0 || (month == endMonthOfCurrentYear && year == dateEnd.Year)) // next month => new quarter
                    {
                       // set saldo for current quarter
                       var quarter = Math.Ceiling(month * (1 / 3.0));
                       var quarterPanel = new WrapPanel { Orientation = Orientation.Horizontal };
                       quarterPanel.Children.Add(new Label { Content = "Q" + quarter + ": ", Width = 30 });
                       quarterPanel.Children.Add(new Label { Content = Common.ToCurrency(quarterSaldo), Width = 80, HorizontalContentAlignment = HorizontalAlignment.Right });
                       currentQuarter.Header = quarterPanel;

                       quarterSaldo = decimal.Zero;
                       currentQuarter = new TreeViewItem();
                    }

                    var toolTip = "Monat: " + dateOfMonth.ToString("yyyy-MMM");
                    toolTip += "\nSaldo: " + Common.ToCurrency(monthlySaldo);
                    toolTip += "\nTotal Invest: " + totalInvested;

                    monthlyTreeItem.ToolTip = toolTip;

                    annualSaldo += monthlySaldo;
                 }

                 var headerPanel = new DockPanel();
                 var labelYearName = new Label { Width = 50, Content = year.ToString(), Padding = new Thickness(0) };
                 headerPanel.Children.Add(labelYearName);

                 var labelYearSaldo = new Label
                 {
                    Content = Common.ToCurrency(annualSaldo),
                    Padding = new Thickness(0),
                    Margin = new Thickness(0, 0, 10, 0),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    HorizontalContentAlignment = HorizontalAlignment.Right
                 };
                 headerPanel.Children.Add(labelYearSaldo);

                 annualTreeItem.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                 annualTreeItem.Header = headerPanel;

                 treeView.Items.Add(annualTreeItem);
              }

              var openSharesItem = new TreeViewItem();
              var totalSaldo = decimal.Zero;
              foreach (var share in shares)
              {
                 if (!share.IsClosed)
                 {
                    share.UpdateShareSummary();
                    var shareItem = new TreeViewItem { Header = share.Name + " " + Common.ToCurrency(share.Saldo) };
                    foreach (var trans in share.Transactions.OrderByDescending(t => t.Date))
                    {
                       var id = new TextBlock { Text = trans.Id, Width = 80, VerticalAlignment = VerticalAlignment.Center };
                       var amount = new Label { Content = trans.Amount + " X", HorizontalContentAlignment = HorizontalAlignment.Right, Width = 60 };
                       var rate = new Label { Content = trans.RateAsString, HorizontalContentAlignment = HorizontalAlignment.Right, Width = 60 };
                       var fee = new Label { Content = "(" + trans.Fee + ")", HorizontalContentAlignment = HorizontalAlignment.Right, Width = 50 };
                       var invested = new Label { Content = trans.InvestedAsString, HorizontalContentAlignment = HorizontalAlignment.Right, Width = 60 };

                       var transItem = new TreeViewItem
                       {
                          Background = trans.Type.Equals(TransType.Buy)
                             ? Brushes.LightSalmon
                             : Brushes.LightGreen
                       };

                       if (trans.IsBuy && trans.SoldBy.Any() || trans.IsSell)
                       {
                          id.TextDecorations = TextDecorations.Strikethrough;
                       }

                       var wrap = new WrapPanel();
                       wrap.Children.Add(id);
                       wrap.Children.Add(amount);
                       wrap.Children.Add(rate);
                       wrap.Children.Add(fee);
                       wrap.Children.Add(invested);
                       transItem.Header = wrap;
                       transItem.Margin = new Thickness(0, 0, 0, 1);
                       shareItem.Items.Add(transItem);
                    }

                    totalSaldo += share.Saldo;
                    openSharesItem.Items.Add(shareItem);
                 }
              }

              openSharesItem.Header = "Open Shares: " + Common.ToCurrency(totalSaldo);
              treeView.Items.Add(openSharesItem);

              // for (int index=startIndex; index<=endIndex; index ++)
              //    treeItem.Items.Add(new TreeViewItem() { Header = dateRange[index].ToString("yyyy-MMM") });
           };

           var mainPanel = new StackPanel
           {
              Orientation = Orientation.Vertical
           };
           mainPanel.Children.Add(datePanel);
           mainPanel.Children.Add(treeView);
           return mainPanel;
        }
        */

        private static void Expander_Click(object sender, RoutedEventArgs e)
        {
            Button expander = sender as Button;
            TreeViewItem node = expander.DataContext as TreeViewItem;

            if (expander.Content.ToString() == "+")
            {
                expander.Content = "-";
                node.ExpandSubtree();
            }
            else
            {
                expander.Content = "+";
                node.IsExpanded = false;
            }
        }

        /*
        public void createSummary(ObservableCollection<Share> shares, Window owner = null)
        {
           var inputForm = Common.CreateForm("Summary Test", owner);
           inputForm.SizeToContent = SizeToContent.WidthAndHeight;
           inputForm.Content = createSummaryTree(shares);

           // /*

           var stackPanel = new StackPanel
           {
               Orientation = Orientation.Vertical,
               Margin = new Thickness(5)
           };

           var inputError = new Label();
           inputError.Width = 100;
           inputError.Foreground = Brushes.Red;
           inputError.FontSize = 9;
           inputError.Content = " ";

           var inputText = new TextBox();
           inputText.Width = 100;

           var stackPanelButtons = new StackPanel
           {
               Orientation = Orientation.Horizontal,
               Margin = new Thickness(5, 5, 5, 30)
           };

           var ok = new Button();
           ok.Content = "Ok";
           ok.Width = 50;
           ok.Click += (object o, RoutedEventArgs rea) =>
           {
               var enteredString = inputText.Text;
               int conv = 0;

               // TASK multiple splits are possible, ensure max amount is not reached!!!

               if (!int.TryParse(enteredString, out conv))
               {
                   inputError.Content = "no number";
               }
               else if (conv <= 0)
               {
                   inputError.Content = "no negative";
               }
               else if (conv >= transSelected.Amount)
               {
                   inputError.Content = "max < " + transSelected.Amount;
               }
               else
               {
                   splitAmount = conv;
                   confirmed = true;
                   transSelected.Splits.Add(splitAmount.Value);
                   inputForm.Close();
               }
           };

           var cancel = new Button();
           cancel.Content = "Cancel";
           cancel.Width = 50;
           cancel.Click += (object o, RoutedEventArgs rea) =>
           {
               inputForm.Close();
               splitAmount = null;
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
           * ///

           inputForm.ShowDialog();
        }
         */

        private StackPanel CreateStackPanel(params UIElement[] children)
        {
            var s = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                FlowDirection = FlowDirection.LeftToRight
            };

            if (children != null)
                children.ToList().ForEach(ui => s.Children.Add(ui));

            return s;
        }

        public bool CreateMarkAsPackage(Share share, Window owner = null)
        {
            this.owner = owner;
            this.share = share;
            HasChanged = false;

            var listDim = new Point(200, 450);

            /*********** LEFT ***********/
            unpackagedTrans.Name = "unpackList";
            unpackagedTrans.Width = listDim.X;
            unpackagedTrans.Height = listDim.Y;
            unpackagedTrans.SelectionMode = SelectionMode.Multiple;
            unpackagedTrans.SelectionChanged += List_SelectionChanged;
            unpackagedTrans.VerticalAlignment = VerticalAlignment.Top;

            var groupLeft = new GroupBox
            {
                Content = unpackagedTrans,
                Header = "Unpackaged Transactions",
                Margin = new Thickness(10)
            };

            buttonPack.Name = "PackUnpackButton";
            buttonPack.IsEnabled = false;
            buttonPack.Click += ButtonPack_Click;
            buttonPack.Height = 60;
            buttonPack.Content = "<=>";

            var okButton = new Button
            {
                Content = "OK",
                Height = 30,
                Margin = new Thickness(0, 20, 0, 0),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            okButton.Click += OkButton_Click;

            var cancelButton = new Button
            {
                Content = "Cancel",
                Height = 30,
                Margin = new Thickness(0, 20, 0, 0),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            cancelButton.Click += CancelButton_Click;

            var midStack = CreateStackPanel(buttonPack, okButton, cancelButton);
            okButton.Width = cancelButton.Width;
            midStack.Orientation = Orientation.Vertical;

            /*********** RIGHT ***********/
            packagedTrans.Name = "packList";
            packagedTrans.Width = listDim.X;
            packagedTrans.Height = listDim.Y;
            packagedTrans.SelectionChanged += List_SelectionChanged;
            packagedTrans.SelectionMode = SelectionMode.Single;
            packagedTrans.VerticalAlignment = VerticalAlignment.Top;

            var groupRight = new GroupBox
            {
                Content = packagedTrans,
                Header = "Packaged Transactions",
                Margin = new Thickness(10)
            };

            Window form = Common.CreateForm("Mark as package: " + share.Name, owner);

            var dockPanel = new DockPanel
            {
                LastChildFill = true,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };

            var menu = new Menu
            {
                Margin = new Thickness(0)
            };

            mniSplit = new MenuItem
            {
                Name = nameof(mniSplit),
                Header = "Split\\Unsplit Transaction",
                IsEnabled = false
            };

            mniSplit.Click += MniSplit_Click;
            menu.Items.Add(mniSplit);

            dockPanel.Children.Add(menu);
            DockPanel.SetDock(menu, Dock.Top);

            var stackPanel = CreateStackPanel(groupLeft, midStack, groupRight);
            dockPanel.Children.Add(stackPanel);
            DockPanel.SetDock(stackPanel, Dock.Top);

            form.Content = dockPanel;
            form.SizeToContent = SizeToContent.WidthAndHeight;
            form.Closing += Form_Closing;
            form.Loaded += Form_Loaded;
            form.ShowDialog();

            return this.HasChanged;
        }

        public void ShowQuoteResults(Share share, Quote quote, Window owner = null)
        {
            share.UpdateShareSummary();
            decimal marketVal = (quote.Bid * share.Amount);
            decimal winLoss = marketVal + share.Saldo;
            decimal spread = 1 - (quote.Bid / quote.Ask);
            decimal dividend = decimal.Zero;

            // calc fee by taking fee of all buy transactions and then multiply by "only positive" factor against marketval
            var buyTrans = share.GetTransactionByType(TransType.Buy, TransType.SubRights);
            var maxFee = buyTrans.Max(trans => trans.Fee);
            var feeFactor = Math.Max(1, Math.Abs(marketVal / share.Saldo));
            decimal fee = feeFactor * maxFee;
            winLoss += fee;

            int height = 25;

            Window form = Common.CreateForm("Quote Results", owner);

            var stackLabels = new StackPanel
            {
                Orientation = Orientation.Vertical
            };

            stackLabels.Children.Add(new Label { Content = "Bid: ", Height = height });
            stackLabels.Children.Add(new Label { Content = "Ask: ", Height = height });
            stackLabels.Children.Add(new Label { Content = "Spread: ", Height = height });
            stackLabels.Children.Add(new Label { Content = "Amount: ", Height = height });
            stackLabels.Children.Add(new Label { Content = "Market value: ", Height = height });
            stackLabels.Children.Add(new Label { Content = "Invested: ", Height = height });
            stackLabels.Children.Add(new Label { Content = "Dividend: ", Height = height });
            stackLabels.Children.Add(new Label { Content = "Fee: ", Height = height });
            stackLabels.Children.Add(new Label { Content = "Win / Loss: ", Height = height });

            int width = 100;
            var stackData = new StackPanel
            {
                Orientation = Orientation.Vertical
            };
            stackData.Children.Add(new Label { Content = quote.Bid.ToString("0.00 €"), Height = height, Width = width, HorizontalContentAlignment = HorizontalAlignment.Right });
            stackData.Children.Add(new Label { Content = quote.Ask.ToString("0.00 €"), Height = height, Width = width, HorizontalContentAlignment = HorizontalAlignment.Right });
            stackData.Children.Add(new Label { Content = spread.ToString("0.00 %"), Height = height, Width = width, HorizontalContentAlignment = HorizontalAlignment.Right });
            stackData.Children.Add(new Label { Content = share.Amount, Height = height, Width = width, HorizontalContentAlignment = HorizontalAlignment.Right });
            stackData.Children.Add(new Label { Content = marketVal.ToString("0.00 €"), Height = height, Width = width, HorizontalContentAlignment = HorizontalAlignment.Right });
            stackData.Children.Add(new Label { Content = share.Saldo.ToString("0.00 €"), Height = height, Width = width, HorizontalContentAlignment = HorizontalAlignment.Right });
            stackData.Children.Add(new Label { Content = dividend.ToString("0.00 €"), Height = height, Width = width, HorizontalContentAlignment = HorizontalAlignment.Right });
            stackData.Children.Add(new Label { Content = fee.ToString("0.00 €"), Height = height, Width = width, HorizontalContentAlignment = HorizontalAlignment.Right });
            stackData.Children.Add(new Label { Content = winLoss.ToString("0.00 €"), Height = height, Width = width, HorizontalContentAlignment = HorizontalAlignment.Right });

            var stackMain = new StackPanel
            {
                Margin = new Thickness(5),
                Orientation = Orientation.Horizontal
            };
            stackMain.Children.Add(stackLabels);
            stackMain.Children.Add(stackData);

            form.Content = stackMain;
            form.SizeToContent = SizeToContent.WidthAndHeight;
            form.Closing += Form_Closing;
            form.ShowDialog();
        }

        private void MniSplit_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as MenuItem;

            object selectedItem = (unpackagedTrans.SelectedItem as ListBoxItem).DataContext;

            Transaction transaction = null;

            if (selectedItem.GetType().Name.Equals(nameof(Transaction)))
            {
                transaction = (Transaction)selectedItem;
            }

            // splitted transaction was selected, offer to unsplit
            if (transaction.IsSplitChild)
            {
                var ret = MessageBox.Show("Unsplit transaction?", "All splits of this transaction are removed?",
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes);

                if (ret == MessageBoxResult.Yes)
                {
                    Common.Assert.IsTrue((transaction.Parent as Transaction).RemoveSplit(transaction), "Could not remove split transaction");
                    HasChanged = true;
                    UpdateListUnpackaged(UpdateListPackaged());
                }
            }
            // unsplitted transaction was selected, request amount to split
            else
            {
                var leftToSplit = transaction.SplitOrTotalAmount;
                int? splitAmount = Common.RequestInt("Enter amount", owner, 1, leftToSplit);
                if (splitAmount != null)
                {
                    transaction.Split(splitAmount.Value);
                    HasChanged = true;
                    UpdateListUnpackaged(UpdateListPackaged());
                }
            }
        }

        private void Form_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateListUnpackaged(UpdateListPackaged());
        }

        private void Form_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (HasChanged)
            {
                var result = MessageBox.Show("Unsaved changes. Do you want to save them?", "Unsaved changes", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (result == MessageBoxResult.No)
                    HasChanged = false;
                else e.Cancel |= result == MessageBoxResult.Cancel;
            }
        }

        private List<ITransaction> UpdateListPackaged()
        {
            List<ITransaction> alreadyPacked = new List<ITransaction>();
            packagedTrans.Items.Clear();

            share.UpdatePackages();
            foreach (var package in share.Packages.OrderBy(p => p.Date))
            {
                StackPanel panel = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    Width = packagedTrans.Width - 10,
                    Margin = new Thickness(0, 1, 0, 1)
                };

                alreadyPacked.AddRange(package.BuyTransactions);
                alreadyPacked.AddRange(package.SellTransactions);

                var border = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1) };

                StackPanel subPanel = new StackPanel { Orientation = Orientation.Vertical, Width = panel.Width };
                package.SellTransactions.ForEach(s =>
                    subPanel.Children.Add(new Label
                    {
                        Foreground = Brushes.Green,
                        Content = s,
                        FontSize = 10,
                        HorizontalContentAlignment = HorizontalAlignment.Right,
                        Width = subPanel.Width
                    }));

                package.BuyTransactions.ForEach(b =>
                    subPanel.Children.Add(new Label
                    {
                        Content = b,
                        Foreground = Brushes.Red,
                        FontSize = 10,
                        HorizontalContentAlignment = HorizontalAlignment.Right,
                        Width = subPanel.Width
                    }));

                border.Child = subPanel;
                panel.Children.Add(border);

                packagedTrans.Items.Add(new ListBoxItem { Content = panel, DataContext = package });
            }

            return alreadyPacked;
        }

        private void UpdateListUnpackaged(List<ITransaction> alreadyPacked)
        {
            unpackagedTrans.Items.Clear();

            foreach (var transaction in share.AllTransactions.OrderBy(trans => trans.Id))
            {
                if (alreadyPacked.Contains(transaction))
                    continue;

                StackPanel panel = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    Width = unpackagedTrans.Width - 10
                };

                panel.Children.Add(new Label
                {
                    BorderBrush = Brushes.Black,
                    BorderThickness = new Thickness(1),
                    Foreground = (transaction.IsSellOrKnockout) ? Brushes.Green : Brushes.Red,
                    Content = transaction + "\n" + transaction.DateAsString,
                    HorizontalContentAlignment = HorizontalAlignment.Right,
                    FontSize = 10,
                    Margin = new Thickness(0, 1, 0, 1),
                    Width = panel.Width
                });

                unpackagedTrans.Items.Add(new ListBoxItem { Content = panel, DataContext = transaction });

                if (transaction.SplitChildren.Any())
                {
                    foreach (var split in transaction.SplitChildren.Where(s => !s.SoldBy.Any()))
                    {
                        StackPanel panelSplit = new StackPanel
                        {
                            Orientation = Orientation.Vertical,
                            Width = unpackagedTrans.Width - 10
                        };

                        //TODO if the split trans is selected, how do i know its the split trans if the datacontext is the same?
                        panelSplit.Children.Add(new Label
                        {
                            BorderBrush = Brushes.Black,
                            BorderThickness = new Thickness(1, 1, 1, 1),
                            Foreground = (transaction.IsSellOrKnockout) ? Brushes.Green : Brushes.Red,
                            Content = "Split by " + split.Amount + " / " + transaction.Amount,
                            HorizontalContentAlignment = HorizontalAlignment.Right,
                            FontSize = 10,
                            Padding = new Thickness(0, 0, 10, 0),
                            Margin = new Thickness(20, 1, 20, 1),
                            Width = panel.Width - 40
                        });

                        unpackagedTrans.Items.Add(new ListBoxItem { Content = panelSplit, DataContext = split });
                    }
                }
            }
        }

        private void List_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var list = sender as ListBox;

            // current list got selected items = clear other list
            if (list.SelectedItems.Count > 0)
            {
                if (list.Equals(unpackagedTrans))
                    packagedTrans.UnselectAll();
                else
                    unpackagedTrans.UnselectAll();
            }

            var form = SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<Window>(list);
            form.Title = form.Title.Split(new string[] { " - Σ" }, StringSplitOptions.RemoveEmptyEntries)[0];

            // no selection, button disabled
            bool unpackSelected = unpackagedTrans.SelectedItems.Count > 0;
            bool packSelected = packagedTrans.SelectedItems.Count > 0;
            bool noSelect = !unpackSelected && !packSelected;
            bool max1 = !packSelected && unpackSelected && unpackagedTrans.SelectedItems.Count == 1;
            var selectedItems = unpackagedTrans.SelectedItems.Cast<ListBoxItem>();
            bool splitIsSelected = unpackSelected && max1 && (selectedItems.First().DataContext as Transaction).IsSplitChild;
            bool buyWithSplit = unpackSelected && max1 && (selectedItems.First().DataContext as Transaction).SplitChildren.Any();
            // ignore splitTrans because sell transactions are not to be splitted
            int selectedSellTrans = selectedItems.Count((item) => (item.DataContext as Transaction) != null && (item.DataContext as Transaction).IsSellOrKnockout);
            bool noSell = !packSelected && selectedSellTrans < 1;

            // allow to split 1 buy trans
            if (unpackagedTrans.SelectedItems.Count == 1 && noSell)
            {
                var transaction = (unpackagedTrans.SelectedItem as ListBoxItem).DataContext as Transaction;
                mniSplit.Header = (!transaction.IsSplitChild) ? "Split Transaction" : "Unsplit Transaction";
                mniSplit.IsEnabled = true;
            }
            else
            {
                mniSplit.Header = "Split\\Unsplit Transaction";
                mniSplit.IsEnabled = false;

                if (unpackagedTrans.SelectedItems.Count > 1 && selectedSellTrans > 0)
                {
                    decimal saldo = 0M;
                    foreach (var pack in unpackagedTrans.SelectedItems)
                    {
                        ListBoxItem selectedItem = (ListBoxItem)pack;
                        saldo += ((Transaction)selectedItem.DataContext).Invested;
                    }

                    // show saldo in title
                    form.Title += " - Σ: " + string.Format("{0} €", saldo.ToString("0.00"));
                }
            }

            // nothing selected, dont enable
            // less than 1 selected, dont enable
            // buy trans with splits, dont enable
            if (noSelect || max1 || noSell || buyWithSplit)
            {
                buttonPack.IsEnabled = false;
                buttonPack.Content = "<=>";
                return;
            }

            buttonPack.IsEnabled = true;
            buttonPack.Content = (!unpackSelected) ? "<=" : "=>";
        }

        private void ButtonPack_Click(object sender, RoutedEventArgs e)
        {
            var selectedPack = packagedTrans.SelectedItems;
            var selectedUnpack = unpackagedTrans.SelectedItems;

            // 1 packed package -> unpack it, update list
            if (selectedPack.Count == 1)
            {
                ListBoxItem selectedItem = (ListBoxItem)selectedPack[0];

                // remove package from share, then update lists
                ((Package)selectedItem.DataContext).BuyTransactions.ForEach(t => (t as Transaction).SoldBy.Clear());
                UpdateListUnpackaged(UpdateListPackaged());
                HasChanged = true;
            }
            // 2 unpackaged -> pack them, update list
            else if (selectedUnpack.Count >= 2)
            {
                // convert list items to transaction
                List<Transaction> unpackedSelectedTrans = new List<Transaction>();
                foreach (object item in selectedUnpack)
                {
                    unpackedSelectedTrans.Add(((item as ListBoxItem).DataContext) as Transaction);
                }

                // check max 1 sell trans selected and 1+ buy trans
                var sellTrans = new List<Transaction>();
                var buyTrans = new List<Transaction>();
                foreach (var trans in unpackedSelectedTrans)
                {
                    if (trans.IsBuy || trans.IsSplitChild)
                    {
                        buyTrans.Add(trans);
                    }
                    else if (trans.IsSellOrKnockout)
                    {
                        sellTrans.Add(trans);
                    }
                }

                // if no buy or sell is selected, abort
                if (sellTrans.Count() == 0 || buyTrans.Count() == 0)
                {
                    MessageBox.Show("Cannot not package. at least 1 sell transaction needs to be selected with it's corresponding buy transaction.");
                    return;
                }

                // ensure sell amount equals bought amount
                var soldAmount = sellTrans.Sum(s => s.SplitOrTotalAmount);
                var buyAmount = buyTrans.Sum(trans => trans.SplitOrTotalAmount);
                if ((soldAmount - buyAmount) != 0)
                {
                    MessageBox.Show("Cannot not package. Sell amount does not fit buy amount. Sell: " + soldAmount + ", Buy: " + buyAmount);
                    return;
                }

                if (sellTrans.Count() > 1 && buyTrans.Count(b => b.IsSplitChild) > 1)
                {
                    MessageBox.Show("Cannot not package more than 1 sell transaction with 1 splitted transaction.");
                    return;
                }

                // create package & update lists
                buyTrans.ForEach(b => b.SoldBy.AddRange(sellTrans.Select(s => s.Id)));
                UpdateListUnpackaged(UpdateListPackaged());
                HasChanged = true;
            }
            else
            {
                MessageBox.Show("Cannot not package. Select 1 sell trans and 1+ buy trans to package");
            }
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<Window>((FrameworkElement)sender).Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            this.HasChanged = false;
            SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<Window>((FrameworkElement)sender).Close();
        }
    }
}