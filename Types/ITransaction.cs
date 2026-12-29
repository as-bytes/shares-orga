using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Media;
using static SharesOrgaCommon.Types;

namespace IngDiBaSharesOrga
{
    public interface ITransaction : INotifyPropertyChanged
    {
        /// <summary>
        /// Amount of shares
        /// </summary>
        int Amount { get; }

        string File { get; set; }

        SolidColorBrush BackgroundColor { get; }
        SolidColorBrush Color { get; }

        /// <summary>
        /// When transaction was executed
        /// </summary>
        DateTime Date { get; set; }

        string Hash { get; }
        string Id { get; set; }
        string Isin { get; }

        /// <summary>
        /// Is this transaction currently selected / highlighted
        /// </summary>
        bool IsSelected { get; set; }

        /// <summary>
        /// Cash the transaction was executed for can never be negative
        /// </summary>
        decimal Rate { get; }

        /// <summary>
        /// Fee the transaction had. (Dividends and Splits do not have fees)
        /// </summary>
        decimal Fee { get; set; }

        /// <summary>
        /// The actual money, Rate * Amount + Fee
        /// </summary>
        decimal Invested { get; }

        /// <summary>
        /// A message such as "duplicate" or "wrong date"... identifying issues with this transaction
        /// </summary>
        IList<String> Errors { get; }

        /// <summary>
        /// Type of transaction, see IsBuy, IsSell, IsDividend...
        /// </summary>
        TransType Type { get; set; }

        /// <summary>
        /// Dividends have a Share as parent, transaction as well, unless if their split their parent is the original transaction
        /// </summary>
        object Parent { get; set; }

        string ShareName { get; set; }

        /// <summary>
        /// Bought transaction - Money gone
        /// </summary>
        bool IsBuy { get; }

        /// <summary>
        /// Sold transaction - Money returned / or knockout
        /// </summary>
        bool IsSellOrKnockout { get; }

        /// <summary>
        /// Dividend transactions
        /// </summary>
        bool IsDividend { get; }

        /// <summary>
        /// Formatted date
        /// </summary>
        string DateAsString { get; }

        void FirePropertyChanged(string v);
    }
}