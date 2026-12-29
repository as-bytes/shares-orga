using FluentAssertions;
using CalcOrderFee;
using GetCurrentRates;
using IngDiBaSharesOrga.UiTemplates.WinLoss;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Media;
using static SharesOrgaCommon.Types;

namespace IngDiBaSharesOrga
{
    [TestClass]
    public class UnitTests
    {
#if !DEBUG

        [Ignore("These tests run only in debug due to the use of WebDriver")]
#endif

        [TestClass]
        public class QuoteTests
        {
            [TestMethod]
            public void TestInvalidQuotes()
            {
                var dict = new Dictionary<string, string>
                {
                    { "DE000CK8YWN3", null }
                };

                var quotes = Quote.GetQuotes(dict); // Deutsche Bank : DE0005140008

                Assert.IsNotNull(quotes);
                Assert.IsTrue(quotes.Count == 0);
            }

            [TestMethod]
            public void TestValidQuotes()
            {
                var dict = new Dictionary<string, string>
                {
                    { "DE0005140008", null }, // Aktie
                    { "DE000DX9B0C6", null } // Hebelprodukt
                };

                var quotes = Quote.GetQuotes(dict); // Deutsche Bank : DE0005140008

                Assert.IsNotNull(quotes);
                Assert.IsTrue(quotes.Count > 0);

                foreach (var quote in quotes)
                {
                    Assert.IsNotNull(quote.Value.Url);
                    Assert.IsNotNull(quote.Value.Rates);
                    Assert.IsTrue(quote.Value.Rates.Count > 0);

                    Assert.IsTrue(quote.Value.Rates.First().Bid > 0);
                    Assert.IsTrue(quote.Value.Rates.First().Ask > 0);

                    Console.WriteLine(quote.Key);
                    Console.WriteLine(quote.Value.Type);
                    Console.WriteLine(quote.Value.Url);

                    foreach (var rate in quote.Value.Rates)
                        Console.WriteLine($"{rate.Exchange}: {rate.Ask} - {rate.Bid}");

                    foreach (var err in quote.Value.Errors)
                        Console.WriteLine(err);

                }
            }
        }

        [TestClass]
        public class CommonTests
        {
            [TestMethod]
            public void TestSetColorByValue()
            {
                var setColorByValue = new SetColorByValue();

                Assert.IsNull(setColorByValue.Convert(null, null, null, null));
                Assert.AreEqual(Colors.Green, setColorByValue.Convert(new TextBlock { Text = "123.45" }, typeof(Color), null, null));
                Assert.AreEqual(Colors.Red, setColorByValue.Convert(new TextBlock { Text = "-123.45" }, typeof(Color), null, null)); Assert.AreEqual(Colors.Green, setColorByValue.Convert(new TextBlock { Text = "123.45" }, typeof(Color), null, null));

                Assert.AreEqual(Colors.Green, setColorByValue.Convert(new Label { Content = "123.45" }, typeof(Color), null, null));
                Assert.AreEqual(Colors.Red, setColorByValue.Convert(new Label { Content = "-123.45" }, typeof(Color), null, null));

                Assert.AreEqual(Colors.Green, setColorByValue.Convert(123.45, typeof(Color), null, null));
                Assert.AreEqual(Colors.Red, setColorByValue.Convert(-123.45, typeof(Color), null, null));

                Assert.AreEqual(Colors.Green, setColorByValue.Convert("123.45 €", typeof(Color), null, null));
                Assert.AreEqual(Colors.Red, setColorByValue.Convert("-123.45 €", typeof(Color), null, null));
            }

            [TestMethod]
            public void TestCurrencyConverter()
            {
                Assert.AreEqual(9.9M, SharesOrgaCommon.Convert.FromCurrency("9,90€"));
                Assert.AreEqual(999.9M, SharesOrgaCommon.Convert.FromCurrency("999,90€"));
                Assert.AreEqual(9999.9M, SharesOrgaCommon.Convert.FromCurrency("9999,90€"));
                Assert.AreEqual(9999.9M, SharesOrgaCommon.Convert.FromCurrency("9.999,90€"));
            }
        }

        [TestClass]
        public class FeeTests
        {
            [TestMethod]
            public void TestGeneralMethod()
            {
                Assert.AreEqual(9.9M, OrderFeeCalc.CalcIngDiba(100, new DateTime(2017, 12, 01), false, Exchange.TRADEGATE));
                Assert.AreEqual(9.9M + 2.50M, OrderFeeCalc.CalcIngDiba(100, new DateTime(2017, 12, 01), false, Exchange.FRANKFURT));
                Assert.AreEqual(9.9M, OrderFeeCalc.CalcIngDiba(100, new DateTime(2017, 12, 01), true, Exchange.FRANKFURT));
                Assert.AreEqual(9.9M + 2.50M, OrderFeeCalc.CalcIngDiba(100, new DateTime(2017, 12, 01), false, Exchange.STUTTGART));
                Assert.AreEqual(9.9M + 5.00M, OrderFeeCalc.CalcIngDiba(100, new DateTime(2018, 2, 2), false, Exchange.STUTTGART));
            }

            [TestMethod]
            public void TestMin()
            {
                Assert.AreEqual(9.9M, OrderFeeCalc.CalcIngDibaTradeGate(3, DateTime.Now));
                Assert.AreEqual(9.9M, OrderFeeCalc.CalcIngDibaTradeGate(-3, DateTime.Now));
            }

            [TestMethod]
            public void TestMax()
            {
                Assert.AreEqual(59.90M, OrderFeeCalc.CalcIngDibaTradeGate(60000, DateTime.Now));
            }

            [TestMethod]
            public void TestOrder102026174()
            {
                Assert.AreEqual(13.12M, OrderFeeCalc.CalcIngDibaTradeGate(5248.50M, DateTime.Now));
            }
        }

        private static ObservableCollection<Share> LoadOriginalShares()
        {
            var config = new Settings();
            var xmlDataFile = config.GetOrDefault(config.XmlFilePath, @".\SharesOrga.xml");
            var xmlDataObject = Xml.Deserialize<XmlSerializerStructure>(xmlDataFile);

            var shareCollection = new ObservableCollection<Share>();
            foreach (var share in xmlDataObject.Shares)
            {
                shareCollection.Add(share);
                share.ReParentChildren();
                share.UpdateShareSummary();
            }

            return shareCollection;
        }

        [TestClass]
        public class ShareTests
        {
            [TestMethod]
            public void TestOpenSaldoDates()
            {
                var shares = LoadOriginalShares();

                var year = new DateTime().Year;
                var startMonth = new DateTime().Month + 1;
                var allBuyTransactions = shares.SelectMany(s => s.AllTransactions).ToArray();

                var month = new Month { Date = new DateTime(year, startMonth, 1) };
                var month_p1 = new Month { Date = new DateTime(year, startMonth + 1, 1) };
                var month_p2 = new Month { Date = new DateTime(year, startMonth + 2, 1) };

                var totalOpenSaldo1 = Transaction.GetOpenInvestUpToThisMonth(month.Date, allBuyTransactions);
                var totalOpenSaldo2 = Transaction.GetOpenInvestUpToThisMonth(month_p1.Date, allBuyTransactions);
                var totalOpenSaldo3 = Transaction.GetOpenInvestUpToThisMonth(month_p2.Date, allBuyTransactions);

                // different saldoDiff for future months, how so?
                Assert.AreEqual(totalOpenSaldo1, totalOpenSaldo2);
                Assert.AreEqual(totalOpenSaldo2, totalOpenSaldo3);
            }

            /// <summary>
            /// If Dividend was paid, and the transaction is not sold, then the current Invest would be the transactions invest.
            /// </summary>
            [TestMethod]
            public void TestOpenSaldoByDate_UnsoldBuy()
            {
                var transDate = new DateTime(2017, 6, 1);
                var oldShare = new Share { Name = "TestShare", Isin = "DE0003304200" };
                oldShare.Transactions.Add(TestUtils.CreateTestTransaction(20, 1.0M, 0.0M, transDate, TransType.Buy));
                oldShare.UpdateShareSummary();

                // Transaction still exists in the future (unsold)
                oldShare.GetOpenSaldoByDate(transDate.AddDays(1)).Should().Be(-20M);
                // Transaction does not exists in the past
                oldShare.GetOpenSaldoByDate(transDate.AddDays(-1)).Should().Be(0M);
            }

            /// <summary>
            /// If Dividend was paid, and the transaction is not sold, then the current Invest would be the transactions invest.
            /// but if the transaction was sold, the invest would be zero (this however cannot happen, for dividends exist for existing transactions only)
            /// </summary>
            [TestMethod]
            public void TestOpenSaldoByDate_SoldBuy()
            {
                var buyDate = new DateTime(2017, 6, 1);
                var sellDate = new DateTime(2017, 7, 1);
                var oldShare = new Share { Name = "TestShare", Isin = "DE0003304200" };
                var buyTrans = TestUtils.CreateTestTransaction(20, 1.0M, 0.0M, buyDate, TransType.Buy);
                var sellTrans = TestUtils.CreateTestTransaction(20, 2.0M, 0.0M, sellDate, TransType.Sell);
                buyTrans.SoldBy.Add(sellTrans.Id);
                oldShare.Transactions.Add(buyTrans);
                oldShare.Transactions.Add(sellTrans);

                oldShare.UpdateShareSummary();

                // transaction exists on its buying date
                oldShare.GetOpenSaldoByDate(buyDate).Should().Be(0M);
                // transaction does not exist in the past
                oldShare.GetOpenSaldoByDate(buyDate.AddMonths(-1)).Should().Be(0M);
                // transaction does not exist on selling date
                oldShare.GetOpenSaldoByDate(sellDate).Should().Be(0M);
            }

            [TestMethod]
            public void TestOpenSaldoByDate_SoldBuyPartial()
            {
                var buyDate = new DateTime(2017, 6, 1);
                var sellDate_Now = new DateTime(2017, 7, 1);
                var sellDate_Future = new DateTime(2017, 8, 1);

                var oldShare = new Share { Name = "TestShare", Isin = "DE0003304200" };
                var buyTrans = TestUtils.CreateTestTransaction(100, 1.0M, 0.0M, buyDate, TransType.Buy);
                var splitTrans = buyTrans.Split(40);
                var sellTrans_Now = TestUtils.CreateTestTransaction(40, 1.0M, 0.0M, sellDate_Now, TransType.Sell);
                var sellTrans_Future = TestUtils.CreateTestTransaction(60, 1.0M, 0.0M, sellDate_Future, TransType.Sell);

                splitTrans.SoldBy.Add(sellTrans_Now.Id);
                buyTrans.SoldBy.Add(sellTrans_Future.Id);
                oldShare.Transactions.Add(buyTrans);
                oldShare.Transactions.Add(sellTrans_Now);
                oldShare.Transactions.Add(sellTrans_Future);

                oldShare.UpdateShareSummary();

                // transaction exists on its buying date
                oldShare.GetOpenSaldoByDate(buyDate).Should().Be(0M);
                oldShare.GetOpenSaldoByDate(buyDate.AddDays(1)).Should().Be(-100M);
                // transaction is partially sold now
                oldShare.GetOpenSaldoByDate(sellDate_Now).Should().Be(-60M);
                // transaction is fully sold
                oldShare.GetOpenSaldoByDate(sellDate_Future).Should().Be(0M);
            }

            [TestMethod]
            public void TestOpenSaldoByDate_SoldBuyAndMidFullSell()
            {
                var buyDate = new DateTime(2017, 6, 1);
                var sellDate_Now = new DateTime(2017, 7, 1);
                var sellDate_Future = new DateTime(2017, 8, 1);

                var oldShare = new Share { Name = "TestShare", Isin = "DE0003304200" };
                var buyTrans = TestUtils.CreateTestTransaction(100, 1.0M, 0.0M, buyDate, TransType.Buy);
                var splitTrans = buyTrans.Split(40);
                var sellTrans_Now = TestUtils.CreateTestTransaction(40, 1.0M, 0.0M, sellDate_Now, TransType.Sell);
                var sellTrans_Future = TestUtils.CreateTestTransaction(60, 1.0M, 0.0M, sellDate_Future, TransType.Sell);

                splitTrans.SoldBy.Add(sellTrans_Now.Id);
                buyTrans.SoldBy.Add(sellTrans_Future.Id);
                oldShare.Transactions.Add(buyTrans);
                oldShare.Transactions.Add(sellTrans_Now);
                oldShare.Transactions.Add(sellTrans_Future);

                oldShare.UpdateShareSummary();

                // transaction exists on its buying date
                oldShare.GetOpenSaldoByDate(buyDate).Should().Be(0M);
                // transaction does not exist in the past
                oldShare.GetOpenSaldoByDate(buyDate.AddMonths(-1)).Should().Be(0M);
                // transaction does is partially sold now
                oldShare.GetOpenSaldoByDate(sellDate_Now).Should().Be(-60M);
                oldShare.GetOpenSaldoByDate(sellDate_Now.AddDays(-1)).Should().Be(-100M);
                oldShare.GetOpenSaldoByDate(sellDate_Now.AddDays(1)).Should().Be(-60M);
                // transaction is fully sold
                oldShare.GetOpenSaldoByDate(sellDate_Future).Should().Be(0M);
            }

            [TestMethod]
            public void TestShareGrouping()
            {
                // arrange
                var share = new Share { Name = "TestShare", Isin = "DE0123456789" };

                // assert
                share.UnderlyingBase.Should().BeNullOrEmpty();

                // act
                share.SetBase("Test");
                share.SetBase("Test");

                // assert
                share.UnderlyingBase.Should().Be("Test");
                Share.UnderlayingBases.Should().Contain("Test");
            }

            [TestMethod]
            public void TestCorporateAction_LeftOverSaldo()
            {
                // arrange
                var oldSaldo = 20 * -0.82M + 1000 * -0.488M - 9.9M;
                var leftSaldo = 5M;
                var oldShare = new Share { Name = "BMP Media", Isin = "DE0003304200" };
                oldShare.Transactions.Add(TestUtils.CreateTestTransaction(20, 0.82M, 0.0M, DateTime.Now.AddMonths(-10), TransType.Buy));
                oldShare.Transactions.Add(TestUtils.CreateTestTransaction(1000, 0.488M, -9.90M, DateTime.Now.AddMonths(-5), TransType.Buy));
                oldShare.UpdateShareSummary();
                oldShare.Saldo.Should().Be(oldSaldo);

                // act
                var newAmount = 340;
                var newIsin = "DE000A2E3772";
                var newShare = oldShare.CapitalAction(newIsin, newAmount, DateTime.Now, leftSaldo);

                // assert
                newShare.Isin.Should().Be("DE000A2E3772");

                oldShare.Rate.Should().Be(0);

                oldShare.Amount.Should().Be(0);
                newShare.Amount.Should().Be(newAmount);

                oldShare.IsClosed.Should().BeTrue();
                newShare.IsClosed.Should().BeFalse();

                oldShare.Saldo.Should().Be(leftSaldo);
                oldShare.PackSaldo.Should().Be(leftSaldo);
                oldShare.OpenSaldo.Should().Be(0);
                newShare.Saldo.Should().Be(oldSaldo);
                newShare.PackSaldo.Should().Be(0);
                newShare.OpenSaldo.Should().Be(oldSaldo);

                oldShare.Transactions.Count.Should().Be(3);
                newShare.Transactions.Count.Should().Be(1);

                var newTrans = newShare.Transactions.First();
                newTrans.Amount.Should().Be(newAmount);
                newTrans.Type.Should().Be(TransType.Buy);
                newTrans.Fee.Should().Be(0);
                newTrans.Invested.Should().Be(oldSaldo);
            }

            [TestMethod]
            public void TestCorporateAction_ZeroSaldo()
            {
                // arrange
                var oldSaldo = 20 * -0.82M + 1000 * -0.488M - 9.9M;
                var oldShare = new Share { Name = "BMP Media", Isin = "DE0003304200" };
                oldShare.Transactions.Add(TestUtils.CreateTestTransaction(20, 0.82M, 0.0M, DateTime.Now.AddMonths(-10), TransType.Buy));
                oldShare.Transactions.Add(TestUtils.CreateTestTransaction(1000, 0.488M, -9.90M, DateTime.Now.AddMonths(-5), TransType.Buy));
                oldShare.UpdateShareSummary();
                oldShare.Saldo.Should().Be(oldSaldo);

                // act
                var newAmount = 340;
                var newIsin = "DE000A2E3772";
                var newShare = oldShare.CapitalAction(newIsin, newAmount, DateTime.Now);

                // assert
                newShare.Isin.Should().Be("DE000A2E3772");

                oldShare.Rate.Should().Be(0);

                oldShare.Amount.Should().Be(0);
                newShare.Amount.Should().Be(newAmount);

                oldShare.IsClosed.Should().BeTrue();
                newShare.IsClosed.Should().BeFalse();

                oldShare.Saldo.Should().Be(0);
                oldShare.PackSaldo.Should().Be(0);
                oldShare.OpenSaldo.Should().Be(0);
                newShare.Saldo.Should().Be(oldSaldo);
                newShare.PackSaldo.Should().Be(0);
                newShare.OpenSaldo.Should().Be(oldSaldo);

                oldShare.Transactions.Count.Should().Be(3);
                newShare.Transactions.Count.Should().Be(1);

                var newTrans = newShare.Transactions.First();
                newTrans.Amount.Should().Be(newAmount);
                newTrans.Type.Should().Be(TransType.Buy);
                newTrans.Fee.Should().Be(0);
                newTrans.Invested.Should().Be(oldSaldo);
            }

            [TestMethod]
            public void TestCorporateAction_IdIncrement()
            {
                // arrange
                var oldTrans = TestUtils.CreateTestTransaction(1000, 13.11M, -29.90M, DateTime.Now.AddMonths(-10), TransType.Buy);
                var oldShare = new Share { Name = "MyOldShare", Isin = "DE11111111" };
                oldShare.Transactions.Add(oldTrans);
                oldShare.UpdateShareSummary();
                var oldTransId = oldTrans.Id;
                var newTransId = oldTransId + ".2";
                oldTrans.Id += ".1";

                // act
                var newShare = oldShare.CapitalAction("DE22222222", 500, DateTime.Now);

                // assert
                newShare.Transactions.First().Id.Should().Be(newTransId);
            }
        }

        [TestClass]
        public class PackageTests
        {
            [TestMethod]
            public void Test()
            {
                var share = new Share();
                var buy = TestUtils.CreateTestTransaction(100, 1, 0, DateTime.Now, TransType.Buy);
                share.Transactions.Add(buy);
                var sell = TestUtils.CreateTestTransaction(100, 2, 0, DateTime.Now, TransType.Sell);
                share.Transactions.Add(sell);

                Transaction.SetSold(buy, sell);

                share.UpdatePackages();
                share.Packages.Count.Should().Be(1);

            }

            [TestMethod, Description("Test that dividends are automatically considers packs for themselves.")]
            public void TestDividendArePacks()
            {
                var share = new Share();
                var divTrans = TestUtils.CreateTestTransaction(100, 1, 0, DateTime.Now, TransType.Dividend);
                divTrans.Parent = share;
                share.Dividends.Add(new Dividend(divTrans));
                share.UpdateShareSummary();

                share.Saldo.Should().Be(100);
                share.PackSaldo.Should().Be(100);
                share.DividendSaldo.Should().Be(100);
            }
        }

        [TestClass]
        public class TransactionTests
        {
            [TestMethod]
            public void TestOpenInvestCalculation_Robustness()
            {
                Transaction.GetOpenInvestUpToThisMonth(DateTime.MinValue, null)
                    .Should().Be(0);

                Transaction.GetOpenInvestUpToThisMonth(DateTime.MaxValue, null)
                    .Should().Be(0);

                Transaction.GetOpenInvestUpToThisMonth(DateTime.MaxValue, null, null, null)
                   .Should().Be(0);

                Transaction.GetOpenInvestUpToThisMonth(DateTime.MinValue, new List<Transaction>().ToArray())
                    .Should().Be(0);

                Transaction.GetOpenInvestUpToThisMonth(DateTime.MaxValue, new List<Transaction>().ToArray())
                    .Should().Be(0);
            }

            [TestMethod, Description("Test split object.")]
            public void TestSplitObject()
            {
                var trans = TestUtils.CreateTestTransaction(100, 1, -5, DateTime.Now, TransType.Buy);
                trans.Amount.Should().Be(100);
                trans.Invested.Should().Be(100 * -1 - 5);

                var split = trans.Split(30);
                split.Invested.Should().Be(30 * -1);
                split.Amount.Should().Be(30);
                split.AsTransaction.SplitOrTotalAmount.Should().Be(30);
                split.AsTransaction.Amount.Should().Be(30);
                split.AsTransaction.Invested.Should().Be(30 * -1);
                split.Id.Should().Be(trans.Id + "#001");

                trans.Amount.Should().Be(100);
                trans.SplitOrTotalAmount.Should().Be(70);
                trans.Invested.Should().Be(70 * -1 - 5);
                trans.Id.Should().NotBeEmpty().Should().NotBeNull();

                trans.SplitChildren.Sum(s => s.Amount).Should().Be(trans.Amount - trans.SplitOrTotalAmount);
                trans.SplitChildren.Count.Should().Be(1);
                trans.SplitChildrenAmount.Should().Be(30);
            }

            [TestMethod, Description("Only WinLoss / Invested and Packages.")]
            public void TestWinLoss()
            {
                // -110 = 100x-1 + (-10)
                var buyTrans1 = TestUtils.CreateTestTransaction(100, 1, -10, DateTime.Now, TransType.Buy);
                // left open: -80 = 70x-1 + (-10)
                var buyTrans1Split = buyTrans1.Split(30);

                // sell using split
                // 23 = 30 * 1,1 - (-10)
                var sellTrans1 = TestUtils.CreateTestTransaction(30, 1.1M, -10, DateTime.Now, TransType.Sell);
                buyTrans1Split.SoldBy.Add(sellTrans1.Id);

                Transaction.GetOpenInvestUpToThisMonth(DateTime.Now, buyTrans1, buyTrans1Split.AsTransaction, sellTrans1)
                   .Should().Be(-80);
                buyTrans1.Invested.Should().Be(-80);
                sellTrans1.Invested.Should().Be(23);
                buyTrans1Split.Invested.Should().Be(-30);

                var buyList = new List<Transaction> { buyTrans1Split.AsTransaction };
                var sellList = new List<Transaction> { sellTrans1 };
                var pack = Package.CreatePackage(new Share(), buyList, sellList);
                sellTrans1.Invested.Should().Be(23);
                buyTrans1.Invested.Should().Be(-80);
                buyTrans1Split.Invested.Should().Be(-30);
                pack.Saldo.Should().Be(23 - 30);

                // sold: 67 = 70 * 1,1 - (-10)
                buyTrans1Split.SoldBy.Clear();
                sellTrans1 = TestUtils.CreateTestTransaction(70, 1.1M, -10, DateTime.Now, TransType.Sell);
                buyTrans1.SoldBy.Add(sellTrans1.Id);

                Transaction.GetOpenInvestUpToThisMonth(DateTime.Now, buyTrans1, buyTrans1Split.AsTransaction, sellTrans1)
                   .Should().Be(-30);

                var testShare = new Share();
                buyTrans1.Parent = testShare;
                sellTrans1.Parent = testShare;
                buyList = new List<Transaction> { buyTrans1 };
                sellList = new List<Transaction> { sellTrans1 };

                pack = Package.CreatePackage(new Share(), buyList, sellList);
                sellTrans1.Invested.Should().Be(67);
                buyTrans1.Invested.Should().Be(-80);
                pack.Saldo.Should().Be(67 - 80);
            }

            [TestMethod, Description("Only 1 single buy transaction.")]
            public void TestOpenInvestCalculation_1Buy()
            {
                var buyTrans1 = TestUtils.CreateTestTransaction(100, 1, -10, DateTime.Now, TransType.Buy);

                Transaction.GetOpenInvestUpToThisMonth(DateTime.Now, buyTrans1)
                    .Should().Be(buyTrans1.Invested);
            }

            [TestMethod, Description("Date range always ends with end of month.")]
            public void TestOpenInvestCalculation_1BuyMidOfMonth()
            {
                var midOfMonth = new DateTime(2016, 10, 10);
                var startOfMonth = new DateTime(2016, 10, 01);
                var buyTrans1 = TestUtils.CreateTestTransaction(100, 1, -10, midOfMonth, TransType.Buy);

                Transaction.GetOpenInvestUpToThisMonth(startOfMonth, buyTrans1)
                    .Should().Be(buyTrans1.Invested);
            }

            [TestMethod, Description("2 single buy transactions.")]
            public void TestOpenInvestCalculation_2Buy()
            {
                var buyTrans1 = TestUtils.CreateTestTransaction(100, 1, -10, DateTime.Now, TransType.Buy);
                var buyTrans2 = TestUtils.CreateTestTransaction(5, 2, -5, DateTime.Now, TransType.Buy);

                Transaction.GetOpenInvestUpToThisMonth(DateTime.Now, buyTrans1, buyTrans2)
                    .Should().Be(buyTrans1.Invested + buyTrans2.Invested);
            }

            [TestMethod, Description("2 single buy transactions, one in the future.")]
            public void TestOpenInvestCalculation_1BuyPast1BuyFuture()
            {
                var buyTrans1 = TestUtils.CreateTestTransaction(100, 1, -10, DateTime.Now, TransType.Buy);
                var buyTrans2 = TestUtils.CreateTestTransaction(5, 2, -5, DateTime.Now.AddMonths(1), TransType.Buy);

                Transaction.GetOpenInvestUpToThisMonth(DateTime.Now, buyTrans1, buyTrans2)
                    .Should().Be(buyTrans1.Invested);
            }

            [TestMethod, Description("2 buy transaction, 1 is sold")]
            public void TestOpenInvestCalculation_2Buy1Sold()
            {
                var buyTrans1 = TestUtils.CreateTestTransaction(100, 1, -10, DateTime.Now, TransType.Buy);
                var buyTrans2 = TestUtils.CreateTestTransaction(5, 2, -5, DateTime.Now, TransType.Buy);
                var sellTrans1 = TestUtils.CreateTestTransaction(5, 2, -5, DateTime.Now, TransType.Sell);

                buyTrans2.SoldBy.Add(sellTrans1.Id);
                Transaction.GetOpenInvestUpToThisMonth(DateTime.Now, buyTrans1, buyTrans2, sellTrans1)
                    .Should().Be(buyTrans1.Invested);

                sellTrans1.Date = DateTime.Now.AddMonths(1);
                Transaction.GetOpenInvestUpToThisMonth(DateTime.Now, buyTrans1, buyTrans2, sellTrans1)
                    .Should().Be(buyTrans1.Invested + buyTrans2.Invested);
            }

            [TestMethod, Description("2 buy transactions, 1 is split but not sold.")]
            public void TestOpenInvestCalculation_2Buy1Split()
            {
                var buyTrans1 = TestUtils.CreateTestTransaction(10, 9, -10, DateTime.Now, TransType.Buy);
                var buyTrans2 = TestUtils.CreateTestTransaction(10, 10, -5, DateTime.Now, TransType.Buy);

                var splitTrans1 = buyTrans2.Split(5);

                Transaction.GetOpenInvestUpToThisMonth(DateTime.Now, buyTrans1, buyTrans2, splitTrans1.AsTransaction)
                .Should().Be(buyTrans1.Invested + buyTrans2.Invested + splitTrans1.Invested, "split but not sold");
            }

            [TestMethod, Description("2 buy transactions, 1 is split and sold in the past.")]
            public void TestOpenInvestCalculation_2Buy1PartlySoldSplit()
            {
                var sellTrans1 = TestUtils.CreateTestTransaction(5, 11, -5, DateTime.Now, TransType.Sell);
                var buyTrans1 = TestUtils.CreateTestTransaction(10, 9, -10, DateTime.Now, TransType.Buy);
                var buyTrans2 = TestUtils.CreateTestTransaction(10, 10, -10, DateTime.Now, TransType.Buy);
                var splitTrans1 = buyTrans2.Split(sellTrans1.Amount);

                splitTrans1.SoldBy.Add(sellTrans1.Id);
                Transaction.GetOpenInvestUpToThisMonth(DateTime.Now, sellTrans1, buyTrans1, buyTrans2, splitTrans1.AsTransaction)
                   .Should().Be(buyTrans1.Invested + buyTrans2.Invested);
            }

            [TestMethod, Description("2 buy transactions, 1 is split and sold in the future.")]
            public void TestOpenInvestCalculation_2Buy1OpenSoldSplit()
            {
                var buyTrans1 = TestUtils.CreateTestTransaction(10, 9, -10, DateTime.Now, TransType.Buy);
                buyTrans1.Invested.Should().Be(10 * -9 - 10);
                var buyTrans2 = TestUtils.CreateTestTransaction(10, 10, -10, DateTime.Now, TransType.Buy);
                buyTrans2.Invested.Should().Be(10 * -10 - 10);

                // sell split
                var sellTrans1 = TestUtils.CreateTestTransaction(5, 11, -5, DateTime.Now.AddMonths(1), TransType.Sell);
                sellTrans1.Invested.Should().Be(5 * 11 - 5);
                var splitTrans1 = buyTrans2.Split(5);
                splitTrans1.Invested.Should().Be(5 * -10);
                splitTrans1.SoldBy.Add(sellTrans1.Id);

                Transaction.GetOpenInvestUpToThisMonth(DateTime.Now, sellTrans1, buyTrans1, buyTrans2, splitTrans1.AsTransaction)
                .Should().Be(buyTrans1.Invested + buyTrans2.Invested + splitTrans1.Invested);
            }

            [TestMethod, Description("Big combo.")]
            public void TestOpenInvestCalculation_Combo()
            {
                var buyTrans1 = TestUtils.CreateTestTransaction(10, 9, -10, DateTime.Now.AddMonths(1), TransType.Buy);
                var splitTrans1_1 = buyTrans1.Split(10);

                var buyTrans2 = TestUtils.CreateTestTransaction(11, 10, -10, DateTime.Now, TransType.Buy);
                var buyTrans3 = TestUtils.CreateTestTransaction(12, 100, 0, DateTime.Now, TransType.Buy);

                var buyTrans4 = TestUtils.CreateTestTransaction(54, 2, 0, DateTime.Now, TransType.Buy);
                var sellTrans1_4 = TestUtils.CreateTestTransaction(54, 2, -10, DateTime.Now.AddMonths(25), TransType.Sell);
                buyTrans4.SoldBy.Add(sellTrans1_4.Id);

                var buyTrans5 = TestUtils.CreateTestTransaction(3, 111, -10, DateTime.Now.AddMonths(-1), TransType.Buy);
                var sellTrans2_5 = TestUtils.CreateTestTransaction(3, 111, -10, DateTime.Now, TransType.Sell);
                buyTrans5.SoldBy.Add(sellTrans2_5.Id);

                var buyTrans6 = TestUtils.CreateTestTransaction(66, 12, -10, DateTime.Now, TransType.Buy);
                var splitTrans2_6 = buyTrans6.Split(11);
                var splitTrans3_6 = buyTrans6.Split(55);

                var sellTrans3_6 = TestUtils.CreateTestTransaction(11, 9, -10, DateTime.Now, TransType.Sell);
                splitTrans2_6.SoldBy.Add(sellTrans3_6.Id);

                var sellTrans4_6 = TestUtils.CreateTestTransaction(55, 8, -10, DateTime.Now, TransType.Sell);
                splitTrans3_6.SoldBy.Add(sellTrans4_6.Id);

                var expected = buyTrans2.Invested + buyTrans3.Invested + buyTrans4.Invested;

                Transaction.GetOpenInvestUpToThisMonth(DateTime.Now,
                   buyTrans1, buyTrans2, buyTrans3, buyTrans4, buyTrans5, buyTrans6,
                   sellTrans1_4, sellTrans2_5, sellTrans3_6, sellTrans4_6,
                   splitTrans1_1.AsTransaction, splitTrans2_6.AsTransaction, splitTrans3_6.AsTransaction)
                .Should().Be(expected);
            }

            [TestMethod, Description("Parent is fully split and all splits are sold.")]
            public void TestOpenInvestCalculation_SplitFullSold()
            {
                // what happens with fullsplit and the fee from the paren trans?
                // is parent trans considered closed if fullsplit is sold?

                // buy and split and sell
                var buyTrans1 = TestUtils.CreateTestTransaction(1000, 13.11M, -29.90M, DateTime.Now.AddMonths(-10), TransType.Buy);
                var splitTrans1_1 = buyTrans1.Split(400);
                var splitTrans2_1 = buyTrans1.Split(600);

                var sellTrans1 = TestUtils.CreateTestTransaction(400, 15.11M, -29.90M, DateTime.Now, TransType.Sell);
                var sellTrans2 = TestUtils.CreateTestTransaction(600, 16.11M, -29.90M, DateTime.Now, TransType.Sell);

                splitTrans1_1.SoldBy.Add(sellTrans1.Id);
                splitTrans2_1.SoldBy.Add(sellTrans2.Id);

                Transaction.GetOpenInvestUpToThisMonth(DateTime.Now, buyTrans1, splitTrans1_1.AsTransaction, splitTrans2_1.AsTransaction, sellTrans1, sellTrans2)
                   .Should().Be(0);
            }

            [TestMethod, Description("Parent is split and split and parent are sold.")]
            public void TestOpenInvestCalculation_SplitFullSoldWithParent()
            {
                var buyTrans1 = TestUtils.CreateTestTransaction(1000, 13.11M, -29.90M, DateTime.Now.AddMonths(-10), TransType.Buy);
                var splitTrans1_1 = buyTrans1.Split(400);

                var sellTrans1 = TestUtils.CreateTestTransaction(400, 15.11M, -29.90M, DateTime.Now, TransType.Sell);
                var sellTrans2 = TestUtils.CreateTestTransaction(600, 16.11M, -29.90M, DateTime.Now, TransType.Sell);

                splitTrans1_1.SoldBy.Add(sellTrans1.Id);
                buyTrans1.SoldBy.Add(sellTrans2.Id);

                Transaction.GetOpenInvestUpToThisMonth(DateTime.Now, buyTrans1, splitTrans1_1.AsTransaction, sellTrans1, sellTrans2)
                   .Should().Be(0);
            }

            [TestMethod, Description("Parent is split and parent ist sold, but split is not.")]
            public void TestOpenInvestCalculation_SplitOpenParentSold()
            {
                var buyTrans1 = TestUtils.CreateTestTransaction(1000, 13.11M, -29.90M, DateTime.Now.AddMonths(-10), TransType.Buy);
                var splitTrans1_1 = buyTrans1.Split(400);
                var sellTrans1 = TestUtils.CreateTestTransaction(400, 15.11M, -29.90M, DateTime.Now, TransType.Sell);
                buyTrans1.SoldBy.Add(sellTrans1.Id);

                Transaction.GetOpenInvestUpToThisMonth(DateTime.Now, buyTrans1, splitTrans1_1.AsTransaction, sellTrans1)
                   .Should().Be((splitTrans1_1.AsTransaction).Invested);
            }
        }

        public static class TestUtils
        {
            private static readonly Random rand = new Random();

            public static Transaction CreateTestTransaction(int amount, decimal rate, decimal fee, DateTime date, TransType type)
            {
                return new Transaction
                {
                    Date = date,
                    Type = type,
                    Amount = amount,
                    Rate = rate,
                    Fee = fee,
                    Id = "" + rand.Next(100000, 999999)
                };
            }
        }
    }
}