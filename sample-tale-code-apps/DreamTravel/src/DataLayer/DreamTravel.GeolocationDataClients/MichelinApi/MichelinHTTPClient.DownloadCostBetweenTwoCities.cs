using System.Globalization;
using System.Xml;
using DreamTravel.Domain.Cities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DreamTravel.GeolocationDataClients.MichelinApi
{
    public class MichelinHTTPClient : IMichelinHTTPClient
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<MichelinHTTPClient> _logger;
        private readonly MichelinHTTPOptions _options;

        public MichelinHTTPClient(IOptions<MichelinHTTPOptions> options, HttpClient httpClient, ILogger<MichelinHTTPClient> logger)
        {
            _logger = logger;
            _options = options.Value;
            _httpClient = httpClient;
        }

        public async Task<(double, double)> DownloadCostBetweenTwoCities(City origin, City destination)
        {
            if (origin.Name == destination.Name)
            {
                return (double.MaxValue, double.MaxValue);
            }

            try
            {
                var originLng = origin.Longitude.ToString(CultureInfo.InvariantCulture);
                var originLat = origin.Latitude.ToString(CultureInfo.InvariantCulture);
                var destLng = destination.Longitude.ToString(CultureInfo.InvariantCulture);
                var destLat = destination.Latitude.ToString(CultureInfo.InvariantCulture);
                string url =
                    $"apir/1/route.xml/fra?steps=1:e:{originLng}:{originLat};1:e:{destLng}:{destLat}&authkey={_options.Key}";

                var response = await _httpClient.GetStringAsync(url);
                XmlDocument doc = new XmlDocument();
                doc.LoadXml(response);

                XmlNode node =
                    doc.DocumentElement?.SelectSingleNode("/response/iti/header/summaries/summary/tollCost/car");
                var tollCost = Convert.ToDouble(node?.InnerText, CultureInfo.InvariantCulture);

                XmlNode vinietaNode =
                    doc.DocumentElement?.SelectSingleNode("/response/iti/header/summaries/summary/CCZCost/car");
                var vinietaCost = Convert.ToDouble(vinietaNode?.InnerText, CultureInfo.InvariantCulture);


                return (tollCost / 100, vinietaCost / 100);
            }
            catch (Exception)
            {
                _logger.LogError($"Cannot get data about cost between [{origin.Name}] and [{destination.Name}]");

                return (-1, -1);
            }
        }
    }
}