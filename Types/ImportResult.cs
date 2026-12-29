using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace IngDiBaSharesOrga
{
    public class ImportResult
    {
        public ConcurrentDictionary<string, ConcurrentDictionary<string, Transaction>> Transactions { get; } = new ConcurrentDictionary<string, ConcurrentDictionary<string, Transaction>>();
        public ConcurrentDictionary<string, ConcurrentDictionary<string, Dividend>> Dividends { get; } = new ConcurrentDictionary<string, ConcurrentDictionary<string, Dividend>>();
        public int TotalTransactions => Transactions.Count;

        public List<String> Logging { get; } = new List<string>();

        /// <summary>
        /// Key: Transaction, Value: Message
        /// </summary>
        public List<ITransaction> Dupes { get; } = new List<ITransaction>();

        /// <summary>
        /// Key: Filepath, Value: Error
        /// </summary>
        public ConcurrentDictionary<string, string> Errors { get; } = new ConcurrentDictionary<string, string>();

        public List<ITransaction> Added { get; } = new List<ITransaction>();
        public List<ITransaction> Modified { get; } = new List<ITransaction>();
        public bool HasChanges => (Dupes.Count + Errors.Count + Added.Count + Modified.Count + Transactions.Count + Dividends.Count) > 0;
    }
}