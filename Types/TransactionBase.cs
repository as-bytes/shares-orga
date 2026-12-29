/*
 * Date: 14.06.2015
 * Time: 05:18
 */

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text;
using System.Windows.Media;
using System.Xml.Serialization;
using static SharesOrgaCommon.Common;
using static SharesOrgaCommon.Types;

namespace IngDiBaSharesOrga
{
    [Serializable]
    public abstract class TransactionBase : ITransaction, INotifyPropertyChanged
    {
        [XmlIgnore]
        public decimal ExchangeRate { get; set; } = 0M;

        [XmlElement]
        public List<string> SoldBy = new List<string>();

        [XmlElement]
        public bool Sold => SoldBy.Count > 0;

        [XmlIgnore]
        public string SoldTransactionsAsString => string.Join(", ", SoldBy);

        [XmlIgnore]
        public string File { get; set; }

        [field: NonSerialized]
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>
        /// Don't use. Contains the original amount, the split amount is calculated via SplitOrTotalAmount
        /// Unless it's a split child, Amount and SplitOrTotalAmount reflect the same.
        /// </summary>
        [XmlAttribute]
        public int Amount { get; set; } = 0;

        private Dictionary<TransType, string> mapTypeToColor = new Dictionary<TransType, string>
        {
            { TransType.Buy, "#ffdddd" },
            { TransType.SubRights, "#ffdddd" },
            { TransType.SplitBuy , "#ddddff" },
            { TransType.Dividend, "#ffdd00" },
            { TransType.Sell, "#ddffdd"},
            { TransType.Knockout, "#ddffdd"},
            { TransType.Unknown, "#ffffdd"},
        };

        [XmlIgnore]
        public SolidColorBrush BackgroundColor
         => new BrushConverter().ConvertFrom(mapTypeToColor[Type]) as SolidColorBrush;

        [XmlIgnore]
        public SolidColorBrush Color => (Invested < 0) ? Brushes.Red : Brushes.Green;

        [XmlAttribute]
        public DateTime Date { get; set; } = new DateTime(1, 1, 1);

        [XmlIgnore]
        public string DateAsString => Date.ToString("yyyy-MM-dd");
        
        [XmlIgnore]
        public string RateAsString => $"{Rate.ToString("0.000")} €";
        
        [XmlIgnore]
        public string ShareName { get; set; } = "";

        /// <summary>
        /// This is a partial transaction (split) of a bigger transaction (split parent)
        /// </summary>
        [XmlIgnore]
        public bool IsSplitChild { get; set; } = false;

        [XmlAttribute]
        public string Currency { get; set; } = "EUR";

        [XmlAttribute]
        public decimal Fee { get; set; } = 0.00M;
        
        [XmlIgnore]
        public string FeeAsString => $"{Fee.ToString("0.00")} €";

        [XmlAttribute]
        public decimal Discount { get; set; } = 0.00M;

        public abstract string Hash { get; }

        [XmlAttribute]
        public string Id { get; set; } = "";

        [XmlIgnore]
        public virtual decimal Invested => MathRnd((Amount * Rate * ((Type == TransType.Buy || Type == TransType.SubRights) ? -1 : 1)) + Fee + Discount);

        [XmlIgnore]
        public bool IsBuy => Type.Equals(TransType.Buy) || Type.Equals(TransType.SubRights);

        [XmlIgnore]
        public bool IsDividend => Type.Equals(TransType.Dividend);

        [XmlIgnore]
        public string Isin => (Parent as Transaction)?.Isin ?? (Parent as Share)?.Isin ?? "";

        [XmlIgnore]
        public bool IsSelected { get; set; }

        [XmlIgnore]
        public bool IsSellOrKnockout => Type.Equals(TransType.Sell) || Type.Equals(TransType.Knockout);

        private object parent;

        [XmlIgnore]
        public object Parent
        {
            get
            {
                return parent;
            }
            set
            {
                parent = value;
                if (value.GetType().Equals(typeof(Share)) && (this as Transaction) != null && (this as Transaction).IsSplitChild)
                {
                    throw new Exception("invalid parent type");
                }
            }
        }

        [XmlAttribute]
        public decimal Rate { get; set; } = 0.0M;

        [XmlAttribute]
        public TransType Type { get; set; } = TransType.Unknown;

        public IList<String> Errors { get; } = new List<String>();

        public void FirePropertyChanged(string property)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }

        public string ToJson()
        {
            var builder = new StringBuilder();

            builder.AppendLine("{");
            foreach (PropertyDescriptor descriptor in TypeDescriptor.GetProperties(this).Sort())
            {
                var name = descriptor.Name;
                var value = descriptor.GetValue(this);

                var isListString = value is IList<string>;
                var isListTrans = value is IEnumerable<object>;

                if (!isListString && !isListTrans)
                {
                    builder.AppendLine($"\t{name} : {value},");
                }
                else
                {
                    var objects = new List<string>();
                    if (isListString)
                        (value as List<string>).ForEach(v => objects.Add(v));
                    else if (isListTrans)
                        foreach(var obj in (value as IEnumerable<object>))
                            objects.Add(obj.ToString());

                    builder.AppendLine($"\t{name} : ");
                    builder.AppendLine($"\t{{");
                    objects.ForEach(obj => builder.AppendLine($"\t\t{obj},"));
                    builder.AppendLine($"\t}}");
                }
            }

            builder.AppendLine("}");

            return builder.ToString();
        }
    }
}