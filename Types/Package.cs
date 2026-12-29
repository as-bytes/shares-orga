/**
 * 2018-01-27 Refactored for readability and performance
 **/ 
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Media;
using static SharesOrgaCommon.Common;

namespace IngDiBaSharesOrga
{
    [Serializable]
    public class Package : INotifyPropertyChanged
    {
        [field: NonSerialized]
        public event PropertyChangedEventHandler PropertyChanged;

        public Share Parent { get; set; }
        public string Id { get; set; }
        public int Amount { get; set; } = 0;
        public bool IsExpanded { get; set; } = false;
        public bool IsDividend { get; set; } = false;
        public bool IsSelected { get; set; } = false;

        public List<TransactionBase> AllTransactions { get; set; } = new List<TransactionBase>();
        public List<TransactionBase> BuyTransactions { get; set; } = new List<TransactionBase>();
        public List<TransactionBase> SellTransactions { get; set; } = new List<TransactionBase>();
        
        private Package(Share parent, IEnumerable<TransactionBase> assignedBuyTrans, IEnumerable<TransactionBase> assignedSellTrans)
        {
            if (assignedBuyTrans.Any())
            {
                Transaction.SetSold(assignedBuyTrans, assignedSellTrans);
            }

            BuyTransactions = new List<TransactionBase>(assignedBuyTrans);
            SellTransactions = new List<TransactionBase>(assignedSellTrans);
            AllTransactions.AddRange(BuyTransactions);
            AllTransactions.AddRange(SellTransactions);

            Id = GetHashCode().ToString();
            Parent = parent;
        }

        public static Package CreatePackage(Share parent, IEnumerable<TransactionBase> assignedBuyTrans, IEnumerable<TransactionBase> assignedSellTrans)
        {
            var pack = new Package(parent, assignedBuyTrans, assignedSellTrans)
            {
                Amount = assignedSellTrans.Sum(b => (b as Transaction).SplitOrTotalAmount)
            };
            return pack;

        }

        /// <summary>
        /// only used to display dividends as a single package
        /// </summary>
        /// <param name="parent">todo: describe parent parameter on CreatePackage</param>
        /// <param name="dividendTransaction">todo: describe dividendTransaction parameter on CreatePackage</param>
        public static Package CreatePackage(Share parent, Dividend dividendTransaction)
        {
            dividendTransaction.Parent = parent;
            var buy = new List<TransactionBase>();
            var sell = new List<TransactionBase> { dividendTransaction.AsTransaction };
            var pack = new Package(parent, buy.AsEnumerable(), sell.AsEnumerable())
            {
                Amount = 1,
                IsDividend = true
            };
            return pack;
        }

        public List<TransactionBase> AllTransactionsOrdered => AllTransactions.OrderByDescending(t => t.Date).ThenByDescending(t => t.Type).ToList();

        public string AmountRate
        {
            get
            {
                var allTransactions = AllTransactions;
                var ret = $"{Amount} x ";
                if (IsDividend)
                {
                    ret += MathRnd(allTransactions.Sum(t => t.Invested) / Amount, 3);
                }
                else
                {
                    ret += MathRnd(allTransactions.Where(t => t.IsBuy).Sum(t => t.Invested) / Amount, 3);
                    ret += " -> ";
                    ret += MathRnd(allTransactions.Where(t => !t.IsBuy).Sum(t => t.Invested) / Amount, 3);
                }
                return ret;
            }
        }

        public DateTime Date => LastSoldTrans.Date;

        public SolidColorBrush Color => (Saldo < 0) ? Brushes.Red : Brushes.Green;

        public SolidColorBrush BackgroundColor => (SolidColorBrush)(new BrushConverter().ConvertFrom((Saldo < 0) ? "#ffdddd" : "#ddffdd"));

        public String DateSoldAsString => (SellTransactions != null && SellTransactions.Any()) ? SellTransactions.OrderBy(s => s.Date).First().DateAsString : "----.--.--";

        public string Isin => ((SellTransactions.First(t => t.Parent.GetType().Equals((typeof(Share)))).Parent as Share).Isin);

        public string Name => ((SellTransactions.First(t => t.Parent.GetType().Equals((typeof(Share)))).Parent as Share).Name);

        public TransactionBase LastSoldTrans => SellTransactions.OrderBy(s => s.Date).First();

        public decimal WinLoss => Amount * Parent.MarketValRate;

        public decimal Fee => CalcOrderFee.OrderFeeCalc.CalcIngDibaTradeGate(WinLoss, DateTime.Now);

        public decimal Saldo => (SellTransactions?.Sum(s => s.Invested) ?? 0) + BuyTransactions.Sum(b => b.Invested);

        public decimal SaldoNeg => Math.Min(Saldo, 0);

        public decimal SaldoPos => Math.Max(Saldo, 0);

        public string SaldoString => SharesOrgaCommon.Convert.ToCurrency(Saldo);

        public void FirePropertyChanged(string property)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }

        public override string ToString() => $"{Isin} - {Name}";

        public void Unpack()
        {
            BuyTransactions.ForEach(t => (t as Transaction).SoldBy.Clear());
            IsSelected = false;
            Parent.FirePropertyChanged("UnPackagedTrans");
            Parent.UpdatePackages();
            Parent.FirePropertyChanged("Packages");
        }
    }
}