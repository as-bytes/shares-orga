namespace IngDiBaSharesOrga
{
    using System;
    using System.Collections.Generic;
    using System.Net;
    using System.Net.Cache;
    using System.Text.RegularExpressions;

    internal class Quote
    {
        private const string userAgent = "Mozilla/5.0 (Windows NT 6.1; WOW64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/46.0.2490.71 Safari/537.36";

        // string rexIng = @"<.+field=""bid""[^>]+>(\d{1,4},\d{2,6})<\/span>";

        public Quote(string isin)
        {
            Isin = isin;
        }

        public static string Url2Html(string url)
        {
            String content = null;
            String redirectUrl = null;
            var sessionCookies = new CookieContainer();

            var request = (HttpWebRequest)WebRequest.Create(url);
            request.AllowAutoRedirect = false;
            request.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
            request.Referer = "http://www.google.de";
            request.Timeout = 10000;
            request.CookieContainer = sessionCookies;
            request.UserAgent = "Mozilla /4.0 (compatible; MSIE 6.0; Windows NT 5.1)";
            request.CachePolicy = new RequestCachePolicy(RequestCacheLevel.BypassCache);
            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            {
                while (response.StatusCode == HttpStatusCode.Found)
                {
                    response.Close();

                    redirectUrl = response.Headers["Location"];

                    var cookies = response.Cookies;
                    request = (HttpWebRequest)WebRequest.Create(response.ResponseUri);
                    // request2.CookieContainer.Add;
                    request.AllowAutoRedirect = false;
                    request.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                    request.Referer = "http://www.google.de";
                    request.Timeout = 30000;
                    request.UserAgent = "Mozilla/4.0 (compatible; MSIE 6.0; Windows NT 5.1)";
                    request.CachePolicy = new RequestCachePolicy(RequestCacheLevel.BypassCache);
                }
            }

            using (WebClient client = new WebClient())
            {
                client.CachePolicy = new RequestCachePolicy(RequestCacheLevel.BypassCache);
                client.Headers.Add("user-agent", "Mozilla/4.0 (compatible; MSIE 6.0; Windows NT 5.1)");
                // client.Headers.Add("Content-Type", "application / zip, application / octet - stream");
                // client.Headers.Add("Accept-Encoding", "gzip,deflate,sdch");
                client.Headers.Add("Referer", "http://www.google.de");
                client.Headers.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8");
                var response2 = client.ResponseHeaders;

                content = client.DownloadString(url);

                content = client.DownloadString(redirectUrl);
            }

            return content;
        }

        public Quote ByIngDiBa()
        {
            var timer = new System.Diagnostics.Stopwatch();
            timer.Start();

            // id can vary depending on product, 23 = Aktien Overview, 27 = Aktien Exchange Overview
            // var url = string.Format("https://wertpapiere.ing-diba.de/DE/Showpage.aspx?pageID=27&ISIN={0}&", quote.Isin);
            var url = string.Format("https://www.ing-diba.de/cgi-bin/newforms3/q_go/form0.cgi?cat=1&mainsearch=true&ref=top_hp&suchbegriff={0}", Isin);

            try
            {
                var html = Url2Html(url);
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

        public Quote ByTradegate()
        {
            var timer = new System.Diagnostics.Stopwatch();
            timer.Start();

            var url = "http://tradegate.de/orderbuch.php?isin=" + Isin;

            try
            {
                var html = Url2Html(url);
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

        /// <summary>
        /// VK
        /// </summary>
        public decimal Ask { get; set; } = 0.0M;

        /// <summary>
        /// EK
        /// </summary>
        public decimal Bid { get; set; } = 0.0M;

        public DateTime Date { get; set; } = DateTime.Now;
        public long Duration { get; set; }
        public List<string> Errors { get; set; } = new List<string>();
        public string Isin { get; set; }
    }
}