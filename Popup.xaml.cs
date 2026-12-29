/*
 * Date: 14.06.2015
 * Time: 22:38
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace IngDiBaSharesOrga
{
   /// <summary>
   /// Interaction logic for Popup.xaml
   /// </summary>
   public partial class Popup : Window
   {
      public static void Show(string text, string title = "", Window owner = null)
      {
         var tmp = new Popup(text, title, owner);
      }

      public Popup(string text, string title = "", Window owner = null)
      {
         InitializeComponent();
         if (owner != null)
            this.Owner = owner;
         this.Title = title;
         this.PopupText.Text = text;
         this.ShowDialog();
      }
   }
}