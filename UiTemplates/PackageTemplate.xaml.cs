using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Input;

namespace IngDiBaSharesOrga.UiTemplates
{
    partial class PackageTemplate
    {
        private void Tree_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            var item = (sender as ListView).SelectedItem as ITransaction;
            if (item == null)
                return;
            item.IsSelected = !item.IsSelected;
            item.FirePropertyChanged("IsSelected");
        }
    }
}
