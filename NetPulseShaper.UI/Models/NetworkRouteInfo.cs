using System.Collections.Generic;

namespace NetPulseShaper.UI.Models
{
    public class RouteHop
    {
        public int HopNumber { get; set; }
        public string Ip { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public int LatencyMs { get; set; }
    }

    public class NetworkRouteInfo
    {
        public string TargetIp { get; set; } = string.Empty;
        public string Organization { get; set; } = string.Empty;
        public int TotalLatencyMs { get; set; }
        public List<RouteHop> Hops { get; set; } = new();
    }
}