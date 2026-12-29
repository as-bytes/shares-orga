/*
 * Date: 14.06.2015
 * Time: 05:18
 */

using FluentAssertions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Xml.Serialization;
using static SharesOrgaCommon.Common;
using static SharesOrgaCommon.Types;

namespace IngDiBaSharesOrga
{
    /// <summary>
    /// Description of Transaction.
    /// </summary>
    [Serializable]
    public class Transaction : TransactionBase, IComparable
    {
        /// <summary>
        /// If buy negative, if not it's a positive value.
        /// </summary>
        [XmlIgnore]
        public override decimal Invested => MathRnd((SplitOrTotalAmount * Rate * ((IsBuy) ? -1 : 1)) + Fee + Discount);

        public static void SetSold(Transaction assignedBuyTrans, Transaction assignedSellTrans)
        {
            SetSold(new Transaction[] { assignedBuyTrans }, new Transaction[] { assignedSellTrans });
        }

        public static void SetSold(IEnumerable<TransactionBase> assignedBuyTrans, IEnumerable<TransactionBase> assignedSellTrans)
        {
            foreach (var buyTransaction in assignedBuyTrans)
            {
                if (buyTransaction.SoldBy.Count != buyTransaction.SoldBy.Distinct().Count())
                {
                    throw new Exception("seems there a duplicates in SoldTransactions - Investigate for: "
                        + buyTransaction.ShareName + " - " + buyTransaction.Id);
                }
                else
                {
                    buyTransaction.SoldBy.Clear();
                    buyTransaction.SoldBy.AddRange(assignedSellTrans.Select(sellTransaction => sellTransaction.Id));
                }
            }
        }

        [XmlIgnore]
        public decimal InvestedMarketVal
        {
            get
            {
                if (Parent == null) return 0;
                var parent = Parent as Share ?? (Parent as Transaction).Parent as Share;
                return MathRnd((SplitOrTotalAmount * parent.MarketValRate * ((IsBuy) ? -1 : 1)));
            }
        }

        [XmlElement("Splits")]
        public List<SplitTransaction> SplitChildren { get; set; } = new List<SplitTransaction>();

        /// <summary>
        /// A list where all SplitTransactions are converted to normal Transactions
        /// </summary>
        [XmlIgnore]
        public List<Transaction> SplitTransactions = new List<Transaction>();

        public bool RemoveSplit(Transaction transaction)
        {
            if (this.IsSplitChild)
                return (this.Parent as Transaction).RemoveSplit(transaction);

            var split = this.SplitChildren.Single(s => s.AsTransaction.Hash.Equals(transaction.Hash));
            return this.SplitChildren.Remove(split) && SplitTransactions.Remove(transaction);
        }

        public bool RemoveSplit(SplitTransaction split)
        {
            if (this.IsSplitChild)
                return (this.Parent as Transaction).RemoveSplit(split);

            var transaction = this.SplitTransactions.Single(t => t.Hash.Equals(split.Hash));
            return this.SplitChildren.Remove(split) && SplitTransactions.Remove(transaction);
        }

        [XmlIgnore]
        public int SplitChildrenAmount => SplitChildren.Sum(s => s.Amount);

        /// <summary>
        /// If split, will return split amount, if split parent will return left over amount (for total use InternalAmount)
        /// </summary>
        [XmlIgnore]
        public int SplitOrTotalAmount
        {
            get
            {
                // not sure if this calcs now correct Splits.Total was Splits.Sum(s => s.InternalAmount) before

                var amount = (SplitChildren.Any()) ? Amount - SplitChildrenAmount : Amount;
                if (amount < 0)
                    throw new Exception("Amount cannot be negative");

                return amount;
            }
            set
            {
                Amount = value;
            }
        }

        [XmlIgnore]
        public string AmountAfterSplitString
        {
            get
            {
                if (SplitChildren.Any())
                    return SplitOrTotalAmount + "\\" + Amount;

                // @TODO still necessary?
                if (IsSplitChild)
                    return SplitOrTotalAmount + "\\" + (Parent as Transaction).Amount;

                return "" + SplitOrTotalAmount;
            }
        }

        [XmlIgnore]
        public string AmountRateAsString => $"{SplitOrTotalAmount}x{Rate.ToString("0.000")} €";

        [XmlIgnore]
        public Visibility ContainsSplits => (SplitChildren.Any()) ? Visibility.Visible : Visibility.Hidden;

        [XmlIgnore]
        public override string Hash => GetHash(Id, Date, SplitOrTotalAmount, Amount, Rate, Fee, Type, State, string.Join(",", SoldBy), string.Join("", SplitChildren.Select(s => s.Hash)));

        [XmlIgnore]
        public bool IsExpanded { get; set; } = false;

        [XmlIgnore]
        public string Info
        {
            get
            {
                var ret = "";
                // @TODO still necessary?
                if (IsSplitChild)
                    ret += "Split " + SplitOrTotalAmount + "/" + (Parent as Transaction).Amount;
                else if (SplitChildren.Any())
                    ret += "Splitted (" + Amount + ": " + string.Join(", ", SplitChildren.Select(s => s.Amount)) + ")";
                else
                    ret += "Unsplitted";

                return ret;
            }
        }

        [XmlIgnore]
        public string SoldByAsString => string.Join(", ", SoldBy);

        [XmlIgnore]
        public TransState State { get; set; }

        /*
            * Calulate up-till-now-open-total-saldo for month
            * Dividend are not included, those go directly onto the cash account
            * Fee's are included as a negative saldo, if a transaction was split, only the parent adds the fee
            * Knockouts are basically sell transaction (forced sell that is)
            *
            * The aim of this is to see how much money is currently (month) invested into my depot, because it
            * seems the number displayed online does not fit the actual invest (Apr 2015 shows 50k where as calced
            * by account statement it should be at least 51k invested into the depot).
            *
        */
        public static decimal GetOpenInvestUpToThisMonth(DateTime dateMax, params Transaction[] transactions)
        {
            var totalOpenInvest = 0.0M;
            if (transactions == null)
            {
                return totalOpenInvest;
            }

            var endOfMonth = new DateTime(dateMax.Year, dateMax.Month, DateTime.DaysInMonth(dateMax.Year, dateMax.Month));

            var onlyBuyUpToThisMonth = transactions.Where(t => t != null && t.IsBuy && DateTime.Compare(t.Date, endOfMonth) < 1);

            //Parallel.ForEach(onlyBuyUpToThisMonth, (transaction) =>
            totalOpenInvest = onlyBuyUpToThisMonth.AsParallel().Sum(transaction =>
            {
                var isSoldBeforeEndOfMonth = false;
                var isBeforeEndOfMonth = DateTime.Compare(transaction.Date, endOfMonth) < 1;

                var soldSplits = transaction.SplitChildren.Where(s => s.SoldBy.Any()).ToList();

                // transaction or split parent that is sold
                if (!transaction.IsSplitChild && transaction.SoldBy.Any())
                {
                    var sellTrans = transactions.Single(t => t.Id.Equals((transaction.SoldBy.First())));
                    isSoldBeforeEndOfMonth = DateTime.Compare(sellTrans.Date, endOfMonth) < 1;
                    if (isBeforeEndOfMonth && !isSoldBeforeEndOfMonth)
                    {
                        return transaction.Invested;
                    }
                }
                // split child ...
                else if (transaction.IsSplitChild)
                {
                    // check if parent is in the future
                    var parent = transaction.Parent as Transaction;
                    if (DateTime.Compare(parent.Date, endOfMonth) <= 0)
                    {
                        // ... but not sold, ignore
                        //@TODO if the parent was sold already and the split still is open, it shouldnt be ignored.
                        if (!transaction.SoldBy.Any())
                        {
                            return transaction.Invested;
                        }
                        // ... otherwise check date and add if sold after end of month
                        else
                        {
                            // @TODO wont the first cause problems?
                            var splitChildSellTrans = transactions.Single(t => t.Id.Equals((transaction.SoldBy.First())));
                            // if split was not sold before the end of month, add it
                            if (DateTime.Compare(splitChildSellTrans.Date, endOfMonth) > 0)
                            {
                                return transaction.Invested;
                            }
                        }
                    }
                }
                // not a split child, but a split parent with sold splits, check for left amount
                else if (soldSplits.Any())
                {
                    var leftOverAmount = transaction.Amount;
                    // get split amount that was sold before end of month (that is not open anymore)
                    foreach (var soldSplit in soldSplits)
                    {
                        // @TODO wont the first cause problems?
                        var sellTrans = transactions.Single(t => t.Id.Equals((soldSplit.SoldBy.First())));
                        // if split was not sold before the end of month, substract its amount
                        leftOverAmount -= soldSplit.Amount;
                    }

                    // even if leftOverAmount is 0, the amount of fee is still added
                    // but the transaction (if full split) should not exist anymore
                    // what to do with the fee??? allow 0 Amount parent split to be added to a package for the fee???
                    var leftOverOpenInvested = (leftOverAmount == 0) ? 0 : MathRnd((leftOverAmount * transaction.Rate * ((transaction.IsBuy) ? -1 : 1)) + transaction.Fee);

                    return leftOverOpenInvested;
                }
                else if (isBeforeEndOfMonth && !isSoldBeforeEndOfMonth)
                {
                    return transaction.Invested;
                }

                return 0;
            });

            return totalOpenInvest;
        }

        public static explicit operator Transaction(Dividend div)
        {
            return new Transaction
            {
                Rate = div.Rate,
                Amount = div.Amount,
                Date = div.Date,
                Type = TransType.Dividend,
                Parent = div.Parent
            };
        }

        public Transaction Clone(object parent) => new Transaction
        {
            Id = Id,
            Parent = parent,
            Date = Date,
            Amount = Amount,
            Rate = Rate,
            Fee = Fee,
            SplitTransactions = new List<Transaction>(SplitTransactions),
            IsSplitChild = IsSplitChild,
            Type = Type,
            State = State,
            Currency = Currency,
            SoldBy = new List<string>(SoldBy),
            SplitChildren = new List<SplitTransaction>(SplitChildren)
        };

        public string InternalHashCode => GetHashCode().ToString().PadLeft(10, '0');

        public static Package Pack(params Transaction[] transactions)
        {
            return Pack(transactions.AsEnumerable());
        }

        public static Package Pack(IEnumerable<Transaction> transactions)
        {
            var buy = transactions.Where(t => t.IsBuy);
            var sell = transactions.Where(t => t.IsSellOrKnockout);
            return Package.CreatePackage(buy.First().Parent as Share, buy, sell);
        }


        public void Split(List<int> splits)
        {
            splits.ForEach(split => Split(split));
        }

        public SplitTransaction Split(int amount)
        {
            return new SplitTransaction(this, amount);
        }

        public override string ToString() => $"{Type.ToString()[0]}{Id}: {SplitOrTotalAmount} x {Rate.ToString("F3")} {Currency}"
            + ((IsSplitChild) ? " Split" : (SplitChildren.Any()) ? " Splitted" : "");

        public void Unsplit()
        {
            SplitChildren.Clear();
            SplitTransactions.Clear();
        }

        public int CompareTo(object obj)
        {
            if (typeof(Transaction) == obj.GetType())
            {
                var same = Date.CompareTo((obj as Transaction).Date);
                if (same > 0)
                    return -1;
                if (same < 0)
                    return 1;
            }

            return 0;
        }
    }

    [Serializable]
    public class SplitTransaction : TransactionBase
    {
        public SplitTransaction(Transaction transaction, int amount)
        {
            Parent = transaction;
            Parent.Should().NotBe(typeof(Share), "Parent is not a transaction!");
            Id = transaction.Id + "#" + transaction.SplitChildren.Count + 1.ToString("00");
            Type = TransType.Buy;
            Amount = amount;
            Date = transaction.Date;
            Rate = transaction.Rate;
            (Parent as Transaction).SplitTransactions.Add(this.AsTransaction);
            (Parent as Transaction).SplitChildren.Add(this);
        }

        public SplitTransaction()
        {
        }

        [XmlIgnore]
        public Transaction AsTransaction
        {
            get
            {
                Parent.GetType().Should().NotBe(typeof(Share), "Splits cannot have a share as parent, only a transaction.");
                return new Transaction
                {
                    Id = Id,
                    Amount = Amount,
                    SoldBy = SoldBy,
                    Date = Date,
                    Type = Type,
                    Rate = Rate,
                    Parent = Parent,
                    IsSplitChild = true
                };
            }
        }

        [XmlIgnore]
        public string Info => "Split " + Amount + "/" + (Parent as Transaction).Amount;

        [XmlIgnore]
        public override string Hash => GetHash(Id, Amount, string.Join("", SoldBy));

        public override string ToString() => Id + Amount + string.Join("", SoldBy);
    }
}