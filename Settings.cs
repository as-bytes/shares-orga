/*
 * Date: 06/18/2015
 * Time: 21:17
 */

using System;
using System.IO;
using System.Xml.Linq;

namespace IngDiBaSharesOrga
{
   /// <summary>
   /// Description of Settings.
   /// </summary>
   public class Settings
   {
      private bool hasChanged;

      private XElement root;

      public string SettingsPath { get; private set; }

      public static string AppFolder =>
          Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
              typeof(Settings).Namespace) + "\\";

      public Settings()
      {
        SettingsPath = AppFolder + "IngDiBaSharesOrga.settings";
         if (!Directory.Exists(AppFolder + "Imported"))
            Directory.CreateDirectory(AppFolder + "Imported");
         if (!Directory.Exists(AppFolder + "Backup"))
            Directory.CreateDirectory(AppFolder + "Backup");
      }

      public XElement Load()
      {
         if (root == null)
         {
            if (!File.Exists(SettingsPath))
            {
               Common.Log("no settings found, creating file");
               return Save();
            }

            return Reload();
         }

         return root;
      }

      public XElement Reload() => (root = XDocument.Load(SettingsPath).Root);

      public XElement Save()
      {
         if (root == null)
         {
            var xdoc = new XDocument(
                new XDeclaration("1.0", "utf-8", "yes"),
                new XElement(nameof(Settings)));
            xdoc.Add(new XComment("config file for IngDibaSharesOrga"));
            root = xdoc.Root;
         }

         if (hasChanged)
         {
            root.Document.Save(SettingsPath);
            hasChanged = false;
         }

         return root;
      }

      public string XmlFilePath => "xmlFilePath";

      public string LastPathImport => "lastImportPath";

      private XElement GetNode(string key) => Load().Element(key);

      public string GetOrDefault(string key, string defaultValue)
      {
         var setValue = Get(key);
         if (setValue == null)
         {
            Set(key, defaultValue);
            hasChanged = true;
         }

         return setValue;
      }

      public string Get(string key) => GetNode(key)?.Value;

      public Settings Set(string key, string value)
      {
         var node = GetNode(key);
         if (node != null)
            node.SetValue(value);
         else
            root.Add(new XElement(key, value));

         hasChanged = true;

         return this;
      }
   }
} 