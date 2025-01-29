using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using HtmlAgilityPack;
using Google.Cloud.Translation.V2;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Remote;


namespace ElPais
{
    class Program
    {
        static async Task Main(string[] args)
        {
            // Step 1: Scrape El País Opinion Section
            string opinionUrl = "https://elpais.com/opinion/";
            //var articles = await ScrapeArticlesAsync(opinionUrl);

            //// Step 2: Translate Article Titles
            //var translatedTitles = await TranslateTitlesAsync(articles.Select(a => a.Title).ToList());

            //// Step 3: Print Translated Titles and Analyze Repeated Words
            //Console.WriteLine("Translated Titles:");
            //foreach (var title in translatedTitles)
            //{
            //    Console.WriteLine(title);
            //}

            //AnalyzeRepeatedWords(translatedTitles);

            // Step 4: Cross-Browser Testing (Optional)
            await RunCrossBrowserTestAsync(opinionUrl);
        }

        // Scrape Articles from El País Opinion Section
        static async Task<List<(string Title, string Content, string ImageUrl)>> ScrapeArticlesAsync(string url)
        {
            var articles = new List<(string Title, string Content, string ImageUrl)>();

            using (HttpClient client = new HttpClient())
            {
                var response = await client.GetStringAsync(url);
                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(response);

                var articleNodes = doc.DocumentNode.SelectNodes(".//h2/a");

                if (articleNodes != null)
                {
                    for (int i = 0; i < Math.Min(5, articleNodes.Count); i++)
                    {
                        var articleLink = articleNodes[i];
                        var articleUrl = articleLink.GetAttributeValue("href", string.Empty);

                        if (!string.IsNullOrEmpty(articleUrl))
                        {
                            string fullArticleUrl = articleUrl;
                            var articleDetails = await ScrapeArticleDetailsAsync(fullArticleUrl);
                            articles.Add(articleDetails);
                        }
                    }
                }
            }

            return articles;
        }

        static async Task<(string Title, string Content, string ImageUrl)> ScrapeArticleDetailsAsync(string url)
        {
            using (HttpClient client = new HttpClient())
            {
                var response = await client.GetStringAsync(url);
                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(response);

                var titleNode = doc.DocumentNode.SelectSingleNode("//h1");
                var contentNode = doc.DocumentNode.SelectSingleNode("/html/body/article/div[2]");
                var imageNode = doc.DocumentNode.SelectSingleNode("/html/body/article/header/div[2]//img");

                string title = titleNode?.InnerText.Trim() ?? string.Empty;
                string content = contentNode?.InnerText.Trim() ?? string.Empty;
                string imageUrl = imageNode?.GetAttributeValue("src", string.Empty) ?? string.Empty;

                if (!string.IsNullOrEmpty(imageUrl))
                {
                    await DownloadImageAsync(imageUrl, $"article_{Guid.NewGuid()}.jpg");
                }

                return (title, content, imageUrl);
            }
        }


        // Download Image from URL
        static async Task DownloadImageAsync(string imageUrl, string fileName)
        {
            using (HttpClient client = new HttpClient())
            {
                try
                {
                    // Correct the URL by replacing HTML entities
                    string correctedUrl = imageUrl.Replace("&amp;", "&");

                    byte[] imageBytes = await client.GetByteArrayAsync(correctedUrl);
                    string filePath = Path.Combine("Images", $"{fileName}.jpg");
                    Directory.CreateDirectory(Path.GetDirectoryName(filePath));
                    await File.WriteAllBytesAsync(filePath, imageBytes);
                    Console.WriteLine($"Image saved to: {filePath}");
                }
                catch (HttpRequestException e)
                {
                    Console.WriteLine($"Request error: {e.Message}");
                }
                catch (Exception e)
                {
                    Console.WriteLine($"Unexpected error: {e.Message}");
                }
            }
        }

        // Translate Titles using Google Translate API
        static async Task<List<string>> TranslateTitlesAsync(List<string> titles)
        {
            var translatedTitles = new List<string>();

            TranslationClient client = TranslationClient.Create();
            foreach (var title in titles)
            {
                var translation = await client.TranslateTextAsync(title, "en");
                translatedTitles.Add(translation.TranslatedText);
            }

            return translatedTitles;
        }

        // Analyze Repeated Words in Translated Titles
        static void AnalyzeRepeatedWords(List<string> titles)
        {
            var wordCount = new Dictionary<string, int>();

            foreach (var title in titles)
            {
                var words = title.Split(' ');
                foreach (var word in words)
                {
                    var cleanedWord = word.Trim().ToLower();
                    if (wordCount.ContainsKey(cleanedWord))
                    {
                        wordCount[cleanedWord]++;
                    }
                    else
                    {
                        wordCount[cleanedWord] = 1;
                    }
                }
            }

            Console.WriteLine("\nRepeated Words Analysis:");
            foreach (var kvp in wordCount.Where(kvp => kvp.Value > 2))
            {
                Console.WriteLine($"Word: {kvp.Key}, Count: {kvp.Value}");
            }
        }

        // Cross-Browser Testing using Selenium and BrowserStack
        static async Task RunCrossBrowserTestAsync(string url)
        {
            var browserStackOptions = new ChromeOptions();
            browserStackOptions.AddAdditionalOption("os", "Windows");
            browserStackOptions.AddAdditionalOption("os_version", "10");
            browserStackOptions.AddAdditionalOption("browser", "Chrome");
            browserStackOptions.AddAdditionalOption("browser_version", "latest");
            browserStackOptions.AddAdditionalOption("name", "El País Test");

            var browserStackUrl = new Uri("https://yashas_7sv5E1:shQXQafsL4HUQYJZfHp6@hub-cloud.browserstack.com/wd/hub/");

            using (var driver = new RemoteWebDriver(browserStackUrl, browserStackOptions.ToCapabilities()))
            {
                driver.Navigate().GoToUrl(url);
                await Task.Delay(5000); // Wait for page to load

                try
                {
                    var acceptCookiesButton = driver.FindElement(By.XPath("//*[@id='didomi-notice-agree-button']"));
                    acceptCookiesButton.Click();
                    Console.WriteLine("Accepted cookies.");
                }
                catch (NoSuchElementException)
                {
                    Console.WriteLine("No cookies acceptance button found.");
                }

                
                var articles = await ScrapeArticlesAsync(url);
                var translatedTitles = await TranslateTitlesAsync(articles.Select(a => a.Title).ToList());

                Console.WriteLine("Translated Titles:");
                foreach (var title in translatedTitles)
                {
                    Console.WriteLine(title);
                }

                AnalyzeRepeatedWords(translatedTitles);

                Console.WriteLine($"Page Title: {driver.Title}");

            }
        }
    }
}
