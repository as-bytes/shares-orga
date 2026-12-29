using System;
using System.Collections.Generic;
using System.Xml.Serialization;

namespace IngDiBaSharesOrga
{
    [Serializable]
    [XmlRoot(Namespace = "http://www.as-bytes.com", ElementName = nameof(Shares))]
    public class XmlSerializerStructure
    {
        [XmlAttribute(AttributeName = nameof(LastSave))]
        public string LastSave { get; set; } = DateTime.Now.ToLocalTime().ToString();

        [XmlAttribute(AttributeName = nameof(OpenInvest))]
        public decimal OpenInvest { get; set; }

        [XmlAttribute(AttributeName = nameof(WinLoss))]
        public decimal WinLoss { get; set; }

        [XmlElement(nameof(Share))]
        public List<Share> Shares { get; set; }
    }
}