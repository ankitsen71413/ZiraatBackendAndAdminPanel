using System;
using System.Collections.Generic;
using System.Linq;
using ECommerce.Module.Core.Models;

namespace ECommerce.Module.Core.Services
{
    /// <summary>
    /// Provider-agnostic geographic distance and coverage eligibility helpers using the Haversine formula.
    /// </summary>
    public static class CoverageDistanceHelper
    {
        private const double EarthRadiusKm = 6371.0;

        public static double CalculateHaversineDistanceKm(
            double lat1,
            double lon1,
            double lat2,
            double lon2)
        {
            var dLat = DegreesToRadians(lat2 - lat1);
            var dLon = DegreesToRadians(lon2 - lon1);

            var a =
                Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(DegreesToRadians(lat1)) *
                Math.Cos(DegreesToRadians(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

            var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
            return EarthRadiusKm * c;
        }

        public static bool IsWithinProductDelivery(
            double originLat,
            double originLng,
            double targetLat,
            double targetLng,
            double productDeliveryRadiusKm)
        {
            if (productDeliveryRadiusKm <= 0) return false;
            return CalculateHaversineDistanceKm(originLat, originLng, targetLat, targetLng) <= productDeliveryRadiusKm;
        }

        public static bool IsWithinServiceCoverage(
            double originLat,
            double originLng,
            double targetLat,
            double targetLng,
            double serviceCoverageRadiusKm)
        {
            if (serviceCoverageRadiusKm <= 0) return false;
            return CalculateHaversineDistanceKm(originLat, originLng, targetLat, targetLng) <= serviceCoverageRadiusKm;
        }

        public static bool IsEligibleForProductDelivery(
            IEnumerable<VendorCoverageArea> points,
            double targetLat,
            double targetLng)
        {
            if (points == null) return false;
            return points.Any(p =>
                p.IsActive &&
                IsWithinProductDelivery(
                    (double)p.OriginLatitude,
                    (double)p.OriginLongitude,
                    targetLat,
                    targetLng,
                    (double)p.ProductDeliveryRadiusKm));
        }

        public static bool IsEligibleForServiceCoverage(
            IEnumerable<VendorCoverageArea> points,
            double targetLat,
            double targetLng)
        {
            if (points == null) return false;
            return points.Any(p =>
                p.IsActive &&
                IsWithinServiceCoverage(
                    (double)p.OriginLatitude,
                    (double)p.OriginLongitude,
                    targetLat,
                    targetLng,
                    (double)p.ServiceCoverageRadiusKm));
        }

        private static double DegreesToRadians(double degrees) => degrees * (Math.PI / 180.0);
    }
}
