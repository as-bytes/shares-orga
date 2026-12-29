/*
 * Date: 14.06.2015
 * Time: 05:18
 */


using FluentAssertions;
using System;
using System.Xml.Linq;
using System.Xml.Serialization;
using static SharesOrgaCommon.Common;
using static SharesOrgaCommon.Types;

namespace IngDiBaSharesOrga
{
    /// <summary>
    /// Description of Transaction.
    /// </summary>
    [Serializable]
    public class Dividend : TransactionBase
    {
        public Dividend()
        {
            Type = TransType.Dividend;
        }

        public Dividend(XElement transNode)
        {
            Date = SharesOrgaCommon.Convert.ToDate(transNode.Attribute(nameof(Date)).Value);
            Amount = SharesOrgaCommon.Convert.ToInt(transNode.Attribute(nameof(Amount)).Value);
            Rate = SharesOrgaCommon.Convert.ToDecimal(transNode.Attribute(nameof(Rate)).Value);
            Type = TransType.Dividend;
        }

        public Transaction AsTransaction
        {
            get
            {
                return new Transaction
                {
                    Id = Id,
                    Date = Date,
                    Amount = Amount,
                    Type = Type,
                    Rate = Rate,
                    Parent = Parent
                };
            }
        }

        public Dividend(Transaction transaction)
        {
            Id = transaction.Id;
            Date = transaction.Date;
            Amount = transaction.SplitOrTotalAmount;
            Amount.Should().NotBe(0, "Amount is 0");
            File = transaction.File;
            Rate = transaction.Rate;
            Parent = transaction;
            Type = TransType.Dividend;
        }

        [XmlIgnore]
        public override string Hash => GetHash(Date, Amount, Rate, Fee, TransType.Dividend);

        [XmlIgnore]
        public decimal Saldo => Rate * Amount;

        [XmlIgnore]
        public string Info => "Dividend " + SharesOrgaCommon.Convert.ToCurrency(Saldo);

        public override string ToString() => $"D{Id}:{Amount}x{Rate.ToString("F3")} {Currency}";
    }
}