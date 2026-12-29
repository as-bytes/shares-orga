namespace GetCurrentRates
{
    using HtmlAgilityPack;
    using Newtonsoft.Json.Linq;
    using OpenQA.Selenium;
    using OpenQA.Selenium.Chrome;
    using OpenQA.Selenium.Support.UI;
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Cache;
    using System.Runtime.Serialization;
    using System.Text;
    using System.Windows.Forms;

    // http://kurse.boerse.ard.de/ard/kurse_einzelkurs_uebersicht.htn?suchbegriff=DE000DX9B0C6
    // http://kurse.boerse.ard.de/ard/kurse_einzelkurs_uebersicht.htn?seite=turbos&i=29085254&suchbegriff=DE000DX9B0C6&exitPoint=
    // http://www.onvista.de/zertifikate/snapshot.html?ISIN=DE000DX9B0C6

    public class Quote
    {
        public class Rate
        {
            /// <summary>
            /// EK (Ask = Request für Aktien)
            /// </summary>
            public decimal Ask { get; set; } = 0.0M;

            /// <summary>
            /// VK (Bid = Gebot auf Aktien)
            /// </summary>
            public decimal Bid { get; set; } = 0.0M;

            public string Exchange { get; set; } = "";

            public override string ToString() => $"{Exchange}: {Bid}/{Ask}";
        }

        public List<Rate> Rates { get; set; } = new List<Rate>();
        public long Duration { get; set; }
        public List<string> Errors { get; set; } = new List<string>();
        public string Isin { get; set; }
        public string Type { get; set; }
        public string Url { get; set; }

        // string rexIng = @"<.+field=""bid""[^>]+>(\d{1,4},\d{2,6})<\/span>";

        public interface IQuoteSource
        {
            string RequestMethod { get; set; }
            string UserAgent { get; set; }
            string Accept { get; set; }
            string AcceptEncoding { get; set; }
            string RegExAsk { get; set; }
            string RegExBid { get; set; }
            string UrlFormat { get; set; }
        }

        public class TradeGate : IQuoteSource
        {
            public string RequestMethod { get; set; } = "GET";
            public string UserAgent { get; set; } = "Mozilla/5.0 (Windows NT 10.0; WOW64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/53.0.2785.143 Safari/537.36";
            public string Accept { get; set; } = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
            public string AcceptEncoding { get; set; } = "gzip, deflate, sdch";
            public string RegExAsk { get; set; } = @"<strong id=""ask"">(\d{1,5},\d{2,10})<\/strong>";
            public string RegExBid { get; set; } = @"<strong id=""bid"">(\d{1,5},\d{2,10})<\/strong>";
            public string UrlFormat { get; set; } = "http://tradegate.de/orderbuch.php?isin={0}";
            public string XPathAsk { get; set; } = "//body//div[@id='main']//tr[@class='Ask']//strong[@id='ask']";
            public string XPathBid { get; set; } = "//body//div[@id='main']//tr[@class='Bid']//strong[@id='bid']";
        }

        public class IngDiBa : IQuoteSource
        {
            // Tab "Börsen"
            // https://wertpapiere.ing-diba.de/DE/Showpage.aspx?pageID=20&ISIN=DE000DX9B0C6&

            public string RequestMethod { get; set; } = "GET";
            public string UserAgent { get; set; } = "Mozilla/5.0 (Windows NT 10.0; WOW64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/53.0.2785.143 Safari/537.36";
            public string Accept { get; set; } = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
            public string AcceptEncoding { get; set; } = "gzip, deflate, sdch, br";
            public string RegExAsk { get; set; } = @"<strong id=""ask"">(\d{1,5},\d{2,10})<\/strong>";
            public string RegExBid { get; set; } = @"<strong id=""bid"">(\d{1,5},\d{2,10})<\/strong>";
            public string UrlFormat { get; set; } = "http://tradegate.de/orderbuch.php?isin={0}";

            public List<string> XPathAsk { get; set; } = new List<string>
            {
                "//body//div[@id='content']//td[.='Direkthandel']/following-sibling::td[1]",
                "//body//div[@id='content']//td[.='Frankfurt (Zertifikate)']/following-sibling::td[1]",
                "//body//div[@id='content']//td[.='Frankfurt']/following-sibling::td[1]",
                "//body//div[@id='content']//td[.='Stuttgart (Euwax)']/following-sibling::td[1]",
            };
        }

        private static Quote GetRatesFromHtmlByXpathOnIngDiba(string url, string isin)
        {
            var quote = new Quote { Isin = isin };

            var web = new HtmlWeb();
            var doc = web.Load(url);
            url = web.ResponseUri.ToString();

            var title = doc.DocumentNode.SelectSingleNode("//title").InnerText.Trim();

            quote.Type = title.Split(' ')[0];
            quote.Url = url;

            var nodes = doc.DocumentNode.SelectNodes("//table[contains(@class, 'share-market')]//tbody//tr[contains(@class,'frst-line')]");
            if (nodes != null)
            {
                quote.Rates.AddRange(NodesToRates(nodes).ToList());
            }
            if (quote.Rates.Count == 0)
            {
                quote.Errors.Add("No rates found for " + isin + ".");
            }

            return quote;
        }

        private static IEnumerable<Rate> NodesToRates(HtmlNodeCollection nodes)
        {
            foreach (var node in nodes)
            {
                var cells = node.SelectNodes(".//td");
                var exchange = cells[0].InnerText;
                var rateBidAsk = cells[1].InnerText.Split('−', '-');

                if (rateBidAsk.Length != 2 && cells[1].InnerText.Contains("&minus;"))
                    rateBidAsk = cells[1].InnerText.Split(new[] { "&minus;" }, StringSplitOptions.RemoveEmptyEntries);
                else if (rateBidAsk.Length != 2)
                    Console.WriteLine($"Could not split string correctly: {cells[1].InnerText}");

                if (rateBidAsk.Length != 2 || rateBidAsk[0] == "" || rateBidAsk[1] == "")
                    continue;

                var bid = decimal.Parse(rateBidAsk[0]);
                var ask = decimal.Parse(rateBidAsk[1]);
                yield return new Rate { Exchange = exchange, Ask = ask, Bid = bid };
            }
        }

        public static void SelectBoersePageFromMenu(ChromeDriver driver)
        {
            var detailsHeader = driver.FindElementById("content").FindElement(By.ClassName("details-header"));
            var boerseLinks = detailsHeader.FindElements(By.LinkText("Börsen"));
            if (boerseLinks.Any())
            {
                boerseLinks.First().Click();
            }
            else
            {
                new SelectElement(detailsHeader.FindElement(By.TagName("select"))).SelectByText("Börsen");
            }
        }

        public static bool IsCurrentBoersePage(IWebDriver driver)
        {
            const string lookup = "Börsen";

            var content = driver.FindElement(By.Id("content"));
            var activeElement = content.FindElements(By.ClassName("active"));
            if (activeElement.Any())
            {
                foreach (var e in activeElement)
                    if (e.Text.Contains(lookup))
                        return true;
            }

            var detailsHeader = content.FindElement(By.ClassName("details-header"));
            var menuDropDown = new SelectElement(detailsHeader.FindElement(By.TagName("select")));
            var selectedText = menuDropDown.SelectedOption.Text;
            return selectedText.Contains(lookup);
        }

        public static Dictionary<string, Quote> GetQuotes(Dictionary<string, string> dictIsinUrl)
        {
            var mapTypeId = new Dictionary<string, String>();
            mapTypeId.Add("Aktien", "27");
            mapTypeId.Add("Aktie", "27");
            mapTypeId.Add("Fonds", "33");
            mapTypeId.Add("Zertifikate", "20");
            mapTypeId.Add("Hebelprodukte", "20");

            var ret = new Dictionary<string, Quote>();
            // if url is given, use agility instead of selenium (no need to search for the url)

            foreach (var entryIsinUrl in dictIsinUrl)
            {
                var isin = entryIsinUrl.Key;
                var url = entryIsinUrl.Value;
                if (string.IsNullOrEmpty(url))
                {
                    using (var client = new WebClient())
                    {
                        var responseString = client.DownloadString($"https://api.www.ing-diba.de/suche/fulltext?query={isin}");
                        var json = JObject.Parse(responseString);
                        if (json.GetValue("redirectTo") != null)
                        {
                            url = json.GetValue("redirectTo").ToString();
                            var web = new HtmlWeb();
                            var doc = web.Load(url);
                            var title = doc.DocumentNode.SelectSingleNode("//title").InnerText.Trim();
                            var type = title.Split(' ')[0];
                            var typeId = mapTypeId.FirstOrDefault(p => p.Key == type).Value;
                            url = url.Replace("pageID", "ignoreMe") + $"&pageID={typeId}";
                        }
                        else if (json.GetValue("total") != null && json.GetValue("total").ToString() != "0")
                        {
                            url = json["groups"][0]["hits"][0]["url"].ToString();
                            var type = json["groups"][0]["group_name"].ToString();
                            var typeId = mapTypeId.FirstOrDefault(p => p.Key == type).Value;
                            var web = new HtmlWeb();
                            var doc = web.Load(url);
                            url = web.ResponseUri.ToString();
                            url = url.Replace("pageID", "ignoreMe") + $"&pageID={typeId}";
                        }
                        else
                        {
                            continue;
                        }
                    }
                }

                var quote = GetRatesFromHtmlByXpathOnIngDiba(url, isin);
                ret.Add(quote.Isin, quote);
            }

            return ret;
        }

        /*
        ChromeDriver driver = null;
        var opt = new ChromeOptions
        {
            LeaveBrowserRunning = false
        };
        opt.AddArgument("--incognito");

        using (var svc = ChromeDriverService.CreateDefaultService())
        {
            // InternetExplorerDriver driver = null;
            // using (driver = new InternetExplorerDriver(opt))
            using (driver = new ChromeDriver(svc, opt))
            {
                var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(5));

                foreach (var isin in toCheckWithSelenium)
                {
                    var quote = new Quote { Isin = isin };
                    var url = $"https://api.www.ing-diba.de/suche/fulltext?query={quote.Isin}";

                    // driver.Navigate().GoToUrl(url);
                    if (driver.Url != url)
                        driver.Url = url;

                    try
                    {
                        if (driver.Title.Contains("Ergebnis Ihrer Suchanfrage"))
                        {
                            var elements = driver.FindElementsById("wpheadline");
                            if (elements.Count > 0 && elements[0].Text.Contains("keinem Ergebnis"))
                                throw new NoRatesException(elements[0].Text);
                        }

                        // check type of share
                        wait.Until(d => d.Title.StartsWith("Aktie", StringComparison.OrdinalIgnoreCase)
                            || d.Title.StartsWith("Option", StringComparison.OrdinalIgnoreCase)
                            || d.Title.StartsWith("Fond", StringComparison.OrdinalIgnoreCase)
                            || d.Title.StartsWith("ETF", StringComparison.OrdinalIgnoreCase)
                            || d.Title.StartsWith("Zertifikat", StringComparison.OrdinalIgnoreCase));
                        quote.Type = driver.Title.Split(' ')[0];

                        // check if "Börsen" page is displayed, otherwise open it
                        if (!IsCurrentBoersePage(driver))
                        {
                            SelectBoersePageFromMenu(driver);
                        }

                        wait.Until(d => IsCurrentBoersePage(d));

                        quote.Url = driver.Url;

                        // get all exchanges and their rates
                        var firstLines = driver.FindElementByClassName("share-market").FindElement(By.TagName("tbody")).FindElements(By.ClassName("frst-line"));
                        foreach (var r in firstLines)
                        {
                            var cells = r.FindElements(By.XPath(".//td"));
                            var exchange = cells[0].Text;

                            var text = cells[1].Text.Trim();
                            if (text.Length == 0)
                                text = cells[1].GetAttribute("innerText").Trim();
                            if (text.Length == 0)
                                continue;

                            var rateBidAsk = text.Split('−', '-');

                            if (rateBidAsk.Length != 2)
                                throw new Exception($"Could not split string correctly: {cells[1].Text}");
                            if (rateBidAsk[0] == "" || rateBidAsk[1] == "")
                                continue;

                            var bid = decimal.Parse(rateBidAsk[0]);
                            var ask = decimal.Parse(rateBidAsk[1]);
                            var rate = new Rate { Exchange = exchange, Ask = ask, Bid = bid };

                            quote.Rates.Add(rate);
                        }
                    }
                    catch (Exception ex)
                    {
                        quote.Errors.Add($"Could not get quotes, got page:\n{driver.Title}\nerror was: {ex.Message}");
                    }
                    finally
                    {
                        ret.Add(quote.Isin, quote);
                    }
                }
            }

            if (driver != null)
                driver.Quit();
        }

        return ret;

        //var url = string.Format("https://wertpapiere.ing-diba.de/DE/Showpage.aspx?pageID=27&ISIN={0}&", isin);
        //var url = string.Format("https://www.ing-diba.de/cgi-bin/newforms3/q_go/form0.cgi?cat=1&mainsearch=true&ref=top_hp&suchbegriff={0}", isin);

        // var url = string.Format(source.UrlFormat, isin);
        // var content1 = Url2Html.ByWebRequest(url, source);
        // var content2 = Url2Html.ByWebClient(url, source);
        // var doc = Url2Html.ByAgilityHtmlPack(url);
        /*
        var resultWeb = Url2Html.ByWebBrowser(url);
        // Duration = resultWeb.Duration;

        if (resultWeb.Content == null)
            Errors.Add($"Could not get quote after {resultWeb.Duration}ms on {resultWeb.Url}");
        else
        {
            var html = new HtmlAgilityPack.HtmlDocument { OptionCheckSyntax = false };
            html.LoadHtml(resultWeb.Content);
            var doc = html.DocumentNode;
            var textBidAsk = doc.SelectSingleNode("//div[@class='share-price']//div[@class='date floating']")?.InnerText.Trim();
            var pattern = @"Geld:[^\d]+(\d{1,5},\d{1,8}).+Brief[^\d]+(\d{1,8},\d{1,8})";
            var match = new Regex(pattern).Match(textBidAsk);
            if (!match.Success)
            {
                Errors.Add($"Could not find a match using pattern '{pattern}' on text '{textBidAsk}'");
            }
            else
            {
                var splitBidAsk = textBidAsk.Split('-');
                //Bid = decimal.Parse(match.Groups[1].Value);
                // Ask = decimal.Parse(match.Groups[2].Value);
            }
        }

        /*
        var askText = doc.SelectSingleNode(source.XPathAsk)?.InnerText;
        var bidText = doc.SelectSingleNode(source.XPathBid)?.InnerText;

        if (askText == null)
        {
            Errors.Add($"Could not find ASK with xPath:\n{source.XPathAsk}\non: {url}");
            return;
        }
        else if(bidText == null)
        {
            Errors.Add($"Could not find BID with xPath:\n{source.XPathBid}\non: {url}");
            return;
        }

        var content = decimal.Zero;
        decimal.TryParse(askText, out content);
        Ask = content;
        decimal.TryParse(bidText, out content);
        Bid = content;
        */

        public class WebResult
        {
            public string Content { get; set; } = null;
            public string Url { get; set; }
            public long Duration { get; set; }
            public string Redirect { get; set; }
        }

        public static class Url2Html
        {
            public static WebResult ByWebBrowser(string url)
            {
                var result = new WebResult { Url = url };

                var watch = System.Diagnostics.Stopwatch.StartNew();

                using (var web = new WebBrowser { AllowNavigation = true })
                {
                    web.DocumentCompleted += (sender, args) =>
                    {
                        watch.Stop();
                        result.Content = web.Document.Body.InnerHtml;
                        result.Duration = watch.ElapsedMilliseconds;
                        result.Redirect = web.Url.ToString();
                    };

                    web.Navigate(url);

                    var timeout = 10000 / 500;
                    while (result.Content == null && --timeout > 0)
                    {
                        Application.DoEvents();
                        System.Threading.Thread.Sleep(500);
                    }
                }

                return result;
            }

            public static HtmlNode ByAgilityHtmlPack(string url)
            {
                var web = new HtmlWeb
                {
                    UseCookies = true
                };
                var doc = web.Load(url);
                return doc.DocumentNode;
            }

            public static string ByWebRequest(string url, IQuoteSource source)
            {
                string content = null;
                string redirectUrl = null;
                var sessionCookies = new CookieContainer();

                var request = (HttpWebRequest)WebRequest.Create(url);
                request.AllowAutoRedirect = false;
                request.Accept = source.Accept;
                request.Referer = "http://www.google.de";
                request.Timeout = 10000;
                request.CookieContainer = sessionCookies;
                request.UserAgent = source.UserAgent;
                request.CachePolicy = new RequestCachePolicy(RequestCacheLevel.BypassCache);
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                {
                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        using (var reader = new StreamReader(response.GetResponseStream(), Encoding.ASCII))
                        {
                            content = reader.ReadToEnd();
                        }
                    }
                    else
                    {
                        var timeout = 5;
                        while (response.StatusCode == HttpStatusCode.Found && --timeout > 0)
                        {
                            response.Close();

                            redirectUrl = response.Headers["Location"];

                            var cookies = response.Cookies;
                            request = (HttpWebRequest)WebRequest.Create(response.ResponseUri);
                            // request2.CookieContainer.Add;
                            request.AllowAutoRedirect = false;
                            request.Accept = source.Accept;
                            request.Referer = "http://www.google.de";
                            request.Timeout = 30000;
                            request.UserAgent = source.UserAgent;
                            request.CachePolicy = new RequestCachePolicy(RequestCacheLevel.BypassCache);

                            System.Threading.Thread.Sleep(100);
                        }
                    }
                }

                return content;
            }

            public static string ByWebClient(string url, IQuoteSource source)
            {
                var content = "";

                using (WebClient client = new WebClient())
                {
                    client.CachePolicy = new RequestCachePolicy(RequestCacheLevel.BypassCache);
                    client.Headers.Add("user-agent", source.UserAgent);
                    client.Headers.Add("Accept-Encoding", source.AcceptEncoding);
                    client.Headers.Add("Accept", source.Accept);
                    var response2 = client.ResponseHeaders;

                    content = client.DownloadString(url);
                    // content = client.DownloadString(redirectUrl);
                }

                return content;
            }
        }

        [Serializable]
        private class NoRatesException : Exception
        {
            public NoRatesException()
            {
            }

            public NoRatesException(string message) : base(message)
            {
            }

            public NoRatesException(string message, Exception innerException) : base(message, innerException)
            {
            }

            protected NoRatesException(SerializationInfo info, StreamingContext context) : base(info, context)
            {
            }
        }

        /*
        public Quote ByIngDiBa()
        {
            System.Diagnostics.Stopwatch timer = new System.Diagnostics.Stopwatch();
            timer.Start();

            // id can vary depending on product, 23 = Aktien Overview, 27 = Aktien Exchange Overview
            // var url = string.Format("https://wertpapiere.ing-diba.de/DE/Showpage.aspx?pageID=27&ISIN={0}&", quote.Isin);
            var url = string.Format("https://www.ing-diba.de/cgi-bin/newforms3/q_go/form0.cgi?cat=1&mainsearch=true&ref=top_hp&suchbegriff={0}", Isin);

            try
            {
                var html = Url2Html.ByWebBrowser(url);
                const string RegExAsk = @"<strong id=""ask"">(\d{1,5},\d{2,10})<\/strong>";
                const string RegExBid = @"<strong id=""bid"">(\d{1,5},\d{2,10})<\/strong>";

                Ask = Match2Decimal(Regex.Match(html, RegExAsk));
                Bid = Match2Decimal(Regex.Match(html, RegExBid));
                Date = DateTime.Now;
            }
            catch (Exception ex)
            {
                Errors.Add(ex.Message);
            }

            timer.Stop();
            Duration = timer.ElapsedMilliseconds;
            return this;
        }
        */
        /*
        public Quote ByTradegate()
        {
            System.Diagnostics.Stopwatch timer = new System.Diagnostics.Stopwatch();
            timer.Start();

            var url = "http://tradegate.de/orderbuch.php?isin=" + Isin;

            try
            {
                var html = Url2Html.ByWebBrowser(url);
                const string RegExAsk = @"<strong id=""ask"">(\d{1,5},\d{2,10})<\/strong>";
                const string RegExBid = @"<strong id=""bid"">(\d{1,5},\d{2,10})<\/strong>";

                Ask = Match2Decimal(Regex.Match(html, RegExAsk));
                Bid = Match2Decimal(Regex.Match(html, RegExBid));
                Date = DateTime.Now;
            }
            catch (Exception ex)
            {
                Errors.Add(ex.Message);
            }

            timer.Stop();
            Duration = timer.ElapsedMilliseconds;
            return this;
        }
        */
        /*
        private decimal Match2Decimal(Match match)
        {
            var content = decimal.Zero;

            if (match.Success && match.Groups.Count > 1)
            {
                decimal.TryParse(match.Groups[1].Value, out content);
            }
            else
            {
                if (!match.Success)
                    Errors.Add("match was unsuccessful");
                if (match.Groups.Count <= 1)
                    Errors.Add("no match group found");
            }

            return content;
        }

        /*
        private void Url2Quote(string url)
        {
            // await Task.Run(() => Html2Quote(Url2Html(url)));
            Html2Quote(Url2Html(url));
        }
        */
    }
}