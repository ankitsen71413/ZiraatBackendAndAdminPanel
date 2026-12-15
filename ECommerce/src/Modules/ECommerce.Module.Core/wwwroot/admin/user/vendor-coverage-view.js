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
        var mapProvider = null; // 'google' | 'leaflet'
        var layerGroup = null;
        var googleOverlays = [];
        var googleInfoWindow = null;
        var markersById = {};
        var unsubscribeFailure = null;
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

        function clearGoogleOverlays() {
            googleOverlays.forEach(function (o) {
                if (o && typeof o.setMap === 'function') {
                    o.setMap(null);
                }
            });
            googleOverlays = [];
            if (googleInfoWindow && typeof googleInfoWindow.close === 'function') {
                googleInfoWindow.close();
            }
        }

        function cleanupMap() {
            clearGoogleOverlays();
            if (mapProvider === 'leaflet' && map) {
                map.remove();
            }
            map = null;
            mapProvider = null;
            layerGroup = null;
            markersById = {};
        }

        function initLeafletMap(container) {
            if (typeof L === 'undefined') {
                return;
            }
            cleanupMap();
            mapProvider = 'leaflet';
            map = L.map(container).setView(DEFAULT_CENTER, 10);
            L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
                maxZoom: 19,
                attribution: '&copy; OpenStreetMap contributors'
            }).addTo(map);

            layerGroup = L.layerGroup().addTo(map);
            renderCoverageOnMap();
        }

        function initGoogleMap(container) {
            var gmaps = window.google && window.google.maps;
            if (!gmaps || !gmaps.Map) {
                return false;
            }
            try {
                cleanupMap();
                mapProvider = 'google';
                map = new gmaps.Map(container, {
                    center: { lat: DEFAULT_CENTER[0], lng: DEFAULT_CENTER[1] },
                    zoom: 10,
                    mapTypeControl: false,
                    streetViewControl: false
                });
                googleInfoWindow = new gmaps.InfoWindow();
                renderCoverageOnMap();
                return true;
            } catch (e) {
                if (window.ZiraatAdminMaps) {
                    window.ZiraatAdminMaps.markFailed();
                }
                return false;
            }
        }

        function initMap() {
            var container = document.getElementById('vendor-coverage-view-map');
            if (!container) {
                return;
            }

            if (window.ZiraatAdminMaps && typeof window.ZiraatAdminMaps.loadGoogleMaps === 'function') {
                window.ZiraatAdminMaps.loadGoogleMaps().then(function (ok) {
                    var el = document.getElementById('vendor-coverage-view-map');
                    if (!el) {
                        return;
                    }
                    if (ok && initGoogleMap(el)) {
                        return;
                    }
                    initLeafletMap(el);
                });
                return;
            }

            initLeafletMap(container);
        }

        function renderCoverageOnMap() {
            if (!map) {
                return;
            }

            if (mapProvider === 'google') {
                clearGoogleOverlays();
            } else if (layerGroup) {
                layerGroup.clearLayers();
            } else {
                return;
            }
            markersById = {};

            if (!vm.coverageAreas.length) {
                if (mapProvider === 'google') {
                    map.setCenter({ lat: DEFAULT_CENTER[0], lng: DEFAULT_CENTER[1] });
                    map.setZoom(6);
                } else {
                    map.setView(DEFAULT_CENTER, 6);
                }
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

            if (mapProvider === 'google') {
                var gmaps = window.google.maps;
                circles.forEach(function (c, idx) {
                    var isProduct = c.type === 'product';
                    var circle = new gmaps.Circle({
                        map: map,
                        center: { lat: c.lat, lng: c.lng },
                        radius: c.radiusMeters,
                        strokeColor: c.isActive ? (isProduct ? '#2563eb' : '#16a34a') : '#94a3b8',
                        strokeOpacity: c.isActive ? 0.95 : 0.65,
                        strokeWeight: 2,
                        fillColor: c.isActive ? (isProduct ? '#3b82f6' : '#22c55e') : '#cbd5e1',
                        fillOpacity: c.isActive ? (isProduct ? 0.18 : 0.13) : (isProduct ? 0.08 : 0.06),
                        zIndex: idx + 1
                    });
                    googleOverlays.push(circle);
                });

                vm.coverageAreas.forEach(function (pt) {
                    var lat = Number(pt.originLatitude);
                    var lng = Number(pt.originLongitude);
                    if (isNaN(lat) || isNaN(lng)) {
                        return;
                    }
                    var isActive = pt.isActive !== false;
                    var marker = new gmaps.Marker({
                        map: map,
                        position: { lat: lat, lng: lng },
                        opacity: isActive ? 1 : 0.55,
                        title: pt.originAddress || 'Coverage Point'
                    });
                    var popupHtml = '<div style="min-width:180px;font-size:12px;line-height:1.5;">'
                        + '<strong>' + escapeHtml(pt.originAddress || 'Coverage Point') + '</strong><br/>'
                        + '<span style="color:#1d4ed8;">Product Delivery: ' + pt.productDeliveryRadiusKm + ' km</span><br/>'
                        + '<span style="color:#15803d;">Service Coverage: ' + pt.serviceCoverageRadiusKm + ' km</span><br/>'
                        + '<span style="color:#64748b;">Status: ' + (isActive ? 'Active' : 'Inactive') + '</span>'
                        + '</div>';
                    marker._popupHtml = popupHtml;
                    marker.addListener('click', function () {
                        if (googleInfoWindow) {
                            googleInfoWindow.setContent(popupHtml);
                            googleInfoWindow.open(map, marker);
                        }
                        $scope.$evalAsync(function () {
                            vm.selectedPointId = pt.id;
                        });
                    });
                    googleOverlays.push(marker);
                    markersById[pt.id] = marker;
                });
            } else {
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
            }

            vm.fitAll();
        }

        vm.fitAll = function fitAll() {
            if (!map || !vm.coverageAreas.length) {
                return;
            }
            if (mapProvider === 'google') {
                var gmaps = window.google.maps;
                var bounds = new gmaps.LatLngBounds();
                var hasAny = false;
                vm.coverageAreas.forEach(function (pt) {
                    var lat = Number(pt.originLatitude);
                    var lng = Number(pt.originLongitude);
                    if (!isNaN(lat) && !isNaN(lng)) {
                        hasAny = true;
                        bounds.extend({ lat: lat, lng: lng });
                        var maxRadiusKm = Math.max(Number(pt.productDeliveryRadiusKm) || 0, Number(pt.serviceCoverageRadiusKm) || 0);
                        if (maxRadiusKm > 0) {
                            var deltaLat = maxRadiusKm / 111.0;
                            var deltaLng = maxRadiusKm / (111.0 * Math.max(0.2, Math.cos(lat * Math.PI / 180)));
                            bounds.extend({ lat: lat + deltaLat, lng: lng + deltaLng });
                            bounds.extend({ lat: lat - deltaLat, lng: lng - deltaLng });
                        }
                    }
                });
                if (hasAny) {
                    map.fitBounds(bounds, 30);
                }
                return;
            }

            var lBounds = L.latLngBounds([]);
            vm.coverageAreas.forEach(function (pt) {
                var lat = Number(pt.originLatitude);
                var lng = Number(pt.originLongitude);
                if (!isNaN(lat) && !isNaN(lng)) {
                    lBounds.extend([lat, lng]);
                    var maxRadiusKm = Math.max(Number(pt.productDeliveryRadiusKm) || 0, Number(pt.serviceCoverageRadiusKm) || 0);
                    if (maxRadiusKm > 0) {
                        var deltaLat = maxRadiusKm / 111.0;
                        var deltaLng = maxRadiusKm / (111.0 * Math.max(0.2, Math.cos(lat * Math.PI / 180)));
                        lBounds.extend([lat + deltaLat, lng + deltaLng]);
                        lBounds.extend([lat - deltaLat, lng - deltaLng]);
                    }
                }
            });
            if (lBounds.isValid()) {
                map.fitBounds(lBounds, { padding: [30, 30], maxZoom: 13 });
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
                if (mapProvider === 'google') {
                    map.panTo({ lat: lat, lng: lng });
                    map.setZoom(11);
                    var gMarker = markersById[point.id];
                    if (gMarker && googleInfoWindow && gMarker._popupHtml) {
                        googleInfoWindow.setContent(gMarker._popupHtml);
                        googleInfoWindow.open(map, gMarker);
                    }
                } else {
                    map.setView([lat, lng], 11, { animate: true });
                    var marker = markersById[point.id];
                    if (marker) {
                        marker.openPopup();
                    }
                }
            }
        };

        if (window.ZiraatAdminMaps && typeof window.ZiraatAdminMaps.onFailure === 'function') {
            unsubscribeFailure = window.ZiraatAdminMaps.onFailure(function () {
                if (mapProvider === 'google') {
                    var el = document.getElementById('vendor-coverage-view-map');
                    if (el) {
                        initLeafletMap(el);
                    }
                }
            });
        }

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
            if (unsubscribeFailure) {
                unsubscribeFailure();
                unsubscribeFailure = null;
            }
            cleanupMap();
        });

        load();
    }
})();
