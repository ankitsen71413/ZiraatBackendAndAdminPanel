/*global angular, toastr, L*/
(function () {
    'use strict';

    angular
        .module('simplAdmin.core')
        .controller('VendorCoverageViewCtrl', ['$stateParams', '$timeout', '$scope', 'userService', VendorCoverageViewCtrl]);

    function VendorCoverageViewCtrl($stateParams, $timeout, $scope, userService) {
        var vm = this;
        vm.userId = $stateParams.id;
        vm.isLoading = true;
        vm.vendorId = null;
        vm.vendorName = '';
        vm.userName = '';
        vm.coverageAreas = [];
        vm.selectedPointId = null;

        var map = null;
        var layerGroup = null;
        var markersById = {};
        var DEFAULT_CENTER = [30.6425, 76.8173];

        function escapeHtml(text) {
            if (!text) {
                return '';
            }
            return String(text)
                .replace(/&/g, '&amp;')
                .replace(/</g, '&lt;')
                .replace(/>/g, '&gt;')
                .replace(/"/g, '&quot;');
        }

        function initMap() {
            var container = document.getElementById('vendor-coverage-view-map');
            if (!container || typeof L === 'undefined') {
                return;
            }
            if (map) {
                map.remove();
                map = null;
            }

            map = L.map(container).setView(DEFAULT_CENTER, 10);
            L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
                maxZoom: 19,
                attribution: '&copy; OpenStreetMap contributors'
            }).addTo(map);

            layerGroup = L.layerGroup().addTo(map);
            renderCoverageOnMap();
        }

        function renderCoverageOnMap() {
            if (!map || !layerGroup) {
                return;
            }

            layerGroup.clearLayers();
            markersById = {};

            if (!vm.coverageAreas.length) {
                map.setView(DEFAULT_CENTER, 6);
                return;
            }

            var circles = [];
            vm.coverageAreas.forEach(function (pt) {
                var lat = Number(pt.originLatitude);
                var lng = Number(pt.originLongitude);
                if (isNaN(lat) || isNaN(lng)) {
                    return;
                }
                var isActive = pt.isActive !== false;

                if (Number(pt.serviceCoverageRadiusKm) > 0) {
                    circles.push({
                        lat: lat,
                        lng: lng,
                        radiusMeters: Number(pt.serviceCoverageRadiusKm) * 1000,
                        isActive: isActive,
                        type: 'service'
                    });
                }
                if (Number(pt.productDeliveryRadiusKm) > 0) {
                    circles.push({
                        lat: lat,
                        lng: lng,
                        radiusMeters: Number(pt.productDeliveryRadiusKm) * 1000,
                        isActive: isActive,
                        type: 'product'
                    });
                }
            });

            // Draw larger circles first so smaller ones remain clickable/visible on top
            circles.sort(function (a, b) { return b.radiusMeters - a.radiusMeters; });
            circles.forEach(function (c) {
                var options = c.type === 'product'
                    ? {
                        color: c.isActive ? '#2563eb' : '#94a3b8',
                        fillColor: c.isActive ? '#3b82f6' : '#cbd5e1',
                        fillOpacity: c.isActive ? 0.18 : 0.08,
                        weight: 2,
                        opacity: c.isActive ? 0.95 : 0.65,
                        dashArray: c.isActive ? null : '6 6'
                    }
                    : {
                        color: c.isActive ? '#16a34a' : '#94a3b8',
                        fillColor: c.isActive ? '#22c55e' : '#cbd5e1',
                        fillOpacity: c.isActive ? 0.13 : 0.06,
                        weight: 2,
                        opacity: c.isActive ? 0.95 : 0.65,
                        dashArray: c.isActive ? null : '6 6'
                    };

                L.circle([c.lat, c.lng], angular.extend({ radius: c.radiusMeters }, options)).addTo(layerGroup);
            });

            vm.coverageAreas.forEach(function (pt) {
                var lat = Number(pt.originLatitude);
                var lng = Number(pt.originLongitude);
                if (isNaN(lat) || isNaN(lng)) {
                    return;
                }
                var isActive = pt.isActive !== false;
                var marker = L.marker([lat, lng], { opacity: isActive ? 1 : 0.55 });
                var popupHtml = '<div style="min-width:180px;font-size:12px;line-height:1.5;">'
                    + '<strong>' + escapeHtml(pt.originAddress || 'Coverage Point') + '</strong><br/>'
                    + '<span style="color:#1d4ed8;">Product Delivery: ' + pt.productDeliveryRadiusKm + ' km</span><br/>'
                    + '<span style="color:#15803d;">Service Coverage: ' + pt.serviceCoverageRadiusKm + ' km</span><br/>'
                    + '<span style="color:#64748b;">Status: ' + (isActive ? 'Active' : 'Inactive') + '</span>'
                    + '</div>';
                marker.bindPopup(popupHtml);
                marker.on('click', function () {
                    $scope.$evalAsync(function () {
                        vm.selectedPointId = pt.id;
                    });
                });
                marker.addTo(layerGroup);
                markersById[pt.id] = marker;
            });

            vm.fitAll();
        }

        vm.fitAll = function fitAll() {
            if (!map || !vm.coverageAreas.length) {
                return;
            }
            var bounds = L.latLngBounds([]);
            vm.coverageAreas.forEach(function (pt) {
                var lat = Number(pt.originLatitude);
                var lng = Number(pt.originLongitude);
                if (!isNaN(lat) && !isNaN(lng)) {
                    bounds.extend([lat, lng]);
                    var maxRadiusKm = Math.max(Number(pt.productDeliveryRadiusKm) || 0, Number(pt.serviceCoverageRadiusKm) || 0);
                    if (maxRadiusKm > 0) {
                        var deltaLat = maxRadiusKm / 111.0;
                        var deltaLng = maxRadiusKm / (111.0 * Math.max(0.2, Math.cos(lat * Math.PI / 180)));
                        bounds.extend([lat + deltaLat, lng + deltaLng]);
                        bounds.extend([lat - deltaLat, lng - deltaLng]);
                    }
                }
            });
            if (bounds.isValid()) {
                map.fitBounds(bounds, { padding: [30, 30], maxZoom: 13 });
            }
        };

        vm.focusPoint = function focusPoint(point) {
            if (!point || !map) {
                return;
            }
            vm.selectedPointId = point.id;
            var lat = Number(point.originLatitude);
            var lng = Number(point.originLongitude);
            if (!isNaN(lat) && !isNaN(lng)) {
                map.setView([lat, lng], 11, { animate: true });
                var marker = markersById[point.id];
                if (marker) {
                    marker.openPopup();
                }
            }
        };

        function load() {
            vm.isLoading = true;
            userService.getUserDetails(vm.userId)
                .then(function (response) {
                    var details = response.data || {};
                    vm.vendorId = (details.vendor && details.vendor.id)
                        || (details.user && details.user.vendorId)
                        || (details.business && details.business.vendorId)
                        || null;
                    vm.vendorName = (details.vendor && details.vendor.name) || '';
                    vm.userName = (details.user && details.user.fullName) || '';

                    if (!vm.vendorId) {
                        vm.coverageAreas = [];
                        return null;
                    }
                    return userService.getVendorCoveragePoints(vm.vendorId);
                })
                .then(function (covResponse) {
                    if (covResponse && covResponse.data) {
                        vm.coverageAreas = covResponse.data.items || [];
                    }
                })
                .catch(function (response) {
                    var msg = (response && response.data && (response.data.message || response.data.error)) || 'Failed to load vendor coverage area.';
                    toastr.error(msg);
                })
                .finally(function () {
                    vm.isLoading = false;
                    if (vm.vendorId) {
                        $timeout(initMap, 50);
                    }
                });
        }

        $scope.$on('$destroy', function () {
            if (map) {
                map.remove();
                map = null;
            }
        });

        load();
    }
})();
