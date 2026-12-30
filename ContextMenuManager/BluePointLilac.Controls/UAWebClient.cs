using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace BluePointLilac.Controls
{
    /// <summary>基于 HttpClient 的网络访问封装（替代已过时的 WebClient）</summary>
    public sealed class UAWebClient : IDisposable
    {
        private const string UserAgent =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) " +
            "Chrome/90.0.4430.212 Safari/537.36 Edg/90.0.818.66";

        private static readonly HttpClient Client = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            SocketsHttpHandler handler = new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                AllowAutoRedirect = true,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5)
            };
            HttpClient client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(100)
            };
            //远程服务器返回错误: (403) 已禁止
            //浏览器 F12 console 输入 console.log(navigator.userAgent); 获取 User Agent
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
            return client;
        }

        public void Dispose() { }

        /// <summary>下载指定地址的字节数据</summary>
        public byte[] DownloadData(string url)
        {
            using(HttpResponseMessage response = Client.GetAsync(url, HttpCompletionOption.ResponseContentRead)
                .GetAwaiter().GetResult())
            {
                response.EnsureSuccessStatusCode();
                return response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
            }
        }

        /// <summary>获取网页文本</summary>
        public string GetWebString(string url)
        {
            try
            {
                byte[] bytes = DownloadData(url);
                using(StreamReader reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, true))
                {
                    string str = reader.ReadToEnd();
                    //统一换行符为当前系统换行符
                    str = str.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", Environment.NewLine);
                    return str;
                }
            }
            catch { return null; }
        }

        /// <summary>将网络文本写入本地文件</summary>
        /// <param name="filePath">本地文件路径</param>
        /// <param name="fileUrl">网络文件Raw路径</param>
        public bool WebStringToFile(string filePath, string fileUrl)
        {
            string contents = GetWebString(fileUrl);
            bool flag = contents != null;
            if(flag) File.WriteAllText(filePath, contents, Encoding.Unicode);
            return flag;
        }

        /// <summary>异步下载文件并报告进度</summary>
        public async Task DownloadFileAsync(string url, string filePath, IProgress<int> progress,
            CancellationToken cancellationToken = default)
        {
            using(HttpResponseMessage response = await Client.GetAsync(url,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                long? total = response.Content.Headers.ContentLength;
                using(Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
                using(FileStream fs = new FileStream(filePath, FileMode.Create, FileAccess.Write,
                    FileShare.None, 81920, true))
                {
                    byte[] buffer = new byte[81920];
                    long received = 0;
                    int read;
                    while((read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length),
                        cancellationToken).ConfigureAwait(false)) > 0)
                    {
                        await fs.WriteAsync(buffer.AsMemory(0, read),
                            cancellationToken).ConfigureAwait(false);
                        received += read;
                        if(total > 0)
                        {
                            int percentage = (int)Math.Min(100, received * 100 / total.Value);
                            progress?.Report(percentage);
                        }
                    }
                }
                progress?.Report(100);
            }
        }

        /// <summary>获取网页Json文本并加工为Xml</summary>
        /// <remarks>
        /// 保持与原 JsonReaderWriterFactory 相同的 XML 结构：
        /// 根元素为 &lt;root&gt;，对象属性转为同名子元素，数组元素转为 &lt;item&gt; 子元素。
        /// </remarks>
        public XmlDocument GetWebJsonToXml(string url)
        {
            try
            {
                byte[] bytes = DownloadData(url);
                using(JsonDocument json = JsonDocument.Parse(bytes, new JsonDocumentOptions
                {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip
                }))
                {
                    XmlDocument doc = new XmlDocument();
                    XmlElement root = doc.CreateElement("root");
                    doc.AppendChild(root);
                    AppendJsonValue(doc, root, json.RootElement);
                    return doc;
                }
            }
            catch { return null; }
        }

        private static void AppendJsonValue(XmlDocument doc, XmlElement parent, JsonElement element)
        {
            switch(element.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach(JsonProperty property in element.EnumerateObject())
                    {
                        XmlElement child = doc.CreateElement(XmlConvert.EncodeLocalName(property.Name));
                        parent.AppendChild(child);
                        AppendJsonValue(doc, child, property.Value);
                    }
                    break;
                case JsonValueKind.Array:
                    foreach(JsonElement item in element.EnumerateArray())
                    {
                        XmlElement child = doc.CreateElement("item");
                        parent.AppendChild(child);
                        AppendJsonValue(doc, child, item);
                    }
                    break;
                case JsonValueKind.String:
                    parent.AppendChild(doc.CreateTextNode(element.GetString()));
                    break;
                case JsonValueKind.Number:
                    parent.AppendChild(doc.CreateTextNode(element.GetRawText()));
                    break;
                case JsonValueKind.True:
                    parent.AppendChild(doc.CreateTextNode("true"));
                    break;
                case JsonValueKind.False:
                    parent.AppendChild(doc.CreateTextNode("false"));
                    break;
                default:
                    //null / undefined 保持为空元素
                    break;
            }
        }
    }
}
