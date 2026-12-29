/*
 * Created by SharpDevelop.
 * User: JustMe
 * Date: 24.07.2015
 * Time: 21:10
 *
 * To change this template use Tools | Options | Coding | Edit Standard Headers.
 */

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace IngDiBaSharesOrga
{
    /// <summary>
    /// Interaction logic for SaveToXml.xaml
    /// </summary>
    public partial class SaveToXml : Window
    {
        private new MainWin Parent { get; }
        private ImportResult Result { get; set; }

        private String ProgressState
        {
            set
            {
                ProgressText.Content = value;
            }
        }

        public SaveToXml(MainWin owner)
        {
            Parent = owner;

            InitializeComponent();
            this.Show();
            // SaveData();
            for (int i = 10000; i > 0; i--)
                Console.WriteLine(i);

            this.Close();
        }

        private object WorkerDone(object s, RunWorkerCompletedEventArgs args)
        {
            ProgressState = "Saving changes... 100%";
            Thread.Sleep(1500);
            this.Close();
            return null;
        }

        /*void SaveData()
          {
              var worker = new BackgroundWorker();
              worker.WorkerReportsProgress = true;
              worker.DoWork += (obj, args) => Result = Parent.SharesToXml(Parent.ShareCollection, obj as BackgroundWorker);
              worker.ProgressChanged += (o, args) => ProgressState = string.Format("Saving changes... {0}% ", args.ProgressPercentage);
              worker.RunWorkerCompleted += (s, args) => WorkerDone(s, args);
              worker.RunWorkerAsync();
          }*/

        private void ProgressDialog_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            Owner.IsEnabled = true;
        }

        /*
              if (Owner.HasChanges)
              {
                  BackgroundWorker bw = new BackgroundWorker();
                  bw.WorkerReportsProgress = true;

                  bw.DoWork += delegate(object o, DoWorkEventArgs args) {
                      BackgroundWorker b = o as BackgroundWorker;
                      var result = SharesToXml(ShareCollection, b);
                      if (result.Errors.Count > 0) {
                          MessageBox.Show(Common.Log("Error occured while saving: " + string.Join("\n", result.Errors)), "Errors while saving", MessageBoxButton.OK, MessageBoxImage.Error);
                      }
                  };

                  bw.ProgressChanged += (o, args) => Status = string.Format("#Saving changes... {0}% ", args.ProgressPercentage);
                  bw.RunWorkerCompleted += (s, args) => SaveDone(s, args);
                  bw.RunWorkerAsync();
              }
          */
    }
}