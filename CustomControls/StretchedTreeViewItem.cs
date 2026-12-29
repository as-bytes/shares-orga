using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace IngDiBaSharesOrga.CustomControls
{
    class StretchedTreeViewItem : TreeViewItem
    {

        public StretchedTreeViewItem()
        {
            this.Loaded += StretchingTreeViewItem_Loaded;
        }

        public StretchedTreeViewItem(string name)
        {
            this.Loaded += StretchingTreeViewItem_Loaded;
            this.Name = name;
        }

        private void StretchingTreeViewItem_Loaded(object sender, RoutedEventArgs e)
        {
            // The purpose of this code is to stretch the Header Content all the way accross the TreeView. 
            if (this.VisualChildrenCount > 0)
            {
                Grid grid = this.GetVisualChild(0) as Grid;
                if (grid != null && grid.ColumnDefinitions.Count == 3)
                {
                    // Remove the middle column which is set to Auto and let it get replaced with the 
                    // last column that is set to Star.
                    grid.ColumnDefinitions.RemoveAt(1);
                }
            }
        }
    }
}
