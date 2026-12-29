using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace IngDiBaSharesOrga.UiTemplates
{
    public class ShareData : INotifyPropertyChanged
    {
        public struct Data
        {
            public string Amount { get; set; }
            public string Date { get; set; }
            public string Order { get; set; }
            public string BuyRate { get; set; }
            public string MarketValRate { get; set; }
            public string MarketValDate { get; set; }
            public string SaldoBuyRate { get; set; }
            public string SaldoMarketVal { get; set; }
            public string Diff { get; set; }
            public string Fee { get; set; }

            public SolidColorBrush ColorSaldoBuyRate => SetNegRedPosBlack(SaldoBuyRate);
            public SolidColorBrush ColorSaldoMarketVal => SetNegRedPosBlack(SaldoMarketVal);
            public SolidColorBrush ColorDiff => SetNegRedPosBlack(Diff);
        }

        public static SolidColorBrush SetNegRedPosBlack(string val) => (!val.StartsWith("-", StringComparison.Ordinal)) ? Brushes.Black : Brushes.Red;

        public Share TheShare { get; set; }
        public List<Data> Datas { get; set; }

        public event PropertyChangedEventHandler PropertyChanged;

        public void FirePropertyChanged(string property)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }
    }

    public partial class MarketVal
    {
        public void OpenIsin_Click(object sender, RoutedEventArgs e)
        {
            var url = ((sender as FrameworkElement).DataContext as ShareData).TheShare.Url;
            if (string.IsNullOrEmpty(url))
                MessageBox.Show("There is no url stored, please click quote to look up the current MarketRate and the share's url");
            else
                System.Diagnostics.Process.Start(url);
        }

        public void GetQuote_Click(object sender, RoutedEventArgs e)
        {
            var share = ((sender as Button)?.DataContext as ShareData)?.TheShare;
            if (share != null)
            {
                var ctrl = SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<ItemsControl>(sender as FrameworkElement);
                var list = new List<Share> { share };
                tryQuote(sender, ctrl, list);
            }
        }

        public void QuoteAll_Click(object sender, RoutedEventArgs e)
        {
            var ctrl = SharesOrgaCommon.WpfHelper.TreeWalkerDownwards<ItemsControl>((sender as FrameworkElement).Parent as FrameworkElement);
            var list = GetListFromDataContext(ctrl).Where(s => !s.IsClosed).ToList();
            tryQuote(sender, ctrl, list);
        }

        private void tryQuote(object sender, ItemsControl ctrl, List<Share> list)
        {
            try
            {
                (sender as Button).IsEnabled = false;
                mainWin.Status = "#Quoting...";
                MainWin.QuoteShares(list);
                mainWin.Status = "Finished quoting.";
                UpdateDataStructure(ctrl);
            }
            finally
            {
                (sender as Button).IsEnabled = true;

            }
        }
        private bool dataControlLoaded = false;
        private MainWin mainWin;

        private void DataControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (!dataControlLoaded)
            {
                mainWin = SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<IngDiBaSharesOrga.MainWin>(sender as FrameworkElement);
                var ctrl = SharesOrgaCommon.WpfHelper.TreeWalkerUpwards<ItemsControl>(sender as FrameworkElement);
                UpdateDataStructure(ctrl);
                dataControlLoaded = true;
            }
        }

        private static List<Share> GetListFromDataContext(ItemsControl ctrl)
        {
            var list = new List<Share>();
            if (ctrl.DataContext as Share != null)
                list.Add(ctrl.DataContext as Share);
            else if (ctrl.DataContext as ObservableCollection<Share> != null)
                list.AddRange(ctrl.DataContext as ObservableCollection<Share>);
            else
                throw new Exception("Unexpected datacontext: " + ctrl.DataContext.GetType());

            return list;
        }

        public void UpdateDataStructure(ItemsControl ctrl)
        {
            var list = GetListFromDataContext(ctrl);
            var shareDatas = new List<ShareData>();
            var sumInvest = 0.0M;
            var sumMarketVal = 0.0M;

            foreach (var openShare in list.Where(s => !s.IsClosed).OrderBy(s => s.Name))
            {
                var shareData = new ShareData { TheShare = openShare, Datas = new List<ShareData.Data>() };
                var unsoldBuyTrans = openShare.UnPackagedTrans.Where(t => t.IsBuy).OrderByDescending(o => o.Date);

                var totalAmount = 0;
                var totalInvest = 0.0M;

                foreach (Transaction unsoldBuyTran in unsoldBuyTrans)
                {
                    shareData.Datas.Add(new ShareData.Data
                    {
                        Date = $"{unsoldBuyTran.Date:d}",
                        Order = unsoldBuyTran.Id,
                        Amount = $"{unsoldBuyTran.SplitOrTotalAmount}",
                        SaldoBuyRate = $"{unsoldBuyTran.Invested:C}",
                        BuyRate = $"{(unsoldBuyTran.Invested / unsoldBuyTran.SplitOrTotalAmount):0.0000}",
                        MarketValRate = (openShare.MarketValRate == 0) ? "--.----" : $"{openShare.MarketValRate:0.0000}",
                        MarketValDate = "Market rate from " + openShare.MarketValDate.ToString(),
                        SaldoMarketVal = (openShare.MarketValRate == 0) ? " ---.-- €" : $"{-1 * unsoldBuyTran.InvestedMarketVal:C}",
                        Diff = $"{((unsoldBuyTran.SplitOrTotalAmount * openShare.MarketValRate) + unsoldBuyTran.Invested):C}"
                    });

                    totalAmount += unsoldBuyTran.SplitOrTotalAmount;
                    totalInvest += unsoldBuyTran.Invested;
                }

                var saldo = totalAmount * openShare.MarketValRate;
                var fee = CalcOrderFee.OrderFeeCalc.CalcIngDibaTradeGate(saldo, DateTime.Now);
                var totalDiff = saldo + totalInvest - fee;

                sumInvest += totalInvest;
                sumMarketVal += saldo - fee;

                var total = new ShareData.Data
                {
                    Date = $"TOTAL",
                    Amount = $"{totalAmount}",
                    BuyRate = $"{((totalAmount > 0) ? (totalInvest / totalAmount) : 0):0.0000}",
                    SaldoBuyRate = $"{totalInvest:C}",
                    MarketValRate = $"{openShare.MarketValRate:0.0000}",
                    MarketValDate = $"Market rate from {openShare.MarketValDate}",
                    SaldoMarketVal = $"{saldo:C}",
                    Diff = $"{totalDiff:C}",
                    Fee = $"(incl. fee {fee:C})"
                };

                shareData.Datas.Add(total);
                shareData.FirePropertyChanged("Datas");

                shareDatas.Add(shareData);
            }

            TotalInvest.Content = $"Invested: {sumInvest:C}";
            TotalMarketVal.Content = $"Market Value: {sumMarketVal:C}";
            TotalDiff.Content = $"Win/Loss: {(sumInvest + sumMarketVal):C}";

            ctrl.ItemsSource = null;
            ctrl.Items.Clear();
            ctrl.ItemsSource = shareDatas;
        }
    }
} //181