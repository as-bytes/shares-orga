/*
 * Date: 14.06.2015
 * Time: 05:18
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using System.Xml.XPath;

namespace IngDiBaSharesOrga
{
    public class Xml
    {
        private XDocument xmlDoc;

        public Xml(string pathToXml)
        {
            if (pathToXml == null)
                throw new NullReferenceException("null not allowed as path to xml");

            XmlPath = pathToXml;
            xmlDoc = Load(XmlPath);
        }

        public string XmlPath { get; set; }

        public string Print()
        {
            var stringBuilder = new StringBuilder();

            var settings = new XmlWriterSettings
            {
                OmitXmlDeclaration = true,
                Indent = true,
                NewLineOnAttributes = true
            };

            using (var xmlWriter = XmlWriter.Create(stringBuilder, settings))
            {
                xmlDoc.Save(xmlWriter);
            }

            return stringBuilder.ToString();
        }

        public static XDocument Load(string xmlPath)
        {
            if (!File.Exists(xmlPath))
            {
                return new XDocument(new XDeclaration("1.0", "utf-8", "yes"), new XElement("Transactions"));
            }
            
            try
            {
                return XDocument.Load(xmlPath);
            }
            catch (Exception ex)
            {
                throw new Exception("Could not parse file at: " + xmlPath + ", due to: " + ex.Message);
            }
        }

        public static T Deserialize<T>(StringBuilder xmlData) => Deserialize<T>(xmlData.ToString());

        public static T Deserialize<T>(string filePath)
        {
            var xmlReaderSettings = new XmlReaderSettings
            {
                CloseInput = true,
                IgnoreComments = true
            };

            using (var xmlReader = XmlReader.Create(filePath, xmlReaderSettings))
            {
                return (T)new XmlSerializer(typeof(T)).Deserialize(xmlReader);
            }
        }

        public static void Serialize<T>(T obj, string filePath)
        {
            var xmlWriterSettings = new XmlWriterSettings
            {
                CloseOutput = true,
                Indent = true,
                Encoding = Encoding.UTF8,
                WriteEndDocumentOnClose = true
            };

            using (var xmlWriter = XmlWriter.Create(filePath, xmlWriterSettings))
            {
                new XmlSerializer(typeof(T)).Serialize(xmlWriter, obj);
            }
        }

        public static StringBuilder Serialize<T>(T obj)
        {
            var stringBuilder = new StringBuilder();
            var xmlWriterSettings = new XmlWriterSettings
            {
                CloseOutput = true,
                Indent = true,
                Encoding = Encoding.UTF8,
                WriteEndDocumentOnClose = true
            };

            using (var xmlWriter = XmlWriter.Create(stringBuilder, xmlWriterSettings))
            {
                new XmlSerializer(typeof(T)).Serialize(xmlWriter, obj);
            }

            return stringBuilder;
        }

        public string Save(bool backUp = true)
        {
            if (backUp)
            {
                var xmlPathDir = Path.GetDirectoryName(XmlPath) + "\\Backup\\";
                var counter = Directory.GetFiles(xmlPathDir, Path.GetFileName(XmlPath) + "*.bak", SearchOption.TopDirectoryOnly).Length;
                var backUpFile = string.Format("{0}.{1:000}.bak", xmlPathDir, ++counter);
                Common.Log("Backups created so far: " + counter);
                if (counter <= 999)
                    SharesOrgaCommon.FileUtils.SafeCopy(XmlPath, backUpFile, true);

                if (counter % 100 == 0)
                {
                    var choice = MessageBox.Show("There are " + counter
                    + " backup files now, after 999 files no further backup is created and you should remove old backups manually from:\n\n"
                    + xmlPathDir + "\n\nDo you want to open this location now?", counter + " backup files created so far",
                       MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes);

                    if (choice.Equals(MessageBoxResult.Yes))
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = xmlPathDir,
                            UseShellExecute = true,
                            Verb = "open"
                        });
                    }
                }
            }

            Common.Log("xml got saved at: " + XmlPath);
            var failSafe = Path.GetTempFileName();
            try
            {
                xmlDoc.Root.SetAttributeValue("LastSave", DateTime.Now.ToLocalTime());
                xmlDoc.Save(XmlPath);
                return string.Empty;
            }
            catch (Exception ex)
            {
                xmlDoc.Save(failSafe);
                return Common.Log("Could not save transactions xml at: " + XmlPath + ", a copy was saved as backup to: " + failSafe, ex);
            }
        }

        public IEnumerable<XElement> GetNodes() => xmlDoc.Root.Elements();

        public XElement GetNode(string nodeName, string attributeName, string attributeValue, bool createIfNew = false)
        {
            var getNode = xmlDoc.Root.XPathSelectElement($"./{nodeName}[@{attributeName}={attributeValue}]");

            if (getNode == null && createIfNew)
            {
                Common.Log("node was not found, creating node: " + nodeName);
                getNode = new XElement(nodeName);
                getNode.Add(new XAttribute(attributeName, attributeValue));
                xmlDoc.Root.Add(getNode);
            }

            return getNode;
        }

        public XElement GetNode(string nodeName, bool createIfNew = false)
        {
            var getNode = xmlDoc.Root.XPathSelectElement("./" + nodeName);

            if (getNode == null && createIfNew)
            {
                Common.Log("node was not found, creating node: " + nodeName);
                getNode = new XElement(nodeName);
                xmlDoc.Root.Add(getNode);
            }

            return getNode;
        }

        public static IEnumerable<XElement> GetChildrenOfNode(XElement isinNode) => isinNode.XPathSelectElements("./Order");

        public static XElement GetChildOfNode(XElement parentNode, string orderId, bool createIfNew = false)
        {
            var childNode = parentNode.XPathSelectElement("./Order[@Id='" + orderId + "']");

            if (childNode == null && createIfNew)
            {
                Common.Log("node was not found, creating node: " + orderId);
                childNode = new XElement(orderId);
                parentNode.Add(childNode);
            }
            else if (childNode != null)
                Common.Log("child {0} found for node {1}", new object[] { orderId, parentNode.Name });
            else
                Common.Log("no child {0} found for node {1}", new object[] { orderId, parentNode.Name });

            return childNode;
        }

        public XElement AddNode(object nodeName)
        {
            var newNode = new XElement(nodeName.ToString());
            xmlDoc.Root.Add(newNode);
            return newNode;
        }
    }
}