using FluentAssertions;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace IngDiBaSharesOrga.UiTemplates
{
    /// <summary>
    /// Interaction logic for SetPackages.xaml
    /// </summary>
    public partial class SetPackages : Window, INotifyPropertyChanged
    {
        public ObservableCollection<Transaction> UnpackagedTransactions { get; set; } = new ObservableCollection<Transaction>();

        public ObservableCollection<Package> Packages { get; set; } = new ObservableCollection<Package>();

        public Share CloneShare { get; set; }

        public Share BoundShare { get; set; }

        public bool HasChanges { get; set; } = false;

        public SetPackages(Share share)
        {
            BoundShare = share;
            CloneShare = SharesOrgaCommon.WpfHelper.DeepClone<Share>(share);
            CloneShare.UpdateShareSummary();

            foreach (Transaction trans in CloneShare.UnPackagedTrans.Where(t => !t.IsDividend))
                UnpackagedTransactions.Add(trans);

            foreach (var pack in CloneShare.Packages.OrderByDescending(p => p.Date))
                Packages.Add(pack);

            var _listCollectionView = CollectionViewSource.GetDefaultView(UnpackagedTransactions)
                      as ListCollectionView;
            if (_listCollectionView != null)
            {
                _listCollectionView.IsLiveSorting = true;
                _listCollectionView.CustomSort = new
                        CaseInsensitiveComparer(CultureInfo.InvariantCulture);
            }

            DataContext = this;

            InitializeComponent();

            this.Closing += ClosingDialog;

            try
            {
                ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, (ex.InnerException ?? ex).GetType().Name);
            }
        }

        private void ClosingDialog(object sender, CancelEventArgs e)
        {
            var result = MessageBoxResult.No;
            if (!BoundShare.Hash.Equals(CloneShare.Hash))
            {
                result = MessageBox.Show("Save changes?", "Save changes?", MessageBoxButton.YesNoCancel);
            }

            switch (result)
            {
                case MessageBoxResult.Cancel:
                    e.Cancel = true;
                    return;

                case MessageBoxResult.Yes:
                    HasChanges = true;
                    break;
            }
        }

        private enum ButtonState
        {
            Pack, UnPack, Split, UnSplit, None
        }

        private ButtonState PackButtonState { get; set; } = ButtonState.None;

        public event PropertyChangedEventHandler PropertyChanged;

        private void SetPackButton(ButtonState state)
        {
            PackButtonState = state;
            switch (state)
            {
                case ButtonState.Pack:
                    PackButtonEnabled = true;
                    PackButtonText = "Pack " + Environment.NewLine + SharesOrgaCommon.Convert.ToCurrency(UnpackagedTransactions.Where(t => t.IsSelected).Sum(t => t.Invested));
                    break;

                case ButtonState.UnPack:
                    PackButtonEnabled = true;
                    PackButtonText = "Unpack";
                    break;

                case ButtonState.Split:
                    PackButtonEnabled = true;
                    PackButtonText = "Split";
                    break;

                case ButtonState.UnSplit:
                    PackButtonEnabled = true;
                    PackButtonText = "Unsplit";
                    break;

                default:
                    PackButtonEnabled = false;
                    PackButtonText = "-";
                    break;
            }

            FirePropertyChanged(nameof(PackButtonEnabled));
            FirePropertyChanged(nameof(PackButtonText));
        }

        private void FirePropertyChanged(string property)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }

        public bool PackButtonEnabled { get; set; } = false;
        public string Status { get; set; } = "-";
        public string PackButtonText { get; set; } = "<=>";

        private IEnumerable<Transaction> SelectedTrans => UnpackagedTransactions.Where(t => t.IsSelected);

        private void CheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            Checkbox_Changed(sender, e, null);
            var selectedTrans = SelectedTrans;

            if (Packages.Any(p => p.IsSelected) && selectedTrans.Any())
                SetPackButton(ButtonState.None);
            else
                SetPackButtonState(selectedTrans);

            if (!selectedTrans.Any())
            {
                Status = "-";
                FirePropertyChanged(nameof(Status));
                return;
            }

            var totalAmount = selectedTrans.Sum(t => t.SplitOrTotalAmount * ((t.IsBuy) ? 1 : -1));
            var totalInvest = selectedTrans.Sum(t => t.Invested);

            if (totalAmount == 0)
                totalAmount = selectedTrans.Sum(t => t.SplitOrTotalAmount * ((t.IsBuy) ? 1 : 0));

            var statusText = $"#{selectedTrans.Count()}/{UnpackagedTransactions.Count()}\n";
            statusText += $"{totalAmount}x {SharesOrgaCommon.Common.MathRnd(totalInvest / totalAmount, 3)}\n";
            statusText += $"={SharesOrgaCommon.Convert.ToCurrency(totalInvest)}\n";
            Status = statusText;
            FirePropertyChanged(nameof(Status));
        }

        private void Tree_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            var item = (sender as ListView).SelectedItem as Transaction;
            if (item != null)
            {
                item.IsSelected = !item.IsSelected;
                item.FirePropertyChanged("IsSelected");
            }
        }

#pragma warning disable RECS0154 // Parameter is never used

        private void Checkbox_Changed(object sender, RoutedEventArgs e, MouseButtonEventArgs fe)
#pragma warning restore RECS0154 // Parameter is never used
        {
            var checkBox = Common.IfEqualsTypeReturnAsType<CheckBox>(sender);
            if (checkBox.IsChecked == false)
                return;

            var itemClicked = checkBox.DataContext as ITransaction;

            if (Common.IfEqualsTypeReturnAsType<Package>(itemClicked) != null)
            {
                foreach (var t in UnpackagedTransactions.Where(trans => !trans.IsSelected))
                {
                    t.IsSelected = false;
                    t.FirePropertyChanged("IsSelected");
                }
            }
            else
            {
                foreach (var p in Packages.Where(pack => !pack.IsSelected))
                {
                    p.IsSelected = false;
                    p.FirePropertyChanged("IsSelected");
                }
            }
        }

        private void SetPackButtonState(IEnumerable<Transaction> selectedTrans)
        {
            var buttonState = ButtonState.None;
            var atLeast1BuySelected = selectedTrans.Any(t => t.IsBuy);
            var atLeast1SellSelected = selectedTrans.Any(t => t.IsSellOrKnockout);
            var just1BuySelected = (selectedTrans.Count() == 1 && atLeast1BuySelected);

            if (just1BuySelected)
            {
                buttonState = ((selectedTrans.Single().IsSplitChild) ? ButtonState.UnSplit : ButtonState.Split);
            }
            else if (atLeast1BuySelected && atLeast1SellSelected)
            {
                var amountBuy = selectedTrans.Where(t => t.IsBuy).Sum(t => t.SplitOrTotalAmount);
                var amountSell = selectedTrans.Where(t => t.IsSellOrKnockout).Sum(t => t.SplitOrTotalAmount);
                buttonState = (amountBuy == amountSell) ? ButtonState.Pack : buttonState;
            }
            else if (Packages.Where(p => p.IsSelected).Count(s => !s.IsDividend) == 1)
            {
                buttonState = ButtonState.UnPack;
            }

            SetPackButton(buttonState);
        }

        private void AutoPackButton_Click(object sender, RoutedEventArgs e)
        {
            var packed = false;
            var finished = false;

            while (!finished)
            {
                // try to find for each sell a suitable buy
                foreach (var sell in UnpackagedTransactions.Where(t => t.IsSellOrKnockout))
                {
                    var buys = UnpackagedTransactions.Where(t => t.IsBuy);

                    // is one single buy enough?
                    var singleBuy = buys.FirstOrDefault(t => t.SplitOrTotalAmount.Equals(sell.SplitOrTotalAmount));
                    if (singleBuy != null)
                    {
                        sell.IsSelected = true;
                        sell.FirePropertyChanged("IsSelected");
                        singleBuy.IsSelected = true;
                        singleBuy.FirePropertyChanged("IsSelected");
                        SetPackButtonState(SelectedTrans);
                        if (PackButtonState.Equals(ButtonState.Pack))
                            PackButton_Click(null, null);
                        else
                            MessageBox.Show("Could not auto pack due to wrong button state: " + PackButtonState);

                        packed = true;
                        break;
                    }

                    // try to find multiple up to 2 for now
                    var minAmount = buys.Min(t => t.SplitOrTotalAmount);
                    var lowestBuy = buys.First(t => t.SplitOrTotalAmount.Equals(minAmount));
                    var diffToSell = sell.SplitOrTotalAmount - lowestBuy.SplitOrTotalAmount;
                    var nextBuy = buys.FirstOrDefault(t => t.SplitOrTotalAmount.Equals(diffToSell) && t != lowestBuy);
                    if (nextBuy != null)
                    {
                        sell.IsSelected = true;
                        sell.FirePropertyChanged("IsSelected");
                        lowestBuy.IsSelected = true;
                        nextBuy.IsSelected = true;
                        lowestBuy.FirePropertyChanged("IsSelected");
                        nextBuy.FirePropertyChanged("IsSelected");
                        SetPackButtonState(SelectedTrans);
                        if (PackButtonState.Equals(ButtonState.Pack))
                            PackButton_Click(null, null);
                        else
                            MessageBox.Show("Could not auto pack due to wrong button state: " + PackButtonState);

                        packed = true;
                        break;
                    }
                }
                finished = true;
            }

            if (!packed)
            {
                MessageBox.Show("Sorry, no packs could be identified automatically.", "Auto-Pack");
            }
        }

        private void PackButton_Click(object sender, RoutedEventArgs e)
        {
            switch (PackButtonState)
            {
                case ButtonState.UnSplit:
                case ButtonState.Split:
                    var transaction = UnpackagedTransactions.Single(t => t.IsSelected);
                    // splitted transaction was selected, offer to unsplit
                    if (transaction.IsSplitChild)
                    {
                        var ret = MessageBox.Show("Unsplit transaction?", "All splits of this transaction are removed?",
                         MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes);

                        if (ret == MessageBoxResult.Yes)
                        {
                            // to unsplit remove connection to original transaction
                            var parentTransactionThatWasSplitted = (transaction.Parent) as Transaction;
                            //@TODO parent of split is not correct!!!
                            Common.Assert.IsTrue(parentTransactionThatWasSplitted.RemoveSplit(transaction), "could not remove split from parent");
                            // remove transaction itself from treeview
                            Common.Assert.IsTrue(UnpackagedTransactions.Remove(transaction), "could not remove transaction from unpackaged transactions");
                            
                            // update parent split parent if soldby, unpack as well
                            if (UnpackagedTransactions.Contains(parentTransactionThatWasSplitted))
                            {
                                Common.Assert.IsTrue(UnpackagedTransactions.Remove(parentTransactionThatWasSplitted), "could not remove transaction from unpackaged transactions");
                                UnpackagedTransactions.Add(parentTransactionThatWasSplitted);
                            }
                            else
                            {
                                var parentPack = Packages.Single(p => p.AllTransactions.Contains(parentTransactionThatWasSplitted));
                                UnPackPackage(parentPack);
                            }
                            
                            
                        }
                    }
                    // unsplitted transaction was selected, request amount to split
                    else
                    {
                        var alreadySplitted = (transaction as Transaction).SplitChildrenAmount;
                        int? splitAmount = Common.RequestInt("Enter amount", this, 1, transaction.Amount - alreadySplitted);
                        if (splitAmount != null)
                        {
                            // create split transaction
                            var splitTrans = (transaction as Transaction).Split(splitAmount.Value);
                            // add split below parent transaction
                            transaction.IsSelected = false;
                            transaction.FirePropertyChanged("IsSelected");
                            var index = UnpackagedTransactions.IndexOf(transaction);
                            UnpackagedTransactions.Insert(index + 1, splitTrans.AsTransaction);

                            var prevPos = UnpackagedTransactions.IndexOf(transaction);
                            Common.Assert.IsTrue(UnpackagedTransactions.Remove(transaction), "could not remove transaction from unpackaged transactions");
                            UnpackagedTransactions.Insert(prevPos, transaction);
                        }
                    }
                    break;

                case ButtonState.UnPack:
                    // get selected package and unpack
                    var selectedPack = Packages.Single(p => p.IsSelected);
                    selectedPack.IsSelected = false;
                    UnPackPackage(selectedPack);
                    break;

                case ButtonState.Pack:
                    // get selected package and unpack
                    var selectedTrans = UnpackagedTransactions.Where(t => t.IsSelected);
                    var newPack = Transaction.Pack(selectedTrans);
                    selectedTrans.ToList().ForEach(t =>
                    {
                        t.IsSelected = false;
                        UnpackagedTransactions.Remove(t);
                    });


                    // add in correct order
                    var wasPackInserted = false;
                    for (int i = 0; i < Packages.Count; i++)
                    {
                        var dateInList = Packages[i].Date;
                        if (newPack.Date > dateInList)
                        {
                            Packages.Insert(i, newPack);
                            wasPackInserted = true;
                            break;
                        }
                    }

                    if (!wasPackInserted)
                        Packages.Add(newPack);
                    break;
            }

            FirePropertyChanged(nameof(UnpackagedTransactions));

            SetPackButtonState(SelectedTrans);
        }

        private void UnPackPackage(Package selectedPack)
        {
            Packages.Remove(selectedPack);

            // add to unpacked transactions in correct order
            foreach (var toAdd in selectedPack.AllTransactions)
            {
                // remove assigned sold transactions
                var toAddTrans = toAdd as Transaction;
                if (toAddTrans.IsBuy && toAddTrans.SoldBy.Any())
                    toAddTrans.SoldBy.Clear();

                // insert in the correct index according to date
                var olderTrans = UnpackagedTransactions.OrderBy(t => t.Date).FirstOrDefault(t => toAddTrans.Date > t.Date);
                var insertAt = (olderTrans == null) ? UnpackagedTransactions.Count : UnpackagedTransactions.IndexOf(olderTrans);
                UnpackagedTransactions.Insert(insertAt, toAddTrans);
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
    }
} //487