namespace IngDiBaSharesOrga
{
    using FluentAssertions;
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.ComponentModel;
    using System.Linq;
    using System.Windows;
    using System.Windows.Media;
    using System.Xml.Serialization;
    using static SharesOrgaCommon.Common;
    using static SharesOrgaCommon.Types;

    /// <summary>
    /// Description of Share.
    /// </summary>
    [Serializable]
    public class Share : INotifyPropertyChanged
    {
        private string underlayingBase;

        public static WatchableCollectchable<String> UnderlayingBases { get; internal set; } = new WatchableCollectchable<string>();

        public void SetBase(String underlayingBase)
        {
            var newBase = underlayingBase.Trim();
            if (this.underlayingBase?.ToLower() != newBase.ToLower())
            {
                var isNewEntry = !UnderlayingBases.Any(entry => entry.ToLower() == newBase.ToLower());
                if (isNewEntry)
                {
                    UnderlayingBases.Add(newBase);
                    FirePropertyChanged(nameof(UnderlayingBases));
                }

                this.underlayingBase = newBase;
            }
        }

        [field: NonSerialized]
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>
        /// Including Splits
        /// </summary>
        [XmlIgnore]
        public List<Transaction> AllTransactions
        {
            get
            {
                var allStoredTrans = Transactions;
                var allDividendTrans = Dividends.Select(d => d.AsTransaction);
                var allSplitTrans = allStoredTrans.SelectMany(t => t.SplitTransactions);
                return allStoredTrans.Concat(allDividendTrans).Concat(allSplitTrans).ToList();
            }
        }

        public Share CapitalAction(string newIsin, int newAmount, DateTime dateOfAction, decimal leftOverSaldo = 0M)
        {
            var oldAmount = Amount;
            var oldInvest = Saldo;
            var oldTrans = UnPackagedTrans.Where(t => t.IsBuy).OrderBy(t => t.Date).First();

            // Total saldo needs to be 0, because an equivalent share will be created covering the actual Win/Loss.
            Close(oldInvest * -1 + leftOverSaldo, dateOfAction, "cpa");

            var share = new Share
            {
                Name = Name,
                Isin = newIsin
            };

            var rate = MathRnd(oldInvest / newAmount, 5);
            var id = oldTrans.Id.Split('.').LastOrDefault();
            if (id.Length > 1)
            {
                id = oldTrans.Id + ".2";
            }
            else
            {
                id = oldTrans.Id.Substring(0, oldTrans.Id.Length - (id.Length + 1)) + "." + (int.Parse(id) + 1);
            }

            var trans = new Transaction
            {
                Amount = newAmount,
                Date = oldTrans.Date,
                Id = id,
                Fee = 0M,
                Parent = share,
                Rate = rate * -1,
                Type = TransType.Buy,
            };

            share.Transactions.Add(trans);
            share.UpdateShareSummary();

            return share;
        }

        [XmlAttribute(AttributeName = "Url", DataType = "string"), DefaultValue("")]
        public string Url { get; set; } = "";

        [XmlIgnore]
        public Visibility HasUrl => (!string.IsNullOrEmpty(Url)) ? Visibility.Visible : Visibility.Hidden;

        [XmlIgnore]
        public int Amount { get; set; } = 0;

        [XmlIgnore]
        public string AmountRate => $"{Amount} x {Rate.ToString("0.000"):C}";

        [XmlIgnore]
        public string AmountRateAsString => $"{Amount:N0}x{Rate.ToString("0.000")} €";

        public decimal GetOpenSaldoByDate(DateTime date)
        {
            var openTransSaldo = new List<decimal>();
            foreach (var buyTrans in AllTransactions.Where(trans => trans.IsBuy && trans.Date.CompareTo(date) < 0))
            {
                Console.WriteLine("Checking trans for date: " + date);
                var openBuyTransAmount = buyTrans.Amount;
                if (!buyTrans.Sold)
                {
                    Console.WriteLine("> Transaction was not sold, adding full invested: " + buyTrans.AmountRateAsString + " = " + buyTrans.Invested);
                }
                else
                {
                    // transaction was sold, determine if the sell date is after the date-to-be-checked
                    Console.WriteLine("> Transaction was sold");
                    var sellTransactions = AllTransactions.Where(trans => buyTrans.SoldBy.Contains(trans.Id));
                    foreach (var trans in sellTransactions)
                    {
                        Console.WriteLine("> > Sells: " + trans.AmountRateAsString + " = " + trans.Invested);
                    }

                    var futureSellTransaction = sellTransactions.Where(trans => trans.Date.CompareTo(date) > 0);
                    foreach (var trans in futureSellTransaction)
                    {
                        Console.WriteLine("> > Future Sells: " + trans.AmountRateAsString + " = " + trans.Invested);
                    }

                    var pastSellTransactions = sellTransactions.Except(futureSellTransaction);

                    if (!pastSellTransactions.Any())
                    {
                        Console.WriteLine("No sells in the past -> use full invest");
                    }
                    else
                    {
                        Console.WriteLine("Sell happened in the past");
                        // openBuyTransAmount -= pastSellTransactions.Sum(trans => trans.Amount);
                        // Previously I deducted the amount of the sell transaction from the buy transaction
                        // but a buy cannot be sold partially, if, then it has had to be splitted, therefore it can only
                        // be sold in full, that means if it was sold, the left amount is zero
                        openBuyTransAmount = 0;
                        // what happens if that buy transaction is the split parent?
                        if (buyTrans.SplitChildren.Count > 0)
                        {
                            Console.WriteLine("Buy trans is split parent?");
                        }
                    }
                }

                openTransSaldo.Add((buyTrans.Invested / buyTrans.Amount) * openBuyTransAmount);
            }

            return openTransSaldo.Sum();
        }

        /// <summary>
        /// Will sync split children and sold transactions bundles.
        /// WILL NOT add / remove transactions.
        /// </summary>
        /// <param name="shareToSyncFrom"></param>
        /// <param name="shareToSync"></param>
        /// <param name="verifyHash">todo: describe verifyHash parameter on SyncShares</param>
        /// <param name="syncDividends">todo: describe syncDividends parameter on SyncShares</param>
        public static void SyncShares(Share shareToSyncFrom, Share shareToSync, bool verifyHash = true, bool syncDividends = false)
        {
            if (syncDividends)
            {
                shareToSync.Dividends.Clear();
                shareToSyncFrom.Dividends.ForEach(divTrans => shareToSync.Dividends.Add(new Dividend(divTrans.AsTransaction)));
            }

            shareToSync.RemoveAllPackages();

            // split transactions like in current clone
            foreach (var cloneTrans in shareToSyncFrom.Transactions)
            {
                // set trans sold if sold
                var boundTrans = shareToSync.GetTransById(cloneTrans.Id);
                boundTrans.SoldBy.Clear();
                boundTrans.SoldBy = new List<string>(cloneTrans.SoldBy);
                boundTrans.SplitChildren.Clear();
                boundTrans.SplitTransactions.Clear();

                // set split children
                foreach (var splitChild in cloneTrans.SplitChildren.OrderBy(s => s.Id))
                {
                    // create same split in boundshare
                    var splitTrans = boundTrans.Split(splitChild.Amount);
                    splitTrans.Id.Should().Be(splitChild.Id, "Id are not equal, is the sort order correct?");
                    splitTrans.SoldBy.Clear();
                    // set sold if split was sold
                    foreach (var soldTrans in splitChild.SoldBy)
                    {
                        splitTrans.SoldBy.Add(soldTrans);
                    }

                    splitTrans.Hash.Should().Be(splitChild.Hash, "split hash not equal");
                }

                cloneTrans.Hash.Should().Be(boundTrans.Hash, "trans hash not equal");
            }

            shareToSync.UpdateShareSummary();
            if (verifyHash)
                shareToSync.Hash.Should().Be(shareToSyncFrom.Hash, "Share hash not equal");
        }

        [XmlIgnore]
        public SolidColorBrush ColorUnpackagedSellTrans => (UnpackagedSellTrans == 0) ? Brushes.Black : Brushes.Red;

        /// <summary>
        /// For Xml, this should contain all Dividends. It will also be used from AllTransactions and therefor from getTransByType
        /// </summary>
        [XmlElement]
        public List<Dividend> Dividends { get; set; } = new List<Dividend>();

        [XmlIgnore]
        public decimal DividendSaldo => Dividends.Sum(d => d.Saldo);

        [XmlIgnore]
        public string Exchange { get; set; } = null;

        [XmlIgnore]
        public string Info
        {
            get
            {
                // calc current rate with all fees but only current open transactions
                decimal saldo = 0.00M;
                var amounts = new List<int>();
                var openBuyTrans = AllTransactions.Where(t => t.IsBuy && !t.SoldBy.Any());
                foreach (var t in openBuyTrans)
                {
                    amounts.Add(t.SplitOrTotalAmount);
                    saldo += t.Invested;
                }

                int amount = amounts.Sum();
                var ret = ""
                    + "Amount: " + amount + " = " + string.Join(" + ", amounts)
                    + "\nInvested: " + SharesOrgaCommon.Convert.ToCurrency(saldo)
                    + "\n1 Share: " + ((amount == 0) ? "-" : SharesOrgaCommon.Convert.ToCurrency((saldo / amount)));
                return ret;
            }
        }

        [XmlIgnore]
        public ObservableCollection<Share> AsCollection => new ObservableCollection<Share> { this };

        [XmlIgnore]
        public bool IsClosed => Amount.Equals(0) && Rate.Equals(0);

        [XmlAttribute]
        public string Isin { get; set; } = "";

        [XmlIgnore]
        public bool IsSelected { get; set; }

        [XmlAttribute(AttributeName = "MarketValRate", DataType = "decimal"), DefaultValue(0)]
        public decimal MarketValRate { get; set; } = 0.00M;

        [XmlAttribute(AttributeName = "MarketValDate", DataType = "dateTime")]
        public DateTime MarketValDate { get; set; } = DateTime.MinValue;

        //[XmlIgnore]
        //public string MarketValString { get; set; } = "<refresh>";

        [XmlAttribute]
        public string Name { get; set; } = "";

        [XmlIgnore]
        public IEnumerable<TransactionBase> PackagedTrans => Packages.SelectMany(p => p.AllTransactions);

        [XmlIgnore]
        public List<Package> Packages { get; set; } = new List<Package>();

        [XmlIgnore]
        public decimal PackSaldo => Packages.Sum(p => p.Saldo);

        [XmlIgnore]
        public decimal Rate { get; set; } = 0.00M;

        [XmlIgnore]
        public decimal Fee => -1 * CalcOrderFee.OrderFeeCalc.CalcIngDibaTradeGate(OpenSaldo, DateTime.Now);

        [XmlIgnore]
        public decimal Saldo { get; set; } = 0.00M;

        [XmlIgnore]
        public decimal OpenSaldo { get; set; } = 0.00M;

        [XmlIgnore]
        public List<TransactionBase> SelectedPackagedTrans => PackagedTrans.Where(t => t.IsSelected).ToList();

        [XmlIgnore]
        public List<Package> SelectedPackages => Packages.Where(t => t.IsSelected).ToList();

        [XmlIgnore]
        public List<Transaction> SelectedTrans => AllTransactions.Where(t => t.IsSelected).ToList();

        [XmlIgnore]
        public List<TransactionBase> SelectedUnPackagedTrans => UnPackagedTrans.Where(t => t.IsSelected).ToList();

        /// <summary>
        /// Used for deserialization, to access all transactions (including splitted ones) use AllTransactions
        /// </summary>
        [XmlElement("Order")]
        public List<Transaction> Transactions { get; set; } = new List<Transaction>();

        [XmlAttribute]
        public string UnderlyingBase
        {
            get
            {
                return underlayingBase;
            }
            set
            {
                if (underlayingBase != value)
                {
                    underlayingBase = value;
                    FirePropertyChanged(nameof(UnderlyingBase));
                }
            }
        }

        [XmlIgnore]
        public int UnpackagedSellTrans
        {
            get
            {
                int total = GetTransactionByType()[TransType.Sell].Count
                    + GetTransactionByType()[TransType.Knockout].Count;

                return total - Packages.Where(p => !p.IsDividend)
                    .Sum(pack => pack.SellTransactions.Count);
            }
        }

        [XmlIgnore]
        public IEnumerable<TransactionBase> UnPackagedTrans => AllTransactions.Except(PackagedTrans).OrderByDescending(t => t.Date);

        [XmlIgnore]
        public string WinLoss
        {
            get
            {
                return (MarketValRate.Equals(decimal.Zero)) ? "-.-- €" : SharesOrgaCommon.Convert.ToCurrency((MarketValRate * Amount) + OpenSaldo + Fee);
            }
        }

        [XmlIgnore]
        public string WinLossTotal
        {
            get
            {
                return (MarketValRate.Equals(decimal.Zero)) ? "-.-- €" : SharesOrgaCommon.Convert.ToCurrency((MarketValRate * Amount) + Saldo + Fee);
            }
        }

        public void FirePropertyChanged(string property)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }

        public List<Transaction> GetTransactionByType(params TransType[] types)
        {
            var validTypes = types.ToList();
            var list = new List<Transaction>();

            foreach (var trans in AllTransactions)
                if (validTypes.Contains(trans.Type))
                    list.Add(trans);

            return list;
        }

        public Dictionary<TransType, List<Transaction>> GetTransactionByType()
        {
            var dict = new Dictionary<TransType, List<Transaction>>();

            foreach (TransType transType in Enum.GetValues(typeof(TransType)))
                dict.Add(transType, new List<Transaction>());

            foreach (var trans in AllTransactions)
                dict[trans.Type].Add(trans);

            return dict;
        }

        public Transaction GetTransById(string id) => AllTransactions.FirstOrDefault(t => t.Id == id);

        public IEnumerable<Transaction> GetTransById(IEnumerable<string> ids) => AllTransactions.Where(t => ids.Contains(t.Id));

        public void RemoveAllPackages()
        {
            UpdatePackages();
            foreach (var packagedTrans in PackagedTrans)
                packagedTrans.SoldBy.Clear();
            Packages.Clear();
        }

        public void ReSplit(string id, IEnumerable<int> amounts)
        {
            var trans = GetTransById(id);
            trans.Unsplit();
            trans.Split(amounts.ToList());
        }

        public override string ToString() => $"{Name} ({Isin})";

        public void UnselectAllTrans()
        {
            AllTransactions.ForEach(trans => trans.IsSelected = false);
        }

        public void UnselectPackagedTrans() => SelectedPackagedTrans.ForEach(t => t.IsSelected = false);

        public void UnselectPackages() => Packages.ForEach(p => p.IsSelected = false);

        public void UnselectUnPackagedTrans() => SelectedUnPackagedTrans.ForEach(t => t.IsSelected = false);

        public List<Package> UpdatePackages()
        {
            Packages.Clear();

            // get trans and return empty list if no sell trans found
            var transactionByType = GetTransactionByType();
            if (transactionByType[TransType.Sell].Count
                + transactionByType[TransType.Knockout].Count
                + Dividends.Count
                == 0)
                return Packages;

            var soldTrans = transactionByType[TransType.Sell].OrderBy(trans => trans.Date)
                   .Concat(transactionByType[TransType.Knockout].OrderBy(trans => trans.Date));
            var buyTrans = transactionByType[TransType.Buy]
                   .Concat(transactionByType[TransType.SubRights])
                   .Concat(transactionByType[TransType.SplitBuy].OrderBy(trans => trans.Date));
            var buyTransWithSold = buyTrans.Where(b => b.SoldBy.Any() || b.SplitChildren.Any(s => s.SoldBy.Any()));

            /* Cases
            #A 2 trans = 1 buy -> 1 sell
            #B 3 trans = 1 buy -> 2 sell
            #C 3 trans = 2 buy -> 1 sell
            */

            var ignoredSell = new List<Transaction>();

            // find corresponding buy trans for current sold trans
            foreach (Transaction soldTran in soldTrans)
            {
                // the second sold trans of a buy trans (#B) will cause a second package, use ignore list
                if (ignoredSell.Contains(soldTran))
                    continue;

                // get all buy trans that are part of this current sold trans
                var assignedBuyTrans = new List<Transaction>(buyTrans.Where(b => b.SoldBy.Contains(soldTran.Id)));

                // if buy trans where found for current sold trans, create a new package
                if (assignedBuyTrans.Any())
                {
                    // add buy trans (#ABC)

                    // add sell trans (#ABC)
                    var assignedSellTrans = new List<Transaction>();

                    foreach (var b in assignedBuyTrans)
                    {
                        foreach (var s in b.SoldBy)
                        {
                            // get the share-sell trans that matches the current sold trans in the current buy trans
                            var sellTransByString = soldTrans.First(t => t.Id.Equals(s));
                            Common.AddIfNew<Transaction>(ignoredSell, sellTransByString);
                            Common.AddIfNew<Transaction>(assignedSellTrans, sellTransByString);
                        }
                        /*
                        foreach (var s in b.SplitChildren)
                        {
                           foreach (var splitSoldTrans in s.SoldBy)
                           {
                              Transaction sellTransByString = soldTrans.First(t => t.Id.Equals(splitSoldTrans));
                              Common.AddIfNew<Transaction>(ignoredSell, sellTransByString);
                              Common.AddIfNew<Transaction>(assignedSellTrans, sellTransByString);
                           }
                        }
                        */
                    }

                    Packages.Add(Package.CreatePackage(this, assignedBuyTrans, assignedSellTrans));
                }
            }

            Dividends.ForEach(d => Packages.Add(Package.CreatePackage(this, d)));

            //@TODO how to handle: create package for all unbundled transactions
            /*
            List<Transaction> allTrans = new List<Transaction>();
            foreach (var entry in dict)
                allTrans.AddRange(entry.Value);
            */

            // packages.Add(new Package() { Transactions = allTrans.Except(packaged).ToList() });

            return Packages;
        }

        /// <summary>
        /// Updates <see cref="Saldo"/>, <see cref="Amount"/>, <see cref="Rate"/>, <see cref="OpenSaldo"/> and <see cref="Packages"/>
        /// </summary>
        public void UpdateShareSummary()
        {
            Saldo = 0;
            Amount = 0;
            Rate = 0;
            OpenSaldo = 0;

            //TODO handle state? if (transaction.State == TransState.Executed)
            foreach (var trans in AllTransactions)
            {
                Saldo += trans.Invested;

                if (trans.IsBuy && trans.SoldBy.Count == 0)
                    OpenSaldo += trans.Invested;

                if (trans.IsBuy)
                    Amount += trans.SplitOrTotalAmount;
                else if (trans.IsSellOrKnockout)
                    Amount -= trans.SplitOrTotalAmount;

                if (trans.Parent == null)
                    trans.Parent = this;

                trans.SplitChildren.ForEach(s => s.Parent = s.Parent ?? trans);
            }

            if (Amount > 0)
                Rate = Math.Abs(MathRnd(OpenSaldo / Amount, 5));

            UpdatePackages();

            FirePropertyChanged(nameof(OpenSaldo));
            FirePropertyChanged(nameof(Saldo));
            FirePropertyChanged(nameof(DividendSaldo));
            FirePropertyChanged(nameof(PackSaldo));
        }

        private static string GetUrl(Share share)
        {
            if (SharesOrgaCommon.Convert.ToExchange(share.Exchange).Equals(SharesOrgaCommon.Types.Exchange.TRADEGATE))
            {
                return "http://www.tradegate.de/orderbuch.php?isin=" + share.Isin;
            }

            return "http://www.google.de/?q=" + share.Isin;
        }

        public void ReParentChildren()
        {
            Dividends.ForEach(div => div.Parent = this);

            foreach (var trans in Transactions)
            {
                trans.Parent = this;
                foreach (var split in trans.SplitChildren)
                {
                    split.Parent = trans;
                    trans.SplitTransactions.Add(split.AsTransaction);
                }
            }
        }

        [XmlIgnore]
        public string Hash
        {
            get
            {
                var data = new List<string> { Isin, Name, UnderlyingBase };
                data.AddRange(Dividends.Select(d => d.Hash).ToList());
                data.AddRange(Transactions.Select(t => t.Hash).ToList());
                return GetHash(data);
            }
        }

        public void Close(decimal finalSaldo, DateTime date, string idTag = "kno", string orderId = null)
        {
            // create final transaction
            decimal rate = finalSaldo / Amount;
            var closingTransaction = new Transaction
            {
                Amount = Amount,
                Rate = MathRnd(rate, 5),
                Currency = "EUR",
                Date = date,
                Fee = 0M,
                Parent = this,
                Type = TransType.Knockout
            };
            closingTransaction.Id = (!string.IsNullOrEmpty(orderId)) ? orderId : $"{idTag}." + closingTransaction.Hash;
            Transactions.Add(closingTransaction);

            var openTrans = Transactions.Where(t => t.IsBuy && !t.SoldBy.Any());
            var openAmount = openTrans.Sum(t => t.Amount);
            if (openAmount != closingTransaction.Amount)
            {
                MessageBox.Show($"The amount of the current open transactions ({openAmount}) does not match the closing transaction's amount ({closingTransaction.Amount})", "Error during Closing Share", MessageBoxButton.OK, MessageBoxImage.Exclamation);
                return;
            }

            Packages.Add(Package.CreatePackage(this, openTrans, new List<Transaction> { closingTransaction }));

            UpdateShareSummary();
        }
    }
}