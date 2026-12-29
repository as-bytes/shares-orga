using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace IngDiBaSharesOrga
{
    public class WatchableCollectchable<T> : ObservableCollection<T>
    {
        public void Reset(IEnumerable<T> items)
        {
            if (Count > 0)
            {
                Clear();
            }
            this.AddAll(items);
        }

        public void AddAll(IEnumerable<T> items)
        {
            this.CheckReentrancy();

            foreach (var item in items)
            {
                Add(item);
            }

            this.OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }

        public int AddSingle(T value)
        {
            this.Add(value);
            this.OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add));
            return this.Count - 1;
        }
    }
}