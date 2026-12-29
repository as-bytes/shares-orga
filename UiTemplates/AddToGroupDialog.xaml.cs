using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace IngDiBaSharesOrga.UiTemplates
{
   /// <summary>
   /// Interaction logic for SetUnderlyingBase.xaml
   /// </summary>
   public partial class AddToGroupDialog : Window, INotifyPropertyChanged
   {
      public bool HasChanges { get; set; } = false;

      private const string defaultListItem = "no groups";

      public string GroupSelected { get; set; } = null;

      public Share BoundShare { get; set; }
      public ObservableCollection<Share> Shares { get; set; }

      public ObservableCollection<string> GroupsAvailable { get; set; } = new ObservableCollection<string>();
      public List<string> GroupsBefore { get; set; } = new List<string>();
      public List<string> GroupsAfter { get; set; } = new List<string>();

      public AddToGroupDialog(Share selectedShare, ObservableCollection<Share> shares, Window parent)
      {
         Owner = parent;
         BoundShare = selectedShare;
         Shares = shares;

         GroupsBefore.Clear();
         GroupsAvailable.Clear();
         Shares.Where(s => s.UnderlyingBase != null).Select(s => s.UnderlyingBase).Distinct().ToList()
            .ForEach(s => GroupsAvailable.Add(s));
         GroupsBefore.AddRange(GroupsAvailable);

         if (!GroupsAvailable.Any())
         {
            GroupsAvailable.Add(defaultListItem);
            GroupSelected = defaultListItem;
         }
         else
         {
            GroupSelected = BoundShare.UnderlyingBase;
         }

         InitializeComponent();

         DataContext = this;

         this.Closing += ClosingDialog;

         try
         {
            this.ShowDialog();
         }
         catch (Exception ex)
         {
            MessageBox.Show(ex.Message, (ex.InnerException ?? ex).GetType().Name);
         }
      }

      private bool DetectChanges()
      {
         return (BoundShare.UnderlyingBase != GroupSelected);
      }

      // FirePropertyChanged(nameof(PackButtonEnabled));
      public event PropertyChangedEventHandler PropertyChanged;

      private void FirePropertyChanged(string property)
      {
         PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
      }

      private void ClosingDialog(object sender, CancelEventArgs e)
      {
         if (DetectChanges())
            HasChanges = true;
         /*
         switch (MessageBox.Show("Save changes?", "Save changes?", MessageBoxButton.YesNoCancel))
            {
               case MessageBoxResult.Cancel:
                  e.Cancel = true;
                  break;

               case MessageBoxResult.Yes:
                  BoundShare.UnderlyingBase = GroupSelected;
                  HasChanges = true;
                  break;
            }
         */
      }

      private void CloseButton_Click(object sender, RoutedEventArgs e)
      {
         this.Close();
      }

      private void AddGroupButton_Click(object sender, RoutedEventArgs e)
      {
         var newGroup = AddNewGroupTextBox.Text;
         if (newGroup.Length > 0)
         {
            GroupsAvailable.Add(newGroup);
            GroupSelected = newGroup;
            AddNewGroupTextBox.Clear();
            if (GroupsAvailable.Contains(defaultListItem))
               GroupsAvailable.Remove(defaultListItem);

            FirePropertyChanged(nameof(GroupsAvailable));
         }
      }

      private void AddNewGroupTextBox_KeyDown(object sender, KeyEventArgs e)
      {
         if (e.Key.Equals(Key.Return) || e.Key.Equals(Key.Enter))
            AddGroupButton_Click(null, null);
      }
   }
}