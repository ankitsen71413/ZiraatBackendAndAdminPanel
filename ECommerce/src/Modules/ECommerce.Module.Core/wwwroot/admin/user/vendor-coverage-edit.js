/*global angular, toastr, bootbox, L*/
(function () {
    'use strict';

    angular
        .module('simplAdmin.core')
        .controller('VendorCoverageEditCtrl', ['$http', '$q', '$stateParams', '$timeout', '$scope', 'userService', VendorCoverageEditCtrl]);

    function VendorCoverageEditCtrl($http, $q, $stateParams, $timeout, $scope, userService) {
        var vm = this;
        vm.userId = $stateParams.id;
        vm.isLoading = true;
        vm.isSaving = false;
        vm.vendorId = null;
        vm.vendorName = '';
        vm.userName = '';
        vm.coverageAreas = [];
        vm.editingId = null;
        vm.form = createEmptyForm();

        // Location search state
        vm.searchQuery = '';
        vm.isSearching = false;
        vm.searchResults = [];
        vm.searchedArea = null;
        vm.overlappingPoint = null;
        vm.overlapReason = '';
        vm.overlapDistanceKm = null;

        var map = null;
        var savedLayerGroup = null;
        var previewLayerGroup = null;
        var searchLayerGroup = null;
        var searchDebouncePromise = null;
        var searchCancelDeferred = null;
        var DEFAULT_CENTER = [30.6425, 76.8173];

        function createEmptyForm() {
            return {
                originAddress: '',
                originLatitude: null,
                originLongitude: null,
                productDeliveryRadiusKm: 10,
                serviceCoverageRadiusKm: 15,
                isActive: true
            };
        }

        function formatShortName(item) {
            var addr = item && item.address;
            if (!addr) {
                return (item && item.display_name) || '';
            }
            var parts = [
                addr.city || addr.town || addr.village || addr.suburb || addr.county,
                addr.state
            ].filter(Boolean);
            return parts.length ? parts.join(', ') : (item.display_name || '');
        }

        function initMap() {
            var container = document.getElementById('vendor-coverage-edit-map');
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

            savedLayerGroup = L.layerGroup().addTo(map);
            searchLayerGroup = L.layerGroup().addTo(map);
            previewLayerGroup = L.layerGroup().addTo(map);

            map.on('click', function (e) {
                $scope.$evalAsync(function () {
                    vm.form.originLatitude = Number(e.latlng.lat.toFixed(6));
                    vm.form.originLongitude = Number(e.latlng.lng.toFixed(6));
                    vm.renderPreview();
                });
            });

            renderSavedPoints();
            renderSearchedArea();
            vm.renderPreview();
        }

        function renderSavedPoints() {
            if (!map || !savedLayerGroup) {
                return;
            }
            savedLayerGroup.clearLayers();

            var circles = [];
            vm.coverageAreas.forEach(function (pt) {
                var lat = Number(pt.originLatitude);
                var lng = Number(pt.originLongitude);
                if (isNaN(lat) || isNaN(lng)) {
                    return;
                }
                var isActive = pt.isActive !== false;
                var isSelected = pt.id === vm.editingId;

                if (Number(pt.serviceCoverageRadiusKm) > 0) {
                    circles.push({
                        point: pt,
                        lat: lat,
                        lng: lng,
                        radiusMeters: Number(pt.serviceCoverageRadiusKm) * 1000,
                        isActive: isActive,
                        isSelected: isSelected,
                        type: 'service'
                    });
                }
                if (Number(pt.productDeliveryRadiusKm) > 0) {
                    circles.push({
                        point: pt,
                        lat: lat,
                        lng: lng,
                        radiusMeters: Number(pt.productDeliveryRadiusKm) * 1000,
                        isActive: isActive,
                        isSelected: isSelected,
                        type: 'product'
                    });
                }
            });

            // Draw larger circles first so smaller overlapping circles stay clickable on top
            circles.sort(function (a, b) { return b.radiusMeters - a.radiusMeters; });
            circles.forEach(function (c) {
                if (c.isSelected) {
                    L.circle([c.lat, c.lng], {
                        radius: c.radiusMeters,
                        interactive: false,
                        color: '#facc15',
                        weight: 6,
                        opacity: 0.9,
                        fillOpacity: 0
                    }).addTo(savedLayerGroup);
                }

                var options = c.type === 'product'
                    ? {
                        radius: c.radiusMeters,
                        color: c.isActive ? '#2563eb' : '#94a3b8',
                        fillColor: c.isActive ? '#3b82f6' : '#cbd5e1',
                        fillOpacity: c.isActive ? 0.16 : 0.07,
                        weight: c.isSelected ? 3 : 1.5,
                        dashArray: c.isActive ? null : '6 6'
                    }
                    : {
                        radius: c.radiusMeters,
                        color: c.isActive ? '#16a34a' : '#94a3b8',
                        fillColor: c.isActive ? '#22c55e' : '#cbd5e1',
                        fillOpacity: c.isActive ? 0.12 : 0.05,
                        weight: c.isSelected ? 3 : 1.5,
                        dashArray: c.isActive ? null : '6 6'
                    };

                var circle = L.circle([c.lat, c.lng], options);
                circle.on('click', function (e) {
                    L.DomEvent.stopPropagation(e);
                    $scope.$evalAsync(function () {
                        vm.startEdit(c.point);
                    });
                });
                circle.addTo(savedLayerGroup);
            });

            vm.coverageAreas.forEach(function (pt) {
                var lat = Number(pt.originLatitude);
                var lng = Number(pt.originLongitude);
                if (isNaN(lat) || isNaN(lng)) {
                    return;
                }
                var isActive = pt.isActive !== false;
                var marker = L.marker([lat, lng], {
                    opacity: isActive ? 0.95 : 0.55,
                    zIndexOffset: pt.id === vm.editingId ? 1000 : 0
                });
                marker.bindTooltip((pt.originAddress || 'Coverage Point') + ' (click to edit)');
                marker.on('click', function (e) {
                    L.DomEvent.stopPropagation(e);
                    $scope.$evalAsync(function () {
                        vm.startEdit(pt);
                    });
                });
                marker.addTo(savedLayerGroup);
            });
        }

        function renderSearchedArea() {
            if (!map || !searchLayerGroup) {
                return;
            }
            searchLayerGroup.clearLayers();
            if (!vm.searchedArea) {
                return;
            }

            var circle = L.circle([vm.searchedArea.lat, vm.searchedArea.lng], {
                radius: 2500,
                interactive: false,
                color: '#f59e0b',
                fillColor: '#fbbf24',
                fillOpacity: 0.14,
                weight: 2,
                dashArray: '6 6'
            });
            circle.bindTooltip('Searched: ' + vm.searchedArea.label, {
                permanent: true,
                direction: 'top',
                opacity: 0.9
            });
            circle.addTo(searchLayerGroup);
        }

        vm.onSearchInput = function onSearchInput() {
            if (searchDebouncePromise) {
                $timeout.cancel(searchDebouncePromise);
                searchDebouncePromise = null;
            }
            var q = (vm.searchQuery || '').trim();
            if (q.length < 2) {
                if (searchCancelDeferred) {
                    searchCancelDeferred.resolve();
                    searchCancelDeferred = null;
                }
                vm.searchResults = [];
                vm.isSearching = false;
                return;
            }
            searchDebouncePromise = $timeout(function () {
                vm.searchLocation(true);
            }, 350);
        };

        vm.searchLocation = function searchLocation(isAuto) {
            var q = (vm.searchQuery || '').trim();
            if (q.length < 2) {
                if (!isAuto) {
                    toastr.info('Enter at least 2 characters to search.');
                }
                return;
            }
            if (searchCancelDeferred) {
                searchCancelDeferred.resolve();
            }
            searchCancelDeferred = $q.defer();
            var currentCancel = searchCancelDeferred;

            vm.isSearching = true;

            $http.get('https://nominatim.openstreetmap.org/search', {
                params: {
                    q: q,
                    format: 'json',
                    addressdetails: 1,
                    limit: 6
                },
                headers: { Accept: 'application/json' },
                timeout: currentCancel.promise
            })
                .then(function (response) {
                    if (currentCancel !== searchCancelDeferred) {
                        return;
                    }
                    var list = Array.isArray(response.data) ? response.data : [];
                    vm.searchResults = list.map(function (item) {
                        return {
                            id: String(item.place_id),
                            displayName: item.display_name,
                            shortName: formatShortName(item),
                            lat: parseFloat(item.lat),
                            lng: parseFloat(item.lon)
                        };
                    });
                    if (!vm.searchResults.length && !isAuto) {
                        toastr.warning('No matching places found.');
                    }
                })
                .catch(function (err) {
                    if (err && err.status === -1) {
                        return;
                    }
                    if (!isAuto) {
                        toastr.error('Location search failed. Please try again.');
                    }
                })
                .finally(function () {
                    if (currentCancel === searchCancelDeferred) {
                        vm.isSearching = false;
                    }
                });
        };

        function haversineKm(lat1, lng1, lat2, lng2) {
            var toRad = function (deg) { return deg * Math.PI / 180; };
            var R = 6371;
            var dLat = toRad(lat2 - lat1);
            var dLng = toRad(lng2 - lng1);
            var a = Math.sin(dLat / 2) * Math.sin(dLat / 2)
                + Math.cos(toRad(lat1)) * Math.cos(toRad(lat2))
                * Math.sin(dLng / 2) * Math.sin(dLng / 2);
            return R * 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a));
        }

        function checkSearchedOverlap(lat, lng) {
            vm.overlappingPoint = null;
            vm.overlapReason = '';
            vm.overlapDistanceKm = null;

            var bestPoint = null;
            var bestDist = Infinity;
            var bestReason = '';

            vm.coverageAreas.forEach(function (pt) {
                var pLat = Number(pt.originLatitude);
                var pLng = Number(pt.originLongitude);
                if (isNaN(pLat) || isNaN(pLng)) {
                    return;
                }
                var dist = haversineKm(lat, lng, pLat, pLng);
                var maxRadius = Math.max(
                    Number(pt.productDeliveryRadiusKm) || 0,
                    Number(pt.serviceCoverageRadiusKm) || 0
                );

                if (dist <= 0.1 || (maxRadius > 0 && dist <= maxRadius)) {
                    var reason = dist <= 0.1 ? 'exact' : 'inside';
                    if (!bestPoint || (reason === 'exact' && bestReason !== 'exact') || dist < bestDist) {
                        bestPoint = pt;
                        bestDist = dist;
                        bestReason = reason;
                    }
                }
            });

            if (bestPoint) {
                vm.overlappingPoint = bestPoint;
                vm.overlapReason = bestReason;
                vm.overlapDistanceKm = bestDist;
            }
        }

        vm.selectSearchResult = function selectSearchResult(res) {
            if (!res) {
                return;
            }
            vm.searchResults = [];
            vm.searchQuery = res.shortName || res.displayName;
            vm.searchedArea = {
                lat: res.lat,
                lng: res.lng,
                label: res.shortName || res.displayName
            };
            checkSearchedOverlap(res.lat, res.lng);
            renderSearchedArea();
            if (map) {
                map.setView([res.lat, res.lng], 12, { animate: true });
            }
        };

        vm.clearSearch = function clearSearch() {
            vm.searchQuery = '';
            vm.searchResults = [];
            vm.searchedArea = null;
            vm.overlappingPoint = null;
            vm.overlapReason = '';
            vm.overlapDistanceKm = null;
            renderSearchedArea();
        };

        vm.useSearchedLocation = function useSearchedLocation() {
            if (!vm.searchedArea) {
                return;
            }
            vm.form.originLatitude = Number(vm.searchedArea.lat.toFixed(6));
            vm.form.originLongitude = Number(vm.searchedArea.lng.toFixed(6));
            if (!vm.form.originAddress) {
                vm.form.originAddress = vm.searchedArea.label;
            }
            vm.renderPreview();
        };

        vm.renderPreview = function renderPreview() {
            if (!map || !previewLayerGroup) {
                return;
            }
            previewLayerGroup.clearLayers();

            var lat = Number(vm.form.originLatitude);
            var lng = Number(vm.form.originLongitude);
            if (isNaN(lat) || isNaN(lng) || vm.form.originLatitude === null || vm.form.originLongitude === null) {
                return;
            }

            if (Number(vm.form.serviceCoverageRadiusKm) > 0) {
                L.circle([lat, lng], {
                    radius: Number(vm.form.serviceCoverageRadiusKm) * 1000,
                    interactive: false,
                    color: '#f59e0b',
                    fillColor: '#fbbf24',
                    fillOpacity: 0.12,
                    weight: 2,
                    dashArray: '5 5'
                }).addTo(previewLayerGroup);
            }

            if (Number(vm.form.productDeliveryRadiusKm) > 0) {
                L.circle([lat, lng], {
                    radius: Number(vm.form.productDeliveryRadiusKm) * 1000,
                    interactive: false,
                    color: '#ea580c',
                    fillColor: '#fb923c',
                    fillOpacity: 0.16,
                    weight: 2,
                    dashArray: '5 5'
                }).addTo(previewLayerGroup);
            }

            L.circleMarker([lat, lng], {
                radius: 7,
                interactive: false,
                color: '#ffffff',
                weight: 2,
                fillColor: '#f59e0b',
                fillOpacity: 1
            }).addTo(previewLayerGroup);
        };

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
                }
            });
            if (bounds.isValid()) {
                map.fitBounds(bounds, { padding: [40, 40], maxZoom: 12 });
            }
        };

        vm.resetForm = function resetForm() {
            vm.editingId = null;
            vm.form = createEmptyForm();
            renderSavedPoints();
            vm.renderPreview();
        };

        vm.startAdd = function startAdd() {
            vm.resetForm();
            if (vm.searchedArea) {
                vm.useSearchedLocation();
            }
        };

        vm.startEdit = function startEdit(point) {
            vm.editingId = point.id;
            vm.form = {
                originAddress: point.originAddress,
                originLatitude: Number(point.originLatitude),
                originLongitude: Number(point.originLongitude),
                productDeliveryRadiusKm: Number(point.productDeliveryRadiusKm),
                serviceCoverageRadiusKm: Number(point.serviceCoverageRadiusKm),
                isActive: point.isActive !== false
            };
            renderSavedPoints();
            vm.renderPreview();
            if (map) {
                map.setView([vm.form.originLatitude, vm.form.originLongitude], 11, { animate: true });
            }
        };

        vm.savePoint = function savePoint() {
            if (!vm.vendorId || vm.isSaving) {
                return;
            }
            vm.isSaving = true;

            var payload = {
                originAddress: vm.form.originAddress,
                originLatitude: Number(vm.form.originLatitude),
                originLongitude: Number(vm.form.originLongitude),
                productDeliveryRadiusKm: Number(vm.form.productDeliveryRadiusKm),
                serviceCoverageRadiusKm: Number(vm.form.serviceCoverageRadiusKm),
                isActive: !!vm.form.isActive
            };

            var request = vm.editingId
                ? userService.updateVendorCoveragePoint(vm.vendorId, vm.editingId, payload)
                : userService.createVendorCoveragePoint(vm.vendorId, payload);

            request
                .then(function (response) {
                    toastr.success((response && response.data && response.data.message) || 'Coverage point saved.');
                    vm.resetForm();
                    return refreshPoints();
                })
                .catch(function (response) {
                    var msg = (response && response.data && (response.data.message || response.data.error)) || 'Failed to save coverage point.';
                    toastr.error(msg);
                })
                .finally(function () {
                    vm.isSaving = false;
                });
        };

        vm.toggleEditingPointStatus = function toggleEditingPointStatus() {
            if (!vm.vendorId || !vm.editingId || vm.isSaving) {
                return;
            }
            var nextStatus = !vm.form.isActive;
            vm.isSaving = true;
            userService.updateVendorCoveragePointStatus(vm.vendorId, vm.editingId, nextStatus)
                .then(function (response) {
                    vm.form.isActive = nextStatus;
                    toastr.success((response && response.data && response.data.message) || 'Status updated.');
                    return refreshPoints();
                })
                .catch(function (response) {
                    var msg = (response && response.data && (response.data.message || response.data.error)) || 'Failed to update status.';
                    toastr.error(msg);
                })
                .finally(function () {
                    vm.isSaving = false;
                });
        };

        vm.toggleStatus = function toggleStatus(point) {
            if (!vm.vendorId || !point) {
                return;
            }
            var nextStatus = !point.isActive;
            userService.updateVendorCoveragePointStatus(vm.vendorId, point.id, nextStatus)
                .then(function (response) {
                    if (vm.editingId === point.id) {
                        vm.form.isActive = nextStatus;
                    }
                    toastr.success((response && response.data && response.data.message) || 'Status updated.');
                    return refreshPoints();
                })
                .catch(function (response) {
                    var msg = (response && response.data && (response.data.message || response.data.error)) || 'Failed to update status.';
                    toastr.error(msg);
                });
        };

        vm.deletePoint = function deletePoint(point) {
            if (!vm.vendorId || !point) {
                return;
            }
            bootbox.confirm('Delete coverage point "' + (point.originAddress || '') + '"?', function (confirmed) {
                if (!confirmed) {
                    return;
                }
                userService.deleteVendorCoveragePoint(vm.vendorId, point.id)
                    .then(function (response) {
                        toastr.success((response && response.data && response.data.message) || 'Coverage point deleted.');
                        if (vm.editingId === point.id) {
                            vm.resetForm();
                        }
                        return refreshPoints();
                    })
                    .catch(function (response) {
                        var msg = (response && response.data && (response.data.message || response.data.error)) || 'Failed to delete coverage point.';
                        toastr.error(msg);
                    });
            });
        };

        function refreshPoints() {
            return userService.getVendorCoveragePoints(vm.vendorId)
                .then(function (covResponse) {
                    vm.coverageAreas = (covResponse && covResponse.data && covResponse.data.items) || [];
                    renderSavedPoints();
                    vm.fitAll();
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
                        $timeout(function () {
                            initMap();
                            vm.fitAll();
                        }, 50);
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
